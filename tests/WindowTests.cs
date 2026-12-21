using System.Runtime.InteropServices;
using System.Text;
using Edge=VolcaDesk.DeckWindow.Edge;
namespace VolcaDesk;

abstract partial class DeckWindow {
    internal void ClickReceive(bool secondClick=false){
        int x=W/2,y=H/2+16;
        if(!secondClick){Mouse(x,y);return;}
        var args=new MouseEventArgs(MouseButtons.Left,2,(int)(x*ScaleUI),(int)(y*ScaleUI),0);
        OnMouseDown(args);OnMouseUp(args);
    }
    internal void CheckNoFullScreen(){
        var old=Bounds;
        Message msg=default;
        ProcessCmdKey(ref msg,Keys.F11);
        int x=Width/2,y=(int)(16*ScaleUI);
        OnMouseDown(new(MouseButtons.Left,2,x,y,0));
        OnMouseUp(new(MouseButtons.Left,2,x,y,0));
        Application.DoEvents();
        Library.Check(!MaximizeBox && WindowState==FormWindowState.Normal && Bounds==old,"Pełny ekran "+Text);
    }
    internal void Press(Keys key){
        Message msg=default;
        Library.Check(ProcessCmdKey(ref msg,key),"Klawisz "+key);
    }
    internal void Mouse(int x,int y,int dx=0,int dy=0,bool pump=true){
        int px=(int)Math.Round((x<0?W+x:x)*ScaleUI),py=(int)Math.Round((y<0?H+y:y)*ScaleUI);
        var point=PointToScreen(new(px+dx,py+dy));
        OnMouseDown(new(MouseButtons.Left,1,px,py,0));
        if(dx!=0 || dy!=0)OnMouseMove(new(MouseButtons.Left,1,px+dx,py+dy,0));
        var end=PointToClient(point);
        OnMouseUp(new(MouseButtons.Left,1,end.X,end.Y,0));
        OnMouseLeave(EventArgs.Empty);
        if(pump)Application.DoEvents();
    }
}

sealed partial class Workspace {
    [DllImport("user32.dll",ExactSpelling=true)]
    static extern int GetWindowLongW(nint window,int index);
    [DllImport("user32.dll")]
    static extern nint GetActiveWindow();

    internal void CheckTitleBars(){
        Library.Check(menu.Items.Cast<ToolStripItem>().Concat(view.DropDownItems.Cast<ToolStripItem>())
            .All(i=>i.Text?.Contains("ekran",StringComparison.OrdinalIgnoreCase)!=true),"Pełny ekran w menu");
        const int GWL_EXSTYLE=-20,WS_EX_TOOLWINDOW=0x80,WS_EX_APPWINDOW=0x40000,WS_EX_NOACTIVATE=0x08000000;
        foreach(var w in windows){
            int style=GetWindowLongW(w.Handle,GWL_EXSTYLE);
            int flags=style & (WS_EX_TOOLWINDOW|WS_EX_APPWINDOW|WS_EX_NOACTIVATE);
            Library.Check(w.ShowInTaskbar==(w==Main) && w.ShowIcon==(w==Main) &&
                flags==(w==Main?WS_EX_APPWINDOW:WS_EX_TOOLWINDOW),$"Styl okna {w.Text} {style:X}");
            using var bmp=new Bitmap(w.Width,w.Height);
            w.DrawToBitmap(bmp,w.ClientRectangle);
            int gray=0,left=w.Width,right=0;
            int Px(int units)=>(int)Math.Round(units*w.ScaleUI);
            for(int y=Px(8);y<Px(24);y++)
                for(int x=Px(5);x<w.Width-Px(5);x++)
                    if(bmp.GetPixel(x,y)==Color.FromArgb(0x97,0x95,0x95)){
                        gray++;left=Math.Min(left,x);right=Math.Max(right,x);
                    }
            Library.Check(w==Main?gray>50 && Math.Abs(left+right-w.Width)<=4:gray==0,
                $"Pozycja VDESK na pasku {w.Text} w {Theme}, od {left} do {right}, szerokość {w.Width}");
            bool Mark(int y)=>bmp.GetPixel(w.Width-Px(42),Px(y))==Color.FromArgb(0x29,0x2a,0x2b);
            if(!w.RolledUp)Library.Check(Mark(w==Main?20:12) && !Mark(16) && !Mark(w==Main?12:20),
                "Pozycja kreski "+w.Text);
        }
    }

    internal void CheckRollFocus(){
        void CheckMain(DeckWindow panel){
            // Aktywne okno wątku testów, także gdy na pierwszym planie jest inna aplikacja.
            Library.Check(panel.RolledUp && GetActiveWindow()==Main.Handle && Main.ContainsFocus && !panel.ContainsFocus,
                $"Panel {panel.Text}, zwinięty {panel.RolledUp}, fokus panelu {panel.ContainsFocus}, aktywne okno {Form.ActiveForm?.Text??"brak"}, fokus ekranika {Main.ContainsFocus}");
        }
        foreach(var panel in new DeckWindow[]{Log,Patterns,Samples}){
            panel.Focus();
            Library.Check(panel.ContainsFocus,"Panel nie dostał fokusu przed zwinięciem");
            panel.Mouse(-42,16);
            CheckMain(panel);
            panel.Focus();
            panel.Mouse(120,15,34,32);
            CheckMain(panel);
            panel.Focus();
            panel.Mouse(-42,16);
            Library.Check(!panel.RolledUp && panel.ContainsFocus,"Rozwinięty panel utracił fokus");
        }
        Arrange();
        Console.WriteLine("OK main window active after folding or moving each tool bar, expanded panels keep keyboard focus");
    }

