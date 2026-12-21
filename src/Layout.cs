using System.Text.Json;
namespace VolcaDesk;

record PanelLayout(int X,int Y,int Width,int Height,bool Visible,bool Rolled){
    internal Rectangle BoundsOn(Rectangle area,Size minimum){
        int width=Math.Clamp(Width,minimum.Width,Math.Max(minimum.Width,area.Width));
        int height=Math.Clamp(Height,minimum.Height,Math.Max(minimum.Height,area.Height));
        int x=Math.Clamp(X,area.Left,Math.Max(area.Left,area.Right-width));
        int y=Math.Clamp(Y,area.Top,Math.Max(area.Top,area.Bottom-(Rolled?32:height)));
        return new(x,y,width,height);
    }
}
record DeckLayout(Appearance Theme,PanelLayout Main,PanelLayout Console,PanelLayout Patterns,PanelLayout Library,int Tempo,int Volume,int Version=0,PanelLayout? Waveform=null,
    PanelLayout? Explorer=null,string? Folder=null,bool TreeHidden=false,int TreeWidth=ExplorerWindow.DefaultTreeWidth,
    PanelLayout? Editor=null,int Part=0,UiLanguage Language=UiLanguage.English,bool LoopPattern=true,bool AutoEditor=true,
    bool ShowEmptySlots=true){
    // W 0.2.22 oba domyślne układy miały bibliotekę za oknem patternów lub pod nim.
    internal bool OldDefault()=>Patterns.X==Main.X+Main.Width && Patterns.Y==Main.Y &&
        ((Library.X==Patterns.X+Patterns.Width && Library.Y==Main.Y) ||
         (Library.X==Patterns.X && Library.Y==Patterns.Y+Patterns.Height));
    internal static string DefaultPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VolcaDesk","layout.json");
    internal static DeckLayout? Read(string? path){
        if(path==null || !File.Exists(path))return null;
        try{
            using var file=File.OpenRead(path);
            if(file.Length>32768)return null;
            var state=JsonSerializer.Deserialize<DeckLayout>(file);
            if(state==null || !Enum.IsDefined(state.Theme) || state.Tempo is <40 or >240 || state.Volume is <0 or >100)return null;
            PanelLayout[] panels=[state.Main,state.Console,state.Patterns,state.Library];
            return panels.All(p=>p is {Width:>0,Height:>0})?state:null;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){return null;}
    }
    internal void Write(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,JsonSerializer.Serialize(this));
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}

abstract partial class DeckWindow {
    internal PanelLayout Remember(bool hidden){
        var b=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
        return new(b.X,b.Y,b.Width,RolledUp?savedHeight:b.Height,Visible || hidden,RolledUp);
    }
    internal void Place(PanelLayout state){
        var area=Screen.FromPoint(new Point(state.X,state.Y)).WorkingArea;
        Bounds=state.BoundsOn(area,MinimumSize);
        // Każdy pasek ma już zapisaną własną pozycję. Nie przesuwaj ponownie stosu.
        if(state.Rolled){
            savedHeight=Height;
            MinimumSize=new(MinimumSize.Width,1);
            Height=(int)Math.Round(BarHeight*ScaleUI);
        }
        if(!IsMain && state.Visible)Show();
    }
}

sealed partial class Workspace {
    internal void RestoreLayout(string? path){
        var state=DeckLayout.Read(path);
        Explorer.TreeHidden=state?.TreeHidden??false;
        Explorer.TreeWidth=state is {TreeWidth:>0}?state.TreeWidth:ExplorerWindow.DefaultTreeWidth;
        Explorer.Browse(string.IsNullOrEmpty(state?.Folder)?ExplorerWindow.Music:state.Folder);
        if(state==null){
            StartLayout();
            return;
        }
        ApplySettings(Enum.IsDefined(state.Language)?state.Language:Language,state.Theme,state.LoopPattern,state.AutoEditor);
        Samples.SetShowEmptySlots(state.ShowEmptySlots);
        Main.Audio.Tempo=state.Tempo;
        Main.Audio.Volume=state.Volume;
        if(state.Version==0){
            if(state.OldDefault()){
                Arrange(Screen.FromPoint(new(state.Main.X,state.Main.Y)).WorkingArea,Main.DeviceDpi/96f,state.Console.Visible);
                return;
            }
            // Zachowaj własne położenia. Tylko przy aktualizacji pokaż obie listy.
            state=state with{Patterns=state.Patterns with{Visible=true,Rolled=false},
                Library=state.Library with{Visible=true,Rolled=false}};
        }
        Main.Place(state.Main);
        Log.Place(state.Console);
        Patterns.Place(state.Patterns);
        Samples.Place(state.Library);
        if(state.Waveform is {Width:>0,Height:>0} wave)Wave.Place(wave);
        else PlaceWave(Screen.FromControl(Main).WorkingArea);
        // W starszych układach ekranik mógł być paskiem, a pod nim przypięty panel.
        Main.Expand();
        if(state.Explorer is {Width:>0,Height:>0} explorer)Explorer.Place(explorer);
        else{
            var area=Screen.FromControl(Main).WorkingArea;
            int width=Math.Clamp(Main.Left-area.Left,Explorer.MinimumSize.Width,Explorer.SizeAt(Main.ScaleUI).Width);
            int height=Math.Clamp(Samples.Bottom-Main.Top,Explorer.MinimumSize.Height,Math.Max(Explorer.MinimumSize.Height,area.Bottom-Main.Top));
            int x=Main.Left-width,y=Main.Top;
            if(x<area.Left){
                x=area.Left;
                if(area.Bottom-Samples.Bottom>=Explorer.MinimumSize.Height){
                    y=Samples.Bottom;height=Math.Min(height,area.Bottom-y);
                }
            }
            Explorer.Bounds=new(x,y,width,height);
            Explorer.Show();
        }
        Editor.Part=Math.Clamp(state.Part,0,9);
        if(state.Editor is {Width:>0,Height:>0} editor)Editor.Place(editor);
        else PlaceEditor(Screen.FromControl(Patterns).WorkingArea);
        Main.Activate();
        RaiseGroup(Main);
    }
    internal void SaveLayout(string? path){
        if(path==null)return;
        PanelLayout Panel(DeckWindow w)=>w.Remember(hiddenWithMain.Contains(w));
        var state=new DeckLayout(Theme,Panel(Main),Panel(Log),Panel(Patterns),Panel(Samples),Main.Audio.Tempo,Main.Audio.Volume,Version:1,Waveform:Panel(Wave),
            Explorer:Panel(Explorer),Folder:Explorer.Folder,TreeHidden:Explorer.TreeHidden,TreeWidth:Explorer.TreeWidth,
            Editor:Panel(Editor),Part:Editor.Part,Language:Language,LoopPattern:Main.Audio.LoopPattern,AutoEditor:AutoEditor,
            ShowEmptySlots:Samples.ShowEmptySlots);
        try{state.Write(path);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){Log.Add("Nie udało się zapisać ustawień okien. "+e.Message);}
    }
}
