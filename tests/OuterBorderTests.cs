using Edge=VolcaDesk.DeckWindow.Edge;
namespace VolcaDesk;

static partial class Tests {
    static void OuterBorderTests(Workspace ws){
        var main=ws.Main;var bank=ws.Samples;var files=ws.Explorer;
        var patterns=ws.Patterns;var wave=ws.Wave;var editor=ws.Editor;
        DeckWindow[] panels=[files,main,bank,patterns,wave,editor];
        foreach(var panel in panels){panel.Expand();panel.Show();}
        void Arrange(){
            files.Bounds=new(90,90,460,580);
            main.Bounds=new(files.Right,files.Top,530,215);
            bank.Bounds=new(main.Left,main.Bottom,main.Width,files.Bottom-main.Bottom);
            patterns.Bounds=new(main.Right,files.Top,650,files.Height);
            wave.Bounds=new(files.Left,files.Bottom,bank.Right-files.Left,260);
            editor.Bounds=new(patterns.Left,wave.Top,patterns.Width,wave.Height);
        }
        void Check(int left,int top,int right,int bottom){
            Library.Check(files.Left==left && wave.Left==left && files.Top==top && main.Top==top && patterns.Top==top &&
                patterns.Right==right && editor.Right==right && wave.Bottom==bottom && editor.Bottom==bottom &&
                files.Right==550 && main.Left==550 && bank.Left==550 && main.Right==1080 && bank.Right==1080 &&
                patterns.Left==1080 && editor.Left==1080 && wave.Right==1080 &&
                files.Bottom==670 && bank.Bottom==670 && patterns.Bottom==670 && wave.Top==670 && editor.Top==670 &&
                main.Bottom==bank.Top && main.Height<=main.DisplayLimit(main.Width) &&
                panels.All(p=>p.Height>=p.MinimumSize.Height && p.Width>=p.MinimumSize.Width),
                $"Obwód {left},{top},{right},{bottom}  "+string.Join(" ",panels.Select(w=>w.Bounds)));
        }
        Arrange();
        files.Mouse(110,2,0,-42);Check(90,48,1730,930);
        main.Mouse(185,2,0,90);Check(90,138,1730,930);
        Library.Check(main.Height==main.MinimumSize.Height,"Dalszy ruch po osiągnięciu minimum ekranika");
        patterns.Mouse(150,2,0,-48);Check(90,90,1730,930);
        wave.Mouse(2,64,-50);Check(40,90,1730,930);
        files.Mouse(2,110,50);Check(90,90,1730,930);
        editor.Mouse(-2,70,55);Check(90,90,1785,930);
        patterns.Mouse(-2,150,-55);Check(90,90,1730,930);
        wave.Mouse(180,-2,0,48);Check(90,90,1730,978);
        editor.Mouse(210,-2,0,-48);Check(90,90,1730,930);
        Arrange();
        files.Mouse(2,2,-32,-36);Check(58,54,1730,930);
        patterns.Mouse(-2,2,37,44);Check(58,98,1767,930);
        editor.Mouse(-8,-8,36,39);Check(58,98,1803,969);
        wave.Mouse(2,-2,38,19);Check(96,98,1803,988);
        wave.Mouse(130,-2,0,-300);Check(96,98,1803,670+editor.MinimumSize.Height);
        files.Mouse(2,95,900);Check(550-files.MinimumSize.Width,98,1803,670+editor.MinimumSize.Height);
        Arrange();
        var shared=ws.BeginResize(patterns,Edge.Top)!;
        var original=panels.Select(w=>w.Bounds).ToArray();
        var target=Rectangle.FromLTRB(patterns.Left,42,patterns.Right,patterns.Bottom);
        shared.Resize(target,false);Check(90,42,1730,930);
        shared.Resize(target,true);
        Library.Check(patterns.Bounds==target && panels.Where(p=>p!=patterns).All(p=>p.Bounds==original[Array.IndexOf(panels,p)]),
            "Shift w trakcie ruchu zewnętrznego brzegu");
        shared.Resize(original[3],false);Check(90,90,1730,930);
        Library.Check(panels.Select(w=>w.Bounds).SequenceEqual(original),"Powrót do początku gestu");
        wave.Top+=23;
        files.Mouse(2,86,-32);
        Library.Check(wave.Left==90 && files.Left==58,"Przerwa nie może przenosić ruchu boku");
        Arrange();
        main.Top=files.Bottom-main.Height;
        bank.Bounds=new(main.Left,files.Top,main.Width,main.Top-files.Top);
        wave.Hide();editor.Hide();
        main.Mouse(200,-2,0,63);
        Library.Check(main.Bottom==733 && files.Bottom==733 && patterns.Bottom==733 &&
            bank.Bottom==main.Top && bank.Top==90 && main.Height==215,"Ekranik na dole kolumny");
        Arrange();
        wave.Show();editor.Show();
        var area=Screen.FromControl(files).WorkingArea;
        files.Mouse(2,110,area.Left-files.Left+3);
        Library.Check(files.Left==area.Left && wave.Left==area.Left,"Przyciąganie wspólnego boku do ekranu");
        editor.Hide();
        Console.WriteLine("OK outer edges from both ends, four corners, mixed spans, aspect limits, Shift, detached panel and screen");
    }
}
