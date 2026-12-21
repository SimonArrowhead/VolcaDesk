using Edge=VolcaDesk.DeckWindow.Edge;
namespace VolcaDesk;

sealed partial class ExplorerWindow {
    internal void CheckDivider(){
        // Measure resizing on one monitor, independently of the cursor and
        // the display Windows chose when the tool window was first shown.
        var area=Screen.PrimaryScreen!.WorkingArea;
        Bounds=new(area.Left+32,area.Top+32,480,500);
        Application.DoEvents();
        var scale=ScaleUI;
        int rows=Rows,files=W-RightPane;
        Size+=new Size(140,126);
        Library.Check(ScaleUI==scale && Rows>=rows+4 && W-RightPane>files+90,
            $"Więcej plików bez skalowania tekstu. Skala {scale} -> {ScaleUI}, wiersze {rows} -> {Rows}, szerokość {files} -> {W-RightPane}, {Bounds}");
        int x=Split;
        Mouse(x+8,160,50);
        Library.Check(!TreeHidden && Split==x+(int)Math.Round(50/scale),"Przeciągnięcie rozdzielacza");
        int expanded=Split;
        Mouse(Split+8,160,-1400);
        Library.Check(!TreeHidden && Split>=100 && Split<x,"Minimalna szerokość drzewa");
        Mouse(Split+8,160,1400);
        Library.Check(!TreeHidden && W-RightPane>=135,"Minimalna szerokość listy");
        Mouse(Split+8,160,(int)Math.Round((expanded-Split)*scale));
        int preferred=Split;
        Size=MinimumSize;
        Library.Check(Split<preferred && W-RightPane>=135 && ScaleUI==scale,"Wąski Eksplorator");
        Size=new(604,746);
        Library.Check(Split==preferred,"Powrót do ustawionej szerokości");
        Mouse(Split+8,160);
        Library.Check(TreeHidden,"Kliknięcie po przeciągnięciu drzewa");
        Mouse(21,160);
        Library.Check(!TreeHidden && Split==preferred,"Przywrócenie podziału");
    }
}