    internal void CheckTaskbarReturn(){
        const uint Next=2,NoActivateOrMove=1|2|0x10|0x200;
        using var cover=new Form{StartPosition=FormStartPosition.Manual,Bounds=Main.Bounds,ShowInTaskbar=false};
        Wave.Reveal();Editor.Reveal();
        Patterns.Mouse(-42,16);
        var bounds=windows.Select(w=>w.Bounds).ToArray();
        void CheckGroup(){
            Application.DoEvents();
            Library.Check(Main.ContainsFocus && Patterns.RolledUp && !Log.Visible &&
                bounds.SequenceEqual(windows.Select(w=>w.Bounds)),"Powrót zmienił fokus, układ lub zwinięcie");
            nint previous=Main.Handle;
            foreach(var panel in focusOrder.Where(w=>w!=Main && w!=Log)){
                Library.Check(panel.Floating && GetWindow(previous,Next)==panel.Handle,
                    "Po powrocie z paska inne okno zasłania "+panel.Text);
                previous=panel.Handle;
            }
        }
        void PlaceBehind(nint handle,nint after){
            Library.Check(SetWindowPos(handle,after,0,0,0,0,NoActivateOrMove) &&
                GetWindow(after,Next)==handle,"Ustawienie kolejności okien w próbie powrotu");
        }
        cover.Show();cover.Focus();Application.DoEvents();
        Main.Focus();
        // Windows kończy ustawianie kolejności już po zdarzeniu Activated.
        PlaceBehind(cover.Handle,Main.Handle);
        CheckGroup();
        // Tylko ekranik dostaje nowe miejsce w kolejności, bez zmiany fokusu.
        PlaceBehind(cover.Handle,Main.Handle);
        PlaceBehind(Main.Handle,cover.Handle);
        var before=GetWindow(cover.Handle,3); // GW_HWNDPREV
        Library.Check(SetWindowPos(Main.Handle,before,0,0,0,0,NoActivateOrMove) &&
            GetWindow(Main.Handle,Next)==cover.Handle && Main.ContainsFocus,"Przygotowanie powrotu bez aktywacji");
        CheckGroup();
        cover.Focus();Main.Focus();cover.Focus();Application.DoEvents();
        // Między różnymi aplikacjami mogą znajdować się też inne okna systemowe.
        var behind=new HashSet<nint>();
        for(var h=GetWindow(cover.Handle,Next);h!=0 && behind.Add(h);h=GetWindow(h,Next)){}
        Library.Check(cover.ContainsFocus && windows.Where(w=>w.Visible).All(w=>behind.Contains(w.Handle)),
            "Opóźniona aktywacja przesłoniła kolejną aplikację");
        Console.WriteLine("OK taskbar activation, late stacking, z-order only, quick switch away, hidden and rolled panels");
    }

    internal void CheckSwitching(){
        // Osobny formularz zasłania okna aplikacji podczas testu zmiany aktywnego okna.
        using var cover=new Form{StartPosition=FormStartPosition.Manual,Bounds=Main.Bounds,ShowInTaskbar=false};
        void SwitchTo(params DeckWindow[] order){
            const uint GW_HWNDNEXT=2;
            cover.Focus();Application.DoEvents();
            Library.Check(cover.ContainsFocus,"Okno testowe nie przejęło fokusu");
            order[0].Focus();Application.DoEvents();
            Library.Check(order[0].ContainsFocus,"Panel przejął fokus po powrocie");
            for(int i=1;i<order.Length;i++)
                Library.Check(GetWindow(order[i-1].Handle,GW_HWNDNEXT)==order[i].Handle,
                    $"Kolejność po powrocie do {order[0].Text}, oczekiwano {order[i].Text}");
        }
        Samples.Close();
        Log.Mouse(-42,16);
        Patterns.Focus();
        var old=windows.Select(w=>w.Bounds).ToArray();
        cover.Show();
        SwitchTo(Main,Patterns,Log);
        SwitchTo(Log,Main,Patterns);
        SwitchTo(Main,Log,Patterns);
        Library.Check(!Samples.Visible && Log.RolledUp && old.SequenceEqual(windows.Select(w=>w.Bounds)),
            "Zmiana aplikacji zmieniła układ, zwinięcie lub widoczność paneli");
        Main.Mouse(-42,16);
        Library.Check(Main.WindowState==FormWindowState.Minimized && !Main.RolledUp,"Minimalizacja z przycisku");
        Library.Check(!Log.Visible && !Patterns.Visible && !Samples.Visible,"Panele zostały po minimalizacji systemowej");
        Main.WindowState=FormWindowState.Normal;
        Application.DoEvents();
        Library.Check(Log.Visible && Log.RolledUp && Patterns.Visible && !Samples.Visible &&
            old.SequenceEqual(windows.Select(w=>w.Bounds)),"Przywrócenie z paska zadań zmieniło układ");
        Arrange();
        SwitchTo(Main,Samples,Patterns,Log);
        Console.WriteLine("OK window group activation, stacking, focus, minimize/restore, closed and rolled panels");
    }

