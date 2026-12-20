namespace VolcaDesk;

sealed partial class Workspace {
    // Miejsca na pierwszy pokaz nie są widocznymi oknami i nie przyciągają myszy.
    bool placeWave,placeEditor;
    bool consoleInserted;
    internal void StartLayout()=>StartLayout(Screen.FromControl(Main).WorkingArea,Main.DeviceDpi/96f);
    internal void StartLayout(Rectangle area,float dpi){
        foreach(var window in windows){
            window.WindowState=FormWindowState.Normal;
            window.Expand();
        }
        Log.Hide();Wave.Hide();Editor.Hide();
        placeWave=placeEditor=consoleInserted=false;
        Explorer.TreeHidden=false;
        Explorer.TreeWidth=ExplorerWindow.DefaultTreeWidth;
        int leftMin=Explorer.MinimumSize.Width,midMin=Main.MinimumSize.Width,rightMin=Patterns.MinimumSize.Width;
        int upperMin=Math.Max(Explorer.MinimumSize.Height,Main.MinimumSize.Height+Samples.MinimumSize.Height);
        int lowerMin=Math.Max(Editor.MinimumSize.Height,Wave.MinimumSize.Height);
        if(area.Width<leftMin+midMin+rightMin || area.Height<upperMin+lowerMin){
            // Na wąskim pulpicie zachowaj układ kolumnowy z przewidzianymi miejscami na panele.
            Arrange(area,dpi,false);
            return;
        }
        // Wzór 1723 × 1020 przy 125% DPI. Wszystkie okna korzystają z tych samych linii podziału.
        double scale=Math.Max(1,dpi/1.25);
        int width=Math.Min(area.Width,(int)Math.Round(1723*scale));
        int height=Math.Min(area.Height,(int)Math.Round(1020*scale));
        int x=area.Left+(area.Width-width)/2,y=area.Top+(area.Height-height)/2;
        int middle=Math.Clamp((int)Math.Round(width*464d/1723),midMin,width-leftMin-rightMin);
        int left=Math.Clamp((int)Math.Round(width*608d/1723),leftMin,width-middle-rightMin);
        int right=width-left-middle;
        int top=Math.Clamp((int)Math.Round(height*742d/1020),upperMin,height-lowerMin);
        int player=Math.Min(Main.DisplayLimit(middle),top-Samples.MinimumSize.Height);
        Main.Bounds=new(x+left,y,middle,player);
        Samples.Bounds=new(Main.Left,Main.Bottom,middle,y+top-Main.Bottom);
        Explorer.Bounds=new(x,y,left,top);
        Patterns.Bounds=new(Main.Right,y,right,top);
        Wave.Bounds=new(x,y+top,left+middle,height-top);
        Editor.Bounds=new(Patterns.Left,Patterns.Bottom,right,height-top);
        int logHeight=Math.Min(Log.SizeAt(dpi).Height,top-Patterns.MinimumSize.Height);
        Log.Bounds=new(Patterns.Left,Patterns.Bottom-logHeight,right,logHeight);
        placeWave=placeEditor=true;
        Patterns.Show();Samples.Show();Explorer.Show();
        Main.Activate();RaiseGroup(Main);
    }

    internal void BeforeReveal(DeckWindow panel){
        // Użytkownik mógł przesunąć zestaw przed pierwszym wyborem pliku lub patternu.
        if(panel==Wave && placeWave){
            placeWave=false;
            if(Explorer.Floating && Samples.Floating && Explorer.Right==Samples.Left && Explorer.Bottom==Samples.Bottom)
                Wave.Bounds=new(Explorer.Left,Samples.Bottom,Samples.Right-Explorer.Left,Wave.Height);
        }
        if(panel==Editor && placeEditor){
            placeEditor=false;
            if(Patterns.Floating){
                int y=consoleInserted && Log.Floating?Log.Bottom:Patterns.Bottom;
                Editor.Bounds=new(Patterns.Left,y,Patterns.Width,Editor.Height);
            }
        }
        // W układzie początkowym F5 wydziela konsoli miejsce z wysokiej listy patternów.
        if(panel==Log && Patterns.Floating && !Patterns.RolledUp && !Log.RolledUp &&
            Log.Left==Patterns.Left && Log.Width==Patterns.Width && Log.Bottom==Patterns.Bottom &&
            Log.Top-Patterns.Top>=Patterns.MinimumSize.Height){
            Patterns.Height=Log.Top-Patterns.Top;
            consoleInserted=true;
        }
    }
    internal void CloseConsole(){
        if(consoleInserted && Patterns.Floating && !Patterns.RolledUp && !Log.RolledUp &&
            Patterns.Bottom==Log.Top && Patterns.Left==Log.Left && Patterns.Width==Log.Width)
            Patterns.Height+=Log.Height;
        consoleInserted=false;
    }
}