static partial class Tests {
    static void WideWaveLayout(Workspace ws){
        var main=ws.Main;var bank=ws.Samples;var files=ws.Explorer;
        var patterns=ws.Patterns;var wave=ws.Wave;var log=ws.Log;
        log.Hide();wave.Show();
        // Długi Waveform pod trzema kolumnami. Środkowa ma własny podział.
        files.Bounds=new(60,0,539,724);
        main.Bounds=new(files.Right,0,533,217);
        bank.Bounds=new(main.Left,main.Bottom,533,507);
        patterns.Bounds=new(main.Right,0,652,724);
        wave.Bounds=new(files.Left,724,patterns.Right-files.Left,296);
    }
    static void SharedHeightTests(Workspace ws){
        var main=ws.Main;var bank=ws.Samples;var files=ws.Explorer;
        var patterns=ws.Patterns;var wave=ws.Wave;var log=ws.Log;
        WideWaveLayout(ws);
        void Check(int split,int lower){
            Library.Check(main.Top==0 && main.Bottom==split && bank.Top==split && bank.Bottom==lower &&
                files.Bottom==lower && patterns.Bottom==lower && wave.Top==lower && wave.Bottom==1020,
                $"Poziome granice {split} i {lower}. {main.Bounds} {bank.Bounds} {files.Bounds} {patterns.Bounds} {wave.Bounds}");
        }
        main.Mouse(180,-2,0,-4);Check(213,724);
        bank.Mouse(170,2,0,-42);Check(171,724);
        main.Mouse(180,-2,0,-500);Check(main.MinimumSize.Height,724);
        bank.Mouse(170,2,0,500);Check(217,724);
        wave.Mouse(150,2,0,-64);Check(217,660);
        files.Mouse(110,-2,0,54);Check(217,714);
        bank.Mouse(150,-2,0,1200);Check(217,1020-wave.MinimumSize.Height);
        patterns.Mouse(130,-2,0,-1200);Check(217,217+bank.MinimumSize.Height);
        wave.Mouse(190,2,0,724-wave.Top);Check(217,724);

        var shared=ws.BeginResize(bank,Edge.Top)!;
        var original=bank.Bounds;
        var cut=Rectangle.FromLTRB(bank.Left,bank.Top-30,bank.Right,bank.Bottom);
        shared.Resize(cut,false);Check(187,724);
        shared.Resize(cut,true);
        Library.Check(main.Bottom==217 && bank.Top==187,"Shift przy zmianie wysokości");
        shared.Resize(original,false);Check(217,724);
        main.Mouse(-8,-8,40,-30);Check(187,724);
        Library.Check(main.Width==573 && bank.Right==patterns.Left && patterns.Width==612,"Dwie osie narożnika");
        bank.Mouse(2,2,60,120);Check(main.DisplayLimit(513),724);
        Library.Check(main.Width==513 && bank.Left==files.Right && main.Left==bank.Left,"Proporcje ekranika po zwężeniu rogiem");

        // Wspólna pozioma krawędź pod dwoma oknami o różnych wysokościach.
        files.Hide();patterns.Hide();wave.Hide();
        main.Bounds=new(100,50,556,226);
        log.Bounds=new(main.Right,main.Bottom-log.MinimumSize.Height,500,log.MinimumSize.Height);
        log.Show();
        bank.Bounds=new(main.Left,main.Bottom,main.Width+log.Width,340);
        main.Mouse(-8,-8,-120,-50);
        Library.Check(main.Right==log.Left && main.Bottom==276 && log.Bottom==276 && bank.Top==276 && bank.Bottom==616,
            "Panel na minimum musi zatrzymać zwężanie ekranika za róg");
        log.Hide();files.Show();
        // Ekranik może być też dolnym oknem, a styk obejmować tylko część szerokości.
        bank.Hide();patterns.Hide();wave.Hide();
        files.Bounds=new(100,80,480,425);
        main.Bounds=new(200,files.Bottom,556,190);
        main.Mouse(145,2,0,-160);
        Library.Check(main.Height==226 && main.Bottom==695 && files.Bottom==main.Top && files.Top==80,"Ekranik pod Eksploratorem");
        files.Mouse(180,-2,0,180);
        Library.Check(main.Height==main.MinimumSize.Height && main.Bottom==695 && files.Bottom==main.Top,"Dolny panel na minimum");
        main.Top+=25;
        Library.Check(ws.BeginResize(files,Edge.Bottom)==null,"Odstęp między panelami");

        patterns.Bounds=new(890,40,630,360);
        log.Bounds=new(patterns.Left,patterns.Bottom,630,180);
        wave.Bounds=new(patterns.Left,log.Bottom,630,255);
        patterns.Show();log.Show();wave.Show();
        log.Mouse(190,2,0,-26);
        Library.Check(patterns.Height==334 && patterns.Bottom==log.Top && log.Height==206 && log.Bottom==wave.Top,"Zmiana wysokości Konsoli");
        log.Mouse(-42,16);
        int height=log.Height,bottom=wave.Bottom;
        patterns.Mouse(180,-2,0,30);
        Library.Check(patterns.Height==364 && log.Height==height && log.Top==patterns.Bottom && log.Bottom==wave.Top &&
            wave.Bottom==bottom && wave.Height==225,"Przekazanie ruchu przez zwiniętą Konsolę");
        wave.Mouse(180,2,0,-30);
        Library.Check(patterns.Height==334 && log.Top==patterns.Bottom && log.Bottom==wave.Top && wave.Bottom==bottom,"Powrót przez pasek");
        log.Expand();log.Hide();bank.Show();
        Console.WriteLine("OK horizontal seams, stacked panels, full-width waveform, screen above and below, corner, rolled console, Shift");
    }
    static void SharedResizeTests(){
        using var main=new Desk{ProbeUsb=(_,_)=>null};
        main.Show();Application.DoEvents();
        var ws=main.Workspace;
        var files=ws.Explorer;var bank=ws.Samples;var patterns=ws.Patterns;var wave=ws.Wave;
        files.CheckDivider();
        SharedHeightTests(ws);
        OuterBorderTests(ws);
        ws.Log.Hide();wave.Show();
        void Arrange(){
            files.Bounds=new(100,120,464,724);
            main.Bounds=new(files.Right,files.Top,529,215);
            bank.Bounds=new(main.Left,main.Bottom,main.Width,509);
            patterns.Bounds=new(main.Right,main.Top,731,460);
            wave.Bounds=new(patterns.Left,patterns.Bottom,patterns.Width,264);
        }
        void Check(int left,int right,int outer=1824){
            Library.Check(files.Left==100 && files.Right==left && main.Left==left && bank.Left==left &&
                main.Right==right && bank.Right==right && main.Bottom==bank.Top && bank.Bottom==files.Bottom &&
                patterns.Left==right && wave.Left==right && patterns.Right==outer && wave.Right==outer &&
                patterns.Bottom==wave.Top && wave.Bottom==bank.Bottom,
                $"Styk kolumn {left}, {right}, {outer}. {files.Bounds} {main.Bounds} {bank.Bounds} {patterns.Bounds} {wave.Bounds}");
        }
        Arrange();
        files.Mouse(-2,140,4);Check(568,1093);
        main.Mouse(2,70,42);Check(610,1093);
        bank.Mouse(2,90,-46);Check(564,1093);
        patterns.Mouse(2,90,-54);Check(564,1039);
        bank.Mouse(-2,90,54);Check(564,1093);
        wave.Mouse(-2,90,37);Check(564,1093,1861);
        wave.Mouse(2,90,-2000);Check(564,564+main.MinimumSize.Width,1861);
        main.Mouse(-2,70,2000);Check(564,1861-patterns.MinimumSize.Width,1861);
        bank.Mouse(2,90,-1800);Check(100+files.MinimumSize.Width,1861-patterns.MinimumSize.Width,1861);

        Arrange();
        var shared=ws.BeginResize(main,Edge.Left)!;
        var old=main.Bounds;
        var narrow=Rectangle.FromLTRB(old.Left+52,old.Top,old.Right,old.Bottom);
        shared.Resize(narrow,false);Check(616,1093);
        shared.Resize(narrow,true);
        Library.Check(files.Right==564 && bank.Left==564 && main.Left==616,"Shift podczas gestu");
        shared.Resize(old,false);Check(564,1093);
        Library.Check(main.Bounds==old,"Powrót do początku gestu bez zmiany wysokości");
        ws.Log.Bounds=new(patterns.Left,patterns.Bottom,patterns.Width,250);
        ws.Log.Show();ws.Log.Mouse(-42,16);
        wave.Bounds=new(patterns.Left,ws.Log.Bottom,patterns.Width,240);
        patterns.Mouse(2,90,75);
        Library.Check(ws.Log.RolledUp && ws.Log.Left==patterns.Left && ws.Log.Right==patterns.Right &&
            main.Right==1168 && bank.Right==1168 && patterns.Left==1168 && patterns.Bottom==ws.Log.Top &&
            wave.Left==1168 && ws.Log.Bottom==wave.Top && ws.Log.Height==ws.Log.RolledHeight(ws.Log.Width),
            "Zwinięta konsola między Patternami i Waveform");
        ws.Log.Hide();wave.Hide();patterns.Hide();Arrange();
        bank.Mouse(-2,90,35);
        Library.Check(main.Right==1128 && bank.Right==1128 && patterns.Left==1093,"Wspólny zewnętrzny bok bez ukrytych paneli");
        bank.Top+=30;
        main.Mouse(-2,70,33);
        Library.Check(main.Right==1161 && bank.Right==1128,"Nie zmieniaj oderwanych okien");
        Arrange();files.Hide();bank.Width+=45;
        var bankRight=bank.Right;
        main.Mouse(2,70,44);
        Library.Check(main.Left==bank.Left && main.Left==608 && main.Right==1093 && bank.Right==bankRight &&
            main.Bottom==bank.Top,"Wyrównanie lewego brzegu okien o różnych szerokościach");
        bank.Left=main.Right;
        Library.Check(ws.BeginResize(main,Edge.Right)==null,"Sam narożnik nie tworzy granicy");
        main.Close();Until(()=>main.IsDisposed);
        Console.WriteLine("OK shared borders, two stacks, both sides, minimums, rolled and detached panels, Shift, stable explorer font and divider");
    }
}