    internal void BankCommand(string text,bool save=false){
        Main.Mouse(19,16,pump:false);
        var saveCommand=menu.Items.OfType<ToolStripMenuItem>().Single(i=>i.ShortcutKeyDisplayString=="Ctrl+S");
        var item=save?saveCommand:menu.Items[0];
        Library.Check(menu.Visible && item.Enabled && item.Text!.Replace("&","").StartsWith(text) &&
            saveCommand.Enabled==Main.CanSave,"Polecenie w menu "+text);
        item.PerformClick();
        menu.Close();Application.DoEvents();
    }
    internal void CheckMenu(){
        Main.Mouse(19,16,pump:false);
        Library.Check(menu.Visible && menu.Items[0].Enabled && menu.Items[1].Enabled && menu.Items[3].Enabled && menu.Items.Contains(view)
            && menu.Items.Contains(colors),"Menu pod strzałką");
        menu.Close();
        Main.Press(Keys.Alt|Keys.W);
        Library.Check(menu.Visible && view.DropDown.Visible,"Alt+W");
        CheckViewMarks();
        menu.Close();
        Main.Press(Keys.Alt|Keys.B);
        Library.Check(menu.Visible && menu.Items[0].Text!.Contains("Pobierz"),"Alt+B");
        menu.Close();
    }
    internal void PickTheme(Appearance theme){
        Main.Activate();Application.DoEvents();
        Main.Mouse(19,16,pump:false);
        colors.ShowDropDown();
        var choices=colors.DropDownItems.Cast<ToolStripMenuItem>();
        var selected=choices.Single(i=>theme.Equals(i.Tag));
        selected.PerformClick();menu.Close();Application.DoEvents();
        Library.Check(Theme==theme && choices.Single(i=>i.Checked)==selected,"Wybór kolorystyki "+theme);
    }
    void CheckViewMarks(){
        var items=view.DropDownItems.OfType<ToolStripMenuItem>().ToDictionary(i=>i.Text!.Replace("&",""));
        Library.Check(items["Konsola"].Checked==Log.Visible &&
            items["Patterny i tracki"].Checked==Patterns.Visible && items["Pattern Editor"].Checked==Editor.Visible &&
            items["Biblioteka"].Checked==Samples.Visible && items["Waveform"].Checked==Wave.Visible &&
            items["Eksplorator"].Checked==Explorer.Visible && !items["Ułóż okna"].Checked,
            "Zaznaczenie w menu Widok nie odpowiada widocznym panelom");
    }
    internal void Pick(string label,string? preview=null){
        Main.Activate();Application.DoEvents();
        Main.Mouse(19,16,pump:false);
        Library.Check(menu.Visible,"Menu Widok nie otworzyło się dla "+label);
        view.ShowDropDown();
        CheckViewMarks();
        if(preview!=null){
            using var image=new Bitmap(view.DropDown.Width,view.DropDown.Height);
            view.DropDown.DrawToBitmap(image,view.DropDown.ClientRectangle);
            image.Save(Path.ChangeExtension(preview,"view.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        var item=view.DropDownItems.Cast<ToolStripItem>().Single(i=>i.Text?.Replace("&","")==label);
        item.PerformClick();menu.Close();Application.DoEvents();
    }
    internal void CheckCounts(Bitmap bmp){
        int Px(int units)=>(int)Math.Round(units*Main.ScaleUI);
        int text=0;
        for(int y=Px(97);y<Px(124);y++)
            for(int x=Px(169);x<Main.Width-Px(27);x++){
                var c=bmp.GetPixel(x,y);
                if(Theme!=Appearance.Winamp)Library.Check(Math.Abs(c.R-c.G)<10 && Math.Abs(c.G-c.B)<10,"Kolor pasków pojemności w skórce "+Theme);
                if(Theme==Appearance.Volca?c.G<100:c.G>135)text++;
            }
        Library.Check(text>80,"Brak wskaźnika pamięci w skórce "+Theme);
    }
    internal void CheckPortMessage(string? preview){
        foreach(var theme in Enum.GetValues<Appearance>()){
            PickTheme(theme);
            using var bmp=new Bitmap(Main.Width,Main.Height);
            Main.DrawToBitmap(bmp,Main.ClientRectangle);
            int gray=0;
            int Px(int units)=>(int)Math.Round(units*Main.ScaleUI);
            for(int y=Px(42);y<Px(90);y++)
                for(int x=Px(169);x<Px(y<Px(68)?425:530);x++){
                    var c=bmp.GetPixel(x,y);
                    Library.Check(c.R-c.G<12,"Czerwony tekst przy zajętym porcie");
                    if(theme==Appearance.Volca?c.G<100:c.G>150)gray++;
                }
            Library.Check(gray>100,"Niewidoczny komunikat zajętego portu");
            CheckCounts(bmp);
            if(preview!=null)bmp.Save(Path.ChangeExtension(preview,"port-"+theme+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
        Console.WriteLine("OK neutral port status and details in all four themes");
    }
    internal void Preview(string? path,string name){
        if(path==null)return;
        var visible=windows.Where(w=>w.Visible).ToArray();
        var bounds=visible.Select(w=>w.Bounds).Aggregate(Rectangle.Union);
        using var bitmap=new Bitmap(bounds.Width+24,bounds.Height+24);
        using var g=Graphics.FromImage(bitmap);
        g.Clear(Color.FromArgb(78,78,79));
        foreach(var w in visible){
            using var render=new Bitmap(w.Width,w.Height);
            w.DrawToBitmap(render,w.ClientRectangle);
            g.DrawImageUnscaled(render,w.Left-bounds.Left+12,w.Top-bounds.Top+12);
        }
        bitmap.Save(Path.ChangeExtension(path,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }
}

static partial class Tests {
    static Fixture Example(){
        var io=new Fixture();
        string[] names=["Kick 909","Snare room","Clap tape","Hat closed","Hat open","Tom low","Rimshot","Shaker","Bass velvet","Chord dusty","Kick punch","Bass reverse","Woodblock","Hat short","Tape loop","Perc 03"];
        ushort[] beats=[0x1111,0x1010,0x9090,0xaaaa,0x4444,0x0500,0x2008,0xb6b6,0x4949,0x2082];
        for(int i=0;i<names.Length;i++)
            io.source.Slots[i]=new(names[i],65535,16384,new byte[3000+2202*i]);
        for(int i=0;i<16;i++){
            var p=io.source.Patterns[i];
            p[8]=0xff;p[9]=(byte)(i==15?0x7f:0xff);
            string label=new[]{"Intro","Groove A","Groove B","Fill","Break","Verse","Hook","Outro"}[i%8];
            Encoding.ASCII.GetBytes(label+(i>7?" II":"")).CopyTo(p,16);
            for(int j=0;j<10;j++){
                int pos=128+768*j;
                p[pos]=(byte)((j+i)%names.Length);
                p[pos+2]=(byte)beats[j];p[pos+3]=(byte)(beats[j]>>8);
            }
        }
        io.source.Patterns[15][7040]=199;
        io.source.Patterns[1][7040]=io.source.Patterns[1][128];
        return io;
    }
    static void CheckPatternHeaders(PatternWindow panel){
        // Home i End odnoszą się do ostatnio wybranej kolumny.
        panel.ClickPatternRow(0);
        using var first=new Bitmap(panel.Width,panel.Height);
        using var last=new Bitmap(panel.Width,panel.Height);
        panel.Press(Keys.Home);
        panel.DrawToBitmap(first,panel.ClientRectangle);
        panel.Press(Keys.End);
        panel.DrawToBitmap(last,panel.ClientRectangle);
        Library.Check(panel.Index==15,"Brak zmiany patternu");
        for(int y=(int)Math.Ceiling(31*panel.ScaleUI);y<52*panel.ScaleUI;y++)
            for(int x=0;x<panel.Width;x++)
                Library.Check(first.GetPixel(x,y)==last.GetPixel(x,y),"Nagłówek powtarza wybór patternu");
        panel.Press(Keys.Home);
    }

    static void EmptyPanelTests(string? preview){
        using var opening=new ManualResetEventSlim();
        int opens=0,restarts=0;
        using var form=new Desk{
            OpenPort=token=>{
                opens++;opening.Set();
                token.WaitHandle.WaitOne(4000);
                token.ThrowIfCancellationRequested();
                return new Fixture();
            },
            ProbeUsb=(_,_)=>null,
            RestartDevice=_=>{restarts++;return Task.FromResult(5);}
        };
        form.Show();Application.DoEvents();
        var ws=form.Workspace;
        var p=ws.Patterns;var b=ws.Samples;
        Library.Check(p.Visible && b.Visible && !ws.Log.Visible && b.Top==form.Bottom && b.Left==form.Left &&
            b.Right==form.Right && form.ReceiveLabel=="POBIERZ BIBLIOTEKĘ","Początkowy układ bez banku");
        ws.Preview(preview,"start");
        p.Mouse(30,80);
        Library.Check(!form.Busy,"Kliknięcie obok przycisku");
        p.ClickReceive();Until(()=>opening.IsSet);
        p.ClickReceive(true);
        Library.Check(form.Busy && form.ReceiveLabel=="ANULUJ POBIERANIE" && opens==1,"Dwuklik przerwał odbiór");
        ws.Preview(preview,"receiving");
        b.ClickReceive();
        Until(()=>!form.Busy && form.ReleaseComplete);
        Library.Check(form.Status=="ANULOWANO" && form.ReceiveLabel=="POBIERZ BIBLIOTEKĘ","Anulowanie z Biblioteki");
        form.OpenPort=_=>throw new PortBusyException();
        b.Press(Keys.Enter);Until(()=>!form.Busy);
        Library.Check(form.ReceiveLabel=="SPRÓBUJ PONOWNIE","Brak ponowienia po błędzie");
        ws.Preview(preview,"retry");
        var receiver=Example();
        form.OpenPort=_=>{opens++;return receiver;};
        p.Press(Keys.Enter);Until(()=>!form.Busy);
        Library.Check(opens==2 && restarts==0 && form.CanSave && p.Bank==form.PendingBank && b.Bank==p.Bank &&
            receiver.patterns==16 && receiver.identifications==1,"Panele nie współdzielą odbioru");
        ws.Preview(preview,"loaded");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK both empty panels, shared download, double-click, cancel across windows, retry and display one bank");
    }
    static void WindowTests(string? preview){
        EmptyPanelTests(preview);
        using(var opening=new ManualResetEventSlim())
        using(var temp=new Desk{
            OpenPort=token=>{opening.Set();token.WaitHandle.WaitOne(4000);token.ThrowIfCancellationRequested();return new Fixture();},
            ProbeUsb=(_,_)=>null,RestartDevice=_=>throw new InvalidOperationException()
        }){
            temp.Show();Application.DoEvents();
            temp.Workspace.BankCommand("Pobierz bibliotekę");
            Until(()=>opening.IsSet);
            temp.Workspace.BankCommand("Anuluj pobieranie");
            Until(()=>!temp.Busy && temp.ReleaseComplete);
            Library.Check(temp.Status=="ANULOWANO" && !temp.CanSave,"Anulowanie z menu");
            temp.OpenPort=_=>new Fixture();
            temp.Workspace.BankCommand("Pobierz bibliotekę");
            Until(()=>!temp.Busy);
            temp.PickFile=_=>DialogResult.Cancel;
            temp.Workspace.BankCommand("Zapisz bibliotekę",true);
            Library.Check(temp.Detail.Contains("Anulowano zapis") && temp.CanSave,"Zapis z menu");
            temp.MarkSaved();temp.Close();Until(()=>temp.IsDisposed);
        }
        Console.WriteLine("OK download, cancel, download again and save from the arrow menu");
        using var form=new Desk();form.Show();Application.DoEvents();
        var ws=form.Workspace;var log=ws.Log;var p=ws.Patterns;var b=ws.Samples;
        Library.Check(ws.Theme==Appearance.Classic,"Nowa skórka zmieniła domyślny widok");
        Library.Check(!log.Visible,"Konsola otwarta przy pierwszym uruchomieniu");
        ws.Pick("Konsola",preview);
        Console.WriteLine($"Okna {Screen.FromControl(form).WorkingArea}, DPI {form.DeviceDpi}, ekranik {form.Bounds}, konsola {log.Bounds}, patterny {p.Bounds}, biblioteka {b.Bounds}");
        Library.Check(form.Bottom==b.Top && b.Left==form.Left && b.Width==form.Width && p.Left==form.Right &&
            p.Top==form.Top && log.Left==p.Left && log.Top==p.Bottom && log.Bottom==b.Bottom,"Układ początkowy");
        ws.CheckRollFocus();
        ws.CheckSwitching();
        ws.Preview(preview,"empty");
        using var io=Example();
        form.OpenPort=_=>io;
        var read=form.Transfer();
        log.Close();p.Close();b.Close();
        Library.Check(!log.Visible && !p.Visible && !b.Visible,"Ukrycie podczas pobrania");
        Until(()=>read.IsCompleted);
        Library.Check(form.CanSave && form.CanRelease && !log.Visible && !p.Visible && !b.Visible,"Transfer przy ukrytych oknach");
        ws.Pick("Konsola");ws.Pick("Patterny i tracki");ws.Pick("Biblioteka");
        Library.Check(log.Visible && log.Latest.Contains("Pobrano") && b.Visible && p.Visible,"Przywrócenie okien przez menu");
        var bank=form.PendingBank!;
        Library.Check(bank==p.Bank && bank==b.Bank && bank.PatternName(0)=="Intro" && bank.GetTrack(0,0)==new Track(0,0x1111)
            && bank.GetTrack(15,9)==new Track(199,0x2082) && bank.ActiveSteps(15)==0x7fff,"Odczyt tracków");
        p.Mouse(64,68);p.Mouse(267,99);
        Library.Check(b.Selection==0 && ws.Editor.Visible && ws.Editor.Part==0,"Pierwszy slot");
        ws.Editor.Close();
        var placement=new[]{form.Bounds,log.Bounds,p.Bounds,b.Bounds};
        foreach(var theme in Enum.GetValues<Appearance>()){
            ws.PickTheme(theme);
            ws.CheckTitleBars();
            CheckPatternHeaders(p);
            using var display=new Bitmap(form.Width,form.Height);
            form.DrawToBitmap(display,form.ClientRectangle);
            ws.CheckCounts(display);
            if(theme==Appearance.Winamp){
                int green=0,gold=0;
                for(int y=0;y<display.Height;y++)
                    for(int x=0;x<display.Width;x++){
                        var c=display.GetPixel(x,y);
                        if(c.G>220 && c.R<115 && c.B<120)green++;
                        if(c.R==255 && c.G==206 && c.B==104 && y<32*form.ScaleUI)gold++;
                    }
                Library.Check(green>300 && gold>40,"Brak zielonego wyświetlacza lub złotych pasków Winampa");
            }
            Library.Check(placement.SequenceEqual(new[]{form.Bounds,log.Bounds,p.Bounds,b.Bounds}) &&
                b.Selection==0 && p.Index==0 && form.PendingBank==bank && io.closed==0 && io.patterns==16,
                "Zmiana kolorów wpłynęła na układ, bank lub MIDI");
            ws.Preview(preview,theme==Appearance.Classic?"workspace":theme.ToString().ToLowerInvariant());
        }
        p.Press(Keys.Down);
        for(int i=0;i<10;i++){
            p.Mouse(201,97+i*28);
            Library.Check(b.Selection==(i==9?1:i+1),"Błędny slot po kliknięciu tracku "+(i+1));
        }
        p.ClickPatternRow(0);p.Mouse(201,97);ws.Editor.Close();
        ws.PickTheme(Appearance.Classic);
        Console.WriteLine("OK static pattern and track headers in four themes, unchanged windows and MIDI, ten track rows including duplicate slots");
        var compact=new Rectangle(0,0,1280,720);
        ws.Arrange(compact,1.25f);
        Library.Check(compact.Contains(log.Bounds) && compact.Contains(b.Bounds) && b.Top==form.Bottom &&
            form.Left==b.Left && form.Right==b.Right && log.Bottom==b.Bottom,"Układ na małym ekranie");
        ws.Preview(preview,"compact");
        var portrait=new Rectangle(0,0,768,1280);
        ws.Arrange(portrait,1.25f);
        Library.Check(portrait.Contains(log.Bounds) && b.Top==form.Bottom && form.Left==b.Left && form.Right==b.Right &&
            p.Top==b.Bottom && log.Top==p.Bottom,$"Układ w pionie {form.Bounds}, biblioteka {b.Bounds}, patterny {p.Bounds}, konsola {log.Bounds}");
        ws.Arrange();
        p.Mouse(64,352);
        Library.Check(p.Index==15,"Wybór ostatniego patternu");
        b.Mouse(-19,15);
        Library.Check(!b.Visible,"Zamknięcie Biblioteki");
        p.Mouse(268,348);
        Library.Check(b.Visible && b.Selection==199 && ws.Editor.Visible && ws.Editor.Part==9,"Kliknięcie ostatniego tracku");
        ws.Editor.Close();
        p.Press(Keys.Left);p.Mouse(-19,15);form.Press(Keys.F4);
        Library.Check(p.Visible && p.Index==14 && io.closed==0,"Wybór nie przetrwał zamknięcia");
        ws.Pick("Waveform");
        var entries=new (string Name,DeckWindow Panel)[]{
            ("Konsola",log),("Patterny i tracki",p),("Biblioteka",b),("Waveform",ws.Wave)
        };
        foreach(var (name,panel) in entries){
            var before=panel.Bounds;
            ws.Pick(name);
            Library.Check(!panel.Visible && entries.All(e=>e.Panel.Visible==(e.Panel!=panel)),
                "Widok nie zamknął wyłącznie panelu "+name);
            ws.Pick(name);
            Library.Check(panel.Floating && panel.Bounds==before && p.Index==14 && b.Selection==199 &&
                form.PendingBank==bank && form.CanRelease && io.closed==0,"Przywrócenie panelu "+name);
        }
        ws.Pick("Waveform");
        ws.CheckMenu();
        var all=new DeckWindow[]{form,log,p,b};
        foreach(var w in all){
            w.Activate();var original=w.Bounds;
            w.Mouse(-8,-8,40,25);
            int expectedHeight=original.Height+25;
            if(w==form)expectedHeight=Math.Min(expectedHeight,(int)Math.Round((original.Width+40)*226d/556));
            Library.Check(w.Width==original.Width+40 && w.Height==expectedHeight,"Skalowanie "+w.Text);
            w.Press(Keys.Control|Keys.Add);
            Library.Check(w.Width>original.Width,"Powiększenie "+w.Text);
            var resized=w.Bounds;
            w.CheckNoFullScreen();
            w.Mouse(-42,16);
            if(w==form){
                Library.Check(!w.RolledUp && w.WindowState==FormWindowState.Minimized && !log.Visible && !p.Visible && !b.Visible,
                    "Okno główne nie schowało zestawu");
                w.WindowState=FormWindowState.Normal;Application.DoEvents();
            }else{
                Library.Check(w.RolledUp && w.Floating && w.Width==resized.Width && w.Location==resized.Location &&
                    w.Height==(int)Math.Round(32*w.ScaleUI),"Zwijanie "+w.Text);
                w.Mouse(-42,16);
            }
            Library.Check(w.Floating && !w.RolledUp && w.Bounds==resized,"Przywrócenie "+w.Text);
            w.Bounds=original;
        }
        ws.Arrange();
        var panels=new DeckWindow[]{log,p,b};
        p.Mouse(-42,16);b.Mouse(-42,16);log.Mouse(-42,16);
        Library.Check(panels.All(w=>w.RolledUp) && form.CanRelease && io.closed==0,"Zwinięcie trzech paneli");
        foreach(var theme in Enum.GetValues<Appearance>().Reverse()){
            ws.PickTheme(theme);
            ws.CheckTitleBars();
            var saved=all.Select(w=>w.Bounds).ToArray();
            form.Mouse(-42,16);
            Library.Check(form.WindowState==FormWindowState.Minimized && panels.All(w=>!w.Visible),"Minimalizacja w "+theme);
            form.WindowState=FormWindowState.Normal;Application.DoEvents();
            Library.Check(panels.All(w=>w.RolledUp && w.Visible) && !form.RolledUp && saved.SequenceEqual(all.Select(w=>w.Bounds))
                && form.CanRelease && io.closed==0,"Powrót po minimalizacji w "+theme);
        }
        Console.WriteLine("OK centered VDESK, menu arrow, no fullscreen, upper shade marks and lower minimize mark, MIDI retained in four themes");
        ws.Preview(preview,"bars");
        ws.Pick("Patterny i tracki");
        Library.Check(!p.Visible && log.Visible && b.Visible,"Zamknięcie zwiniętego panelu z menu Widok");
        ws.Pick("Patterny i tracki");
        Library.Check(p.Floating && !p.RolledUp && !form.RolledUp && p.Index==14 && p.Bottom==log.Top,
            $"Przywrócenie panelu z przypiętą Konsolą z menu Widok, pattern {p.Index}, widoczny {p.Floating}, zwinięty {p.RolledUp}, dół {p.Bottom}, góra konsoli {log.Top}");
        Console.WriteLine("OK View toggles all panels, checkmarks, rolled panel with attached console, selection and MIDI");
        b.Mouse(-19,15);form.Press(Keys.F2);
        Library.Check(b.Visible && !b.RolledUp && b.Selection==199,"Przywrócenie zamkniętego paska");
        var oldLog=log.Bounds;
        log.Mouse(190,15,49,45);
        log.Mouse(-42,16);
        Library.Check(!log.RolledUp && log.Left==oldLog.Left+49 && log.Top==oldLog.Top+45,"Przesunięcie zwiniętego paska");
        form.Press(Keys.Control|Keys.D0);
        Library.Check(all.All(w=>w.Floating && !w.RolledUp),"Przywrócenie układu po zwinięciu");
        DisplaySizeTests(ws,preview);
        ResizeTests(ws);
        ws.Pick("Ułóż okna");
        var originalRects=all.Select(w=>w.Bounds).ToArray();
        form.Mouse(278,16,0,28);
        for(int i=0;i<4;i++){
            var expected=originalRects[i];expected.Offset(0,28);
            Library.Check(all[i].Bounds==expected,$"Wspólny ruch {all[i].Text} {all[i].Bounds} {expected}");
        }
        var anchor=form.Bounds;
        log.Mouse(190,16,47,45);
        var detached=log.Bounds;
        Library.Check(anchor==form.Bounds && log.Top==p.Bottom+45,"Odczepienie konsoli");
        form.Mouse(278,15,0,-36);
        Library.Check(detached==log.Bounds,"Wolna konsola przesunięta");
        ws.Arrange();
        log.Hide();p.Hide();
        form.Location=new(510,400);
        foreach(var to in new Point[]{new(form.Left-b.Width,form.Top),new(form.Left,form.Top-b.Height),
                new(form.Right,form.Top),new(form.Left,form.Bottom)}){
            b.Mouse(120,14,to.X-b.Left+3,to.Y-b.Top+3);
            Library.Check(b.Location==to,$"Biblioteka przy krawędzi {to}, wynik {b.Location}");
        }
        form.Press(Keys.Control|Keys.D0);
        Library.Check(p.Visible && log.Visible && b.Selection==199 && form.CanRelease && io.closed==0,"Odtworzenie układu");
        form.MarkSaved();form.Mouse(-19,15);Until(()=>form.IsDisposed);
        Library.Check(all.All(w=>w.IsDisposed) && io.closed==1,"Sprzątanie okien i portu");
        Console.WriteLine("OK four windows, menu, resize, minimize, roll up, detach, move, snap, bank, tracks, MIDI");
    }

    static void DisplaySizeTests(Workspace ws,string? preview){
        var form=ws.Main;
        ws.Log.Hide();ws.Patterns.Hide();ws.Samples.Hide();
        form.Bounds=new(200,240,556,180);
        form.Mouse(220,-2,0,180);
        Library.Check(form.Bounds==new Rectangle(200,240,556,226),"Za wysoki ekranik od dołu "+form.Bounds);
        form.Mouse(220,2,0,40);
        Library.Check(form.Bounds==new Rectangle(200,280,556,186),"Nie można obniżyć ekranika");
        form.Mouse(220,2,0,-200);
        Library.Check(form.Bounds==new Rectangle(200,240,556,226),"Górna krawędź przesuwa spód "+form.Bounds);
        form.Mouse(-2,70,278,0);
        Library.Check(form.Size==new Size(834,226),"Poszerzenie wymusiło wzrost wysokości");
        ws.Preview(preview,"wide");
        form.Mouse(210,-2,0,300);
        Library.Check(form.Size==new Size(834,339),"Nowy limit po poszerzeniu");
        ws.Preview(preview,"limit");
        form.Mouse(2,70,278,0);
        Library.Check(form.Bounds==new Rectangle(478,240,556,226),"Zwężenie z lewej "+form.Bounds);
        form.Mouse(2,2,-278,-230);
        Library.Check(form.Bounds==new Rectangle(200,127,834,339),"Przeciwległy róg zmienił położenie "+form.Bounds);
        form.Mouse(-2,80,-278,0);
        Library.Check(form.Size==new Size(556,226),"Zwężenie z prawej");
        form.Width=420;
        Library.Check(form.Height==171 && form.Width==420,"Zaokrąglenie limitu po zmianie szerokości");
        form.Mouse(220,-2,0,-80);
        Library.Check(form.Height==form.MinimumSize.Height && form.Width==420,"Dolny limit wysokości");
        form.Bounds=new(200,240,556,180);
        ws.Log.Bounds=new(form.Left,form.Top+234,556,300);
        ws.Log.Show();
        form.Mouse(210,-2,0,51);
        Library.Check(form.Height==226 && ws.Log.Height==300,"Przyciąganie powiększyło margines albo skróciło konsolę");
        ws.Log.Hide();
        form.Bounds=new(200,240,834,200);
        form.Press(Keys.Control|Keys.Shift|Keys.Add);
        Library.Check(form.Width>834 && form.Height>200 && form.Height<=Math.Round(form.Width*226d/556),"Skalowanie szerokiego okna klawiaturą");
        form.Size=new(556,800);
        Library.Check(form.Size==new Size(556,226),"Zmiana rozmiaru bez przyciągania przekroczyła limit");
        ws.Arrange();
        Console.WriteLine("OK display height cap, wide layout, edge anchors, corners, snapping, keyboard and independent log size");
    }

    static void ResizeTests(Workspace ws){
        var form=ws.Main;var p=ws.Patterns;var b=ws.Samples;var log=ws.Log;
        b.Hide();
        form.Bounds=new(300,275,556,200);
        p.Bounds=new(900,240,626,394);
        log.Bounds=new(270,515,556,168);
        var corner=Edge.Right|Edge.Bottom;
        var near=new Rectangle(300,275,597,237);
        Library.Check(ws.SnapResize(form,near,corner,true)==near,"Shift podczas skalowania");
        form.Mouse(-8,-8,41,37);
        Library.Check(form.Bounds==Rectangle.FromLTRB(300,275,900,515),"Przyciąganie prawego dolnego rogu "+form.Bounds);
        form.Bounds=new(650,400,556,200);
        p.Bounds=new(10,350,600,394);
        log.Bounds=new(650,195,556,168);
        form.Mouse(2,2,-37,-34);
        Library.Check(form.Bounds==Rectangle.FromLTRB(610,363,1206,600),"Przyciąganie lewego górnego rogu "+form.Bounds);
        log.Mouse(-42,16);
        log.Top=form.Bottom-215-log.Height;
        form.Mouse(200,2,0,log.Bottom-form.Top+3);
        Library.Check(form.Top==log.Bottom && form.Bottom==600,"Przyciąganie do zwiniętego paska");
        log.Hide();
        form.Bounds=new(300,275,556,226);
        p.Bounds=new(300,520,600,394);
        form.Mouse(-2,70,41,0);
        Library.Check(form.Right==897,"Zbyt dalekie okno wpłynęło na rozmiar");
        p.Top=form.Bottom;
        form.Mouse(-2,70,1,0);
        Library.Check(form.Right==p.Right && form.Left==300,"Wyrównanie krawędzi okien w kolumnie");
        p.Left=form.Left+form.MinimumSize.Width-3;
        p.Top=form.Top;
        form.Mouse(-2,70,-500,0);
        Library.Check(form.Width==form.MinimumSize.Width && form.Left==300,"Minimalna szerokość");
        form.Bounds=new(300,275,556,226);
        p.Left=942;
        form.Press(Keys.Control|Keys.Shift|Keys.Add);
        Library.Check(form.Width==form.SizeAt(1.15f).Width,"Shift podczas powiększania klawiaturą");
        form.Bounds=new(300,275,556,226);
        form.Press(Keys.Control|Keys.Add);
        Library.Check(form.Right==p.Left && form.Left==300,"Przyciąganie przy powiększaniu klawiaturą");
        p.Hide();
        var area=Screen.FromControl(form).WorkingArea;
        form.Mouse(2,70,area.Left-form.Left+3,0);
        Library.Check(form.Left==area.Left && form.Right==942,"Przyciąganie do brzegu pulpitu");
        Console.WriteLine("OK resize snap on both axes, same side, rolled bar, screen, keyboard, minimum and Shift");
    }
}
