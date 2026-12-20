using System.Drawing.Drawing2D;

namespace VolcaDesk;

static class Wordmark {
    // Napis VDESK na pasku głównego okna. Pole znaku 128 × 32.
    static readonly GraphicsPath letters=CreateLetters();
    static GraphicsPath CreateLetters(){
        var path=new GraphicsPath(FillMode.Alternate);
        void Shape(params Point[] points)=>path.AddPolygon(points);
        Shape(new(0,0),new(10,0),new(14,22),new(18,0),new(27,0),new(20,32),new(7,32));
        Shape(new(29,0),new(46,0),new(52,5),new(52,27),new(46,32),new(29,32));
        Shape(new(38,7),new(41,7),new(43,9),new(43,23),new(41,25),new(38,25));
        Shape(new(55,0),new(75,0),new(75,7),new(64,7),new(64,12),new(74,12),
            new(74,19),new(64,19),new(64,25),new(75,25),new(75,32),new(55,32));
        Shape(new(83,0),new(96,0),new(101,5),new(101,10),new(92,10),new(92,7),new(87,7),
            new(87,12),new(96,12),new(101,17),new(101,27),new(96,32),new(83,32),new(78,27),
            new(78,22),new(87,22),new(87,25),new(92,25),new(92,20),new(83,20),new(78,15),new(78,5));
        Shape(new(104,0),new(113,0),new(113,13),new(119,0),new(128,0),new(121,15),
            new(128,32),new(118,32),new(113,19),new(113,32),new(104,32));
        return path;
    }
    public static void Draw(Graphics g,RectangleF bounds){
        var state=g.Save();
        g.TranslateTransform(bounds.X,bounds.Y);
        g.ScaleTransform(bounds.Width/128,bounds.Height/32);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var fill=new SolidBrush(Color.FromArgb(0x97,0x95,0x95));
        g.FillPath(fill,letters);
        g.Restore(state);
    }
}
