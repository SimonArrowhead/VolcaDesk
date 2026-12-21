using System.Runtime.InteropServices;
using Edge=VolcaDesk.DeckWindow.Edge;
namespace VolcaDesk;

enum Appearance { Classic, Volca, Studio, Winamp }

sealed partial class Workspace:IDisposable {
    internal readonly Desk Main;
    internal readonly LogWindow Log=new();
    internal readonly PatternWindow Patterns=new();
    internal readonly PatternEditor Editor=new();
    internal readonly SampleWindow Samples=new();
    internal readonly WaveWindow Wave=new();
    internal readonly ExplorerWindow Explorer=new();
    readonly DeckWindow[] windows;
    readonly List<DeckWindow> focusOrder;
    DeckWindow[] hiddenWithMain=[];
    bool groupRestoreQueued;
    readonly ContextMenuStrip menu=new();
    readonly Dictionary<DeckWindow,Rectangle> moving=[];
    readonly ToolStripMenuItem view=new("&Widok");
    readonly ToolStripMenuItem colors=new("&Kolorystyka");
    internal Appearance Theme {get;private set;}
    internal UiLanguage Language {get;private set;}
    internal bool AutoEditor {get;private set;}=true;
    internal string T(string key)=>UiText.Translate(Language,key);
    readonly List<(ToolStripItem Item,string Key)> captions=new();
    internal void ApplySettings(UiLanguage language,Appearance theme,bool loop,bool autoEditor){
        Language=language;
        Main.Audio.LoopPattern=loop;
        AutoEditor=autoEditor;
        foreach(var (item,key) in captions)item.Text=T(key);
        foreach(var window in windows)window.UpdateCaption();
        SetTheme(theme);
    }
    internal Workspace(Desk main){
        Main=main;windows=[Main,Log,Patterns,Samples,Wave,Explorer,Editor];
        focusOrder=[..windows];
        foreach(var window in windows){
            window.Workspace=this;
            window.Activated+=(_,_)=>{
                RaiseGroup(window);
                QueueGroupRestore();
            };
        }
        Main.Resize+=(_,_)=>SyncMinimize();
        Main.AddBankItems(menu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(view);
        void PanelEntry(string text,string key,DeckWindow panel){
            var item=new ToolStripMenuItem(text,null,(_,_)=>{
                if(panel.Visible)panel.Close();
                else panel.Reveal();
            }){ShortcutKeyDisplayString=key};
            view.DropDownItems.Add(item);
            view.DropDownOpening+=(_,_)=>item.Checked=panel.Visible;
        }
        PanelEntry("&Konsola","F5",Log);
        PanelEntry("&Patterny i tracki","F4",Patterns);
        PanelEntry("Pattern E&ditor","F8",Editor);
        PanelEntry("&Biblioteka","F2",Samples);
        PanelEntry("&Waveform","F6",Wave);
        PanelEntry("&Eksplorator","F7",Explorer);
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(new ToolStripMenuItem("&Ułóż okna",null,(_,_)=>Arrange()){ShortcutKeyDisplayString="Ctrl+0"});
        view.DropDownItems.Add(new ToolStripMenuItem("Układ &początkowy",null,(_,_)=>StartLayout()));
        menu.Items.Add(colors);
        foreach(var style in Enum.GetValues<Appearance>()){
            string label=style switch{
                Appearance.Volca=>"A  ·  Jasna Volca",
                Appearance.Studio=>"B  ·  Studio",
                Appearance.Winamp=>"Winamp",
                _=>"Klasyczna"
            };
            colors.DropDownItems.Add(new ToolStripMenuItem(label,null,(_,_)=>SetTheme(style)){
                Tag=style,Checked=style==Theme
            });
        }
        void Command(string caption,DialogPage page)=>menu.Items.Add(new ToolStripMenuItem(caption,null,(_,_)=>OpenDialog(page)));
        menu.Items.Add(new ToolStripSeparator());
        Command("&Ustawienia…",DialogPage.Options);
        menu.Items.Add(new ToolStripMenuItem("Pomoc",null,(_,_)=>OpenGuide(Main)){ShortcutKeyDisplayString="F1"});
        Command("Zgłoś &błąd…",DialogPage.Report);
        Command("&O programie…",DialogPage.About);
        // Polecenia odbioru i zapisu dostają nazwę zależną od stanu przy każdym otwarciu menu.
        foreach(var items in new[]{menu.Items,view.DropDownItems,colors.DropDownItems})
            foreach(var item in items.OfType<ToolStripMenuItem>())
                if(!string.IsNullOrEmpty(item.Text))captions.Add((item,item.Text));
    }
    internal void OpenGuide(DeckWindow owner){
        using var guide=new GuideDialog(this,owner);
        guide.ShowDialog(owner);
    }
    void OpenDialog(DialogPage page){
        using var dialog=new DeskDialog(this,page);
        if(dialog.ShowDialog(Main)==DialogResult.OK && page==DialogPage.Options){
            dialog.Apply();
            SaveLayout(Main.LayoutPath);
        }
    }
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(nint window,nint after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")]
    static extern nint GetWindow(nint window,uint cmd);

    // Pasek zadań może jeszcze zmienić kolejność po Activated. Sprawdź ją raz
    // po obsłużeniu komunikatów i uwzględnij okno, które nadal ma fokus.
    internal void QueueGroupRestore(){
        if(groupRestoreQueued || !Main.IsHandleCreated || Main.Disposing || Main.IsDisposed)return;
        groupRestoreQueued=true;
        Main.BeginInvoke(()=>{
            groupRestoreQueued=false;
            if(Main.Disposing || Main.IsDisposed || !Main.Floating || !Main.Enabled)return;
            var active=windows.FirstOrDefault(w=>w.Floating && w.ContainsFocus);
            if(active==null)return;
            if(hiddenWithMain.Length!=0)SyncMinimize();
            RaiseGroup(active);
        });
    }
    void SyncMinimize(){
        // Minimalizacja przez Windows dotyczy zestawu. Zwijanie do paska nie zmienia WindowState.
        if(Main.WindowState==FormWindowState.Minimized){
            if(hiddenWithMain.Length!=0)return;
            hiddenWithMain=focusOrder.Where(w=>w!=Main && w.Visible).Reverse().ToArray();
            foreach(var panel in hiddenWithMain)panel.Hide();
        }else if(hiddenWithMain.Length!=0){
            var panels=hiddenWithMain;
            hiddenWithMain=[];
            foreach(var panel in panels)panel.Show();
            RaiseGroup(Main);
        }
    }
    void RaiseGroup(DeckWindow active){
        // Ustaw pozostałe okna za aktywnym. Stały Owner zasłaniałby ekranik.
        const uint SWP_NOSIZE=1,SWP_NOMOVE=2,SWP_NOACTIVATE=0x10,SWP_NOOWNERZORDER=0x200;
        if(!active.Visible || active.Disposing || active.WindowState==FormWindowState.Minimized)return;
        focusOrder.Remove(active);
        focusOrder.Insert(0,active);
        var after=active.Handle;
        foreach(var window in focusOrder){
            if(window==active || !window.Visible || window.Disposing || window.WindowState==FormWindowState.Minimized)continue;
            const uint GW_HWNDNEXT=2;
            if(GetWindow(after,GW_HWNDNEXT)==window.Handle ||
                SetWindowPos(window.Handle,after,0,0,0,0,SWP_NOSIZE|SWP_NOMOVE|SWP_NOACTIVATE|SWP_NOOWNERZORDER))
                after=window.Handle;
        }
    }
    void SetTheme(Appearance style){
        Theme=style;
        foreach(ToolStripMenuItem entry in colors.DropDownItems)entry.Checked=style.Equals(entry.Tag);
        foreach(var window in windows)window.Invalidate();
    }
    internal void ShowMenu(bool openView=false){
        var button=DeckWindow.MenuButton;
        menu.Show(Main,new Point((int)(button.Left*Main.ScaleUI),(int)((button.Bottom+1)*Main.ScaleUI)));
        if(openView){view.Select();view.ShowDropDown();}
    }
    internal void SetBank(Library bank,bool local=false,bool fromFile=false){
        // Plik nie potwierdza stanu instrumentu. Zachowaj ostatni odczyt i niepotwierdzone wysyłki.
        if(fromFile){
            if(Main.Changes.Last.Slots.Count==0)Main.Changes.Reset(Library.Empty(),true);
            Main.Changes.Compare(bank);
        }else Main.Changes.Reset(bank,local);
        Main.ResetEditHistory();Patterns.ResetSelection();Patterns.SetBank(bank);Samples.SetBank(bank);Wave.SetBank(bank);
    }
    internal void RefreshReceiveButtons(){
        // Po odzyskiwaniu MIDI odśwież także wysyłkę w otwartej Bibliotece.
        Samples.Invalidate();
        if(Samples.Bank==null)Wave.Invalidate();
        if(Patterns.Bank==null)Patterns.Invalidate();
        Editor.Invalidate();
    }
    internal void Arrange()=>Arrange(Screen.FromControl(Main).WorkingArea,Main.DeviceDpi/96f);
    internal void Arrange(Rectangle area,float dpi,bool showLog=true){
        placeEditor=placeWave=consoleInserted=false;
        foreach(var w in windows){
            w.WindowState=FormWindowState.Normal;
            w.Expand();
        }
        bool column=area.Width<Main.MinimumSize.Width+Patterns.MinimumSize.Width+Explorer.MinimumSize.Width;
        // Na małych ekranach Konsola i Waveform mieszczą się pod Eksploratorem.
        bool compact=column && area.Width>=2*Patterns.MinimumSize.Width;
        int width=(compact?Patterns.Design.Width:Explorer.Design.Width)+(column?Patterns.Design.Width:Main.Design.Width+Patterns.Design.Width);
        int height=Main.Design.Height+Samples.Design.Height+(column?Patterns.Design.Height:0);
        if(column && !compact)height+=Log.Design.Height;
        if(!compact && Wave.Visible && (showLog || Log.Visible || column))height+=Wave.Design.Height;
        float scale=Math.Max(.7f,Math.Min(dpi,Math.Min((area.Width-32f)/width,(area.Height-32f)/height)));
        var origin=new Point(area.Left+Math.Max(0,(area.Width-(int)(width*scale))/2),
                             area.Top+Math.Max(0,(area.Height-(int)(height*scale))/2));
        var player=Main.SizeAt(scale);
        var patterns=Patterns.SizeAt(scale);
        int left=compact?patterns.Width:Explorer.SizeAt(scale).Width;
        Main.Bounds=new(origin.X+left,origin.Y,column?patterns.Width:player.Width,player.Height);
        Samples.Bounds=new(Main.Left,Main.Bottom,Main.Width,Samples.SizeAt(scale).Height);
        Patterns.Bounds=new(column?new Point(Main.Left,Samples.Bottom):new Point(Main.Right,Main.Top),patterns);
        Explorer.Bounds=new(origin.X,Main.Top,left,Samples.Bottom-Main.Top);
        Log.Bounds=new(compact?Explorer.Left:Patterns.Left,compact?Explorer.Bottom:Patterns.Bottom,
            Patterns.Width,column?Log.SizeAt(scale).Height:Samples.Bottom-Patterns.Bottom);
        // Pozycje są już wyliczone dla wskazanego obszaru. Nie koryguj ich przy otwieraniu.
        if(showLog)Log.Show();
        Patterns.Show();Samples.Show();Explorer.Show();
        focusOrder.Clear();
        if(Wave.Visible)Wave.Bounds=new(Log.Left,Log.Visible?Log.Bottom:Log.Top,Patterns.Width,Wave.SizeAt(scale).Height);
        else PlaceWave(area);
        PlaceEditor(area);
        focusOrder.AddRange([Main,Editor,Samples,Patterns,Log,Wave,Explorer]);
        Main.Activate();RaiseGroup(Main);
    }
    void PlaceEditor(Rectangle area){
        var size=Editor.SizeAt(Math.Clamp(Patterns.ScaleUI,.7f,Math.Max(.7f,
            Math.Min(area.Width/(float)Editor.Design.Width,area.Height/(float)Editor.Design.Height))));
        int w=size.Width,h=size.Height;
        // Pod listą bywa wolny niższy pas, np. na wysokości Waveform w sąsiedniej kolumnie.
        var below=new Rectangle(Patterns.Left,Patterns.Bottom,w,Math.Min(h,area.Bottom-Patterns.Bottom));
        if(below.Height>=Editor.MinimumSize.Height && area.Contains(below) &&
            !windows.Any(win=>win!=Editor && win.Visible && below.IntersectsWith(win.Bounds))){
            Editor.Bounds=below;
            return;
        }
        var choices=new[]{new Point(Patterns.Left,Patterns.Bottom),new Point(Patterns.Right,Patterns.Top),
            new Point(Patterns.Left-w,Main.Bottom),new Point(Samples.Left,Samples.Bottom),
            new Point(Patterns.Right-w,Patterns.Top-h),new Point(Explorer.Left,Explorer.Bottom)};
        // Gdy cały pulpit jest zajęty, zostaw dostęp do tracków i odtwarzacza.
        Editor.Bounds=choices.Select(p=>new Rectangle(Math.Clamp(p.X,area.Left,Math.Max(area.Left,area.Right-w)),
            Math.Clamp(p.Y,area.Top,Math.Max(area.Top,area.Bottom-h)),w,h))
            .MinBy(r=>windows.Where(win=>win!=Editor && win.Visible).Sum(win=>{
                var common=Rectangle.Intersect(win.Bounds,r);
                return (long)common.Width*common.Height*(win==Patterns || win==Main?4:1);
            }));
    }
    void PlaceWave(Rectangle area){
        int width=Math.Clamp(Patterns.Width,Wave.MinimumSize.Width,Math.Max(area.Width,Wave.MinimumSize.Width));
        int height=Math.Clamp((int)Math.Round(width*Wave.Design.Height/(double)Wave.Design.Width),
            Wave.MinimumSize.Height,Math.Max(Wave.MinimumSize.Height,area.Height));
        var choices=new[]{new Point(Patterns.Left,Patterns.Bottom),new Point(Samples.Left,Samples.Bottom),
            new Point(Patterns.Right,Patterns.Top),new Point(Main.Left,Main.Top-height),new Point(Main.Left-width,Main.Top)};
        var places=choices.Select(p=>new Rectangle(Math.Clamp(p.X,area.Left,Math.Max(area.Left,area.Right-width)),
            Math.Clamp(p.Y,area.Top,Math.Max(area.Top,area.Bottom-height)),width,height));
        Wave.Bounds=places.MinBy(r=>windows.Where(w=>w!=Wave && w.Visible).Sum(w=>{
            var common=Rectangle.Intersect(w.Bounds,r);return common.Width*common.Height;
        }));
    }
    static bool Touch(Rectangle a,Rectangle b)=>
        (a.Left==b.Right || a.Right==b.Left) && a.Bottom>b.Top && a.Top<b.Bottom ||
        (a.Bottom==b.Top || a.Top==b.Bottom) && a.Left<b.Right && a.Right>b.Left;

    // Przy zwijaniu przesuwaj tylko stos stojący pod oknem, bez sąsiednich kolumn.
    internal void FollowBottom(DeckWindow source,Rectangle before){
        if(!source.Floating || before.Bottom==source.Bottom)return;
        var stack=new List<Rectangle>{before};
        foreach(var next in windows.OrderBy(w=>w.Top)){
            if(!next.Floating || next==source)continue;
            if(!stack.Any(r=>r.Bottom==next.Top && r.Left<=next.Left && r.Right>=next.Right))continue;
            stack.Add(next.Bounds);
            next.Top+=source.Bottom-before.Bottom;
        }
    }
    internal void BeginMove(DeckWindow source){
        moving.Clear();moving[source]=source.Bounds;
        // Tylko ekranik ciągnie za sobą cały połączony zestaw.
        if(source!=Main)return;
        var queue=new Queue<DeckWindow>();queue.Enqueue(source);
        while(queue.TryDequeue(out var current))
            foreach(var next in windows)
                if(next.Floating && !moving.ContainsKey(next) && Touch(current.Bounds,next.Bounds)){
                    moving[next]=next.Bounds;queue.Enqueue(next);
                }
    }
    static int SnapDistance(DeckWindow window)=>Math.Max(8,12*window.DeviceDpi/96);
    static void Near(ref int best,int delta){if(Math.Abs(delta)<Math.Abs(best))best=delta;}

    internal Rectangle SnapResize(DeckWindow source,Rectangle target,Edge edges,bool free,SharedBorder? shared=null){
        if(free)return target;
        int limit=SnapDistance(source);
        var area=Screen.FromRectangle(target).WorkingArea;
        // Rozpatruj osie osobno, aby róg mógł dopasować się do dwóch różnych okien.
        int Match(bool horizontal,bool leading){
            int position=horizontal?(leading?target.Left:target.Right):(leading?target.Top:target.Bottom);
            int size=horizontal?target.Width:target.Height;
            int minimum=horizontal?source.MinimumSize.Width:source.MinimumSize.Height;
            int best=limit+1;
            void Consider(int coordinate){
                int delta=coordinate-position;
                if(size+(leading?-delta:delta)>=minimum)Near(ref best,delta);
            }
            Consider(horizontal?(leading?area.Left:area.Right):(leading?area.Top:area.Bottom));
            foreach(var other in windows){
                if(other==source || !other.Floating || shared?.Moves(other,horizontal)==true)continue;
                var b=other.Bounds;
                if(horizontal){
                    if(target.Bottom<b.Top-limit || target.Top>b.Bottom+limit)continue;
                    Consider(b.Left);Consider(b.Right);
                }else{
                    if(target.Right<b.Left-limit || target.Left>b.Right+limit)continue;
                    Consider(b.Top);Consider(b.Bottom);
                }
            }
            return Math.Abs(best)<=limit?position+best:position;
        }
        return Rectangle.FromLTRB(
            edges.HasFlag(Edge.Left)?Match(true,true):target.Left,
            edges.HasFlag(Edge.Top)?Match(false,true):target.Top,
            edges.HasFlag(Edge.Right)?Match(true,false):target.Right,
            edges.HasFlag(Edge.Bottom)?Match(false,false):target.Bottom);
    }

    internal void MoveGroup(int dx,int dy,bool free){
        int limit=SnapDistance(Main),sx=limit+1,sy=limit+1;
        if(!free){
            foreach(var bounds in moving.Values){
                var a=bounds;a.Offset(dx,dy);
                var screen=Screen.FromRectangle(a).WorkingArea;
                Near(ref sx,screen.Left-a.Left);Near(ref sx,screen.Right-a.Right);
                Near(ref sy,screen.Top-a.Top);Near(ref sy,screen.Bottom-a.Bottom);
                foreach(var other in windows){
                    if(!other.Floating || moving.ContainsKey(other))continue;
                    var b=other.Bounds;
                    if(a.Bottom>=b.Top-limit && a.Top<=b.Bottom+limit){
                        Near(ref sx,b.Right-a.Left);Near(ref sx,b.Left-a.Right);
                    }
                    if(a.Right>=b.Left-limit && a.Left<=b.Right+limit){
                        Near(ref sy,b.Top-a.Bottom);Near(ref sy,b.Bottom-a.Top);
                    }
                    if(Math.Abs(a.Top-b.Bottom)<=limit || Math.Abs(a.Bottom-b.Top)<=limit){
                        Near(ref sx,b.Left-a.Left);Near(ref sx,b.Right-a.Right);
                    }
                    if(Math.Abs(a.Left-b.Right)<=limit || Math.Abs(a.Right-b.Left)<=limit){
                        Near(ref sy,b.Top-a.Top);Near(ref sy,b.Bottom-a.Bottom);
                    }
                }
            }
            if(Math.Abs(sx)<=limit)dx+=sx;
            if(Math.Abs(sy)<=limit)dy+=sy;
        }
        foreach(var (w,original) in moving)w.Location=new(original.X+dx,original.Y+dy);
    }
    internal void HidePanels(){Log.Hide();Patterns.Hide();Samples.Hide();Wave.Hide();Explorer.Hide();Editor.Hide();}
    public void Dispose(){
        menu.Dispose();Log.Dispose();Patterns.Dispose();Samples.Dispose();Wave.Dispose();Explorer.Dispose();Editor.Dispose();
    }
}
