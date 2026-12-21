using System.Drawing.Drawing2D;
namespace VolcaDesk;

sealed class DialogSkin(Appearance theme){
    static Color C(int rgb)=>Color.FromArgb(255,Color.FromArgb(rgb));
    readonly DeckWindow.TableColors list=DeckWindow.ListPalette(theme);
    readonly (int Top,int Bottom,int Title) frame=DeckWindow.FramePalette(theme);
    internal bool Winamp=>theme==Appearance.Winamp;
    internal bool Dark=>theme is Appearance.Classic or Appearance.Winamp;
    internal Color Top=>C(frame.Top);
    internal Color Bottom=>C(frame.Bottom);
    internal Color Title=>C(frame.Title);
    internal Color FrameText=>C(Winamp?0xf0f0f7:0x292a2b);
    internal Color Edge=>C(Winamp?0x0b0b16:0x535456);
    internal Color Light=>C(Winamp?0x9294b4:0xffffff);
    internal Color Body=>C(list.Background);
    internal Color Stripe=>C(list.Stripe);
    internal Color Text=>C(list.Text);
    internal Color Muted=>C(list.Muted);
    internal Color Highlight=>C(list.Highlight);
    internal Color Selection=>C(list.Selection);
    internal Color Line=>C(theme switch{Appearance.Winamp=>0x294334,Appearance.Classic=>0x414144,Appearance.Studio=>0xc4cbd0,_=>0xcac6c3});
    internal Color Accent=>C(theme switch{Appearance.Winamp=>0xffce68,Appearance.Classic=>0xff5953,Appearance.Studio=>0x304f68,_=>0xad2028});
    internal Color Alert=>C(Winamp?0xffce68:Dark?0xffaa78:0x9e2521);
    internal Color Action=>C(theme switch{Appearance.Winamp=>0x303774,Appearance.Studio=>0x374957,_=>0xa51f28});
    internal Color ActiveText=>C(Winamp?0xffdf8a:0xffffff);
}

sealed class DeckList:ComboBox {
    readonly DialogSkin skin;
    internal DeckList(DialogSkin skin){
        this.skin=skin;
        DropDownStyle=ComboBoxStyle.DropDownList;
        FlatStyle=FlatStyle.Flat;
        BackColor=skin.Stripe;
        ForeColor=skin.Text;
        DrawMode=DrawMode.OwnerDrawFixed;
    }
    protected override void OnDrawItem(DrawItemEventArgs e){
        bool selected=e.State.HasFlag(DrawItemState.Selected);
        using var brush=new SolidBrush(selected?skin.Selection:skin.Stripe);
        e.Graphics.FillRectangle(brush,e.Bounds);
        if(e.Index<0 || e.Index>=Items.Count)return;
        TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,e.Bounds,
            selected?skin.Highlight:skin.Text,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
        e.DrawFocusRectangle();
    }
    // Zachowaj systemową listę i obsługę klawiatury, dopasuj ramkę i strzałkę.
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        const int Paint=0xF,Print=0x317,PrintClient=0x318;
        if(m.Msg is not (Paint or Print or PrintClient) || !IsHandleCreated || Width<30 || Height<8)return;
        using var g=m.Msg!=Paint && m.WParam!=0?Graphics.FromHdc(m.WParam):CreateGraphics();
        int w=SystemInformation.VerticalScrollBarWidth+2;
        var face=new Rectangle(Width-w,0,w,Height);
        using var fill=new SolidBrush(Enabled?skin.Title:skin.Stripe);
        g.FillRectangle(fill,face);
        ControlPaint.DrawBorder(g,ClientRectangle,Focused?skin.Accent:skin.Line,ButtonBorderStyle.Solid);
        ControlPaint.DrawBorder(g,Rectangle.Inflate(ClientRectangle,-1,-1),Enabled?skin.Line:skin.Stripe,ButtonBorderStyle.Solid);
        int x=Width-w/2,y=Height/2-2;
        using var tip=new SolidBrush(Enabled?skin.FrameText:skin.Muted);
        g.FillPolygon(tip,new Point[]{new(x-5,y),new(x+5,y),new(x,y+5)});
    }
}

sealed class DeckCheck:CheckBox {
    readonly DialogSkin skin;
    internal DeckCheck(DialogSkin skin){
        this.skin=skin;FlatStyle=FlatStyle.Flat;DoubleBuffered=true;
    }
    protected override void OnPaint(PaintEventArgs e){
        int d=LogicalToDeviceUnits(14),y=(Height-d)/2;
        var g=e.Graphics;
        // ButtonBase może użyć bufora po innym polu. Zamaluj także obszar za tekstem.
        using(var surface=new SolidBrush(BackColor))g.FillRectangle(surface,ClientRectangle);
        using var bg=new SolidBrush(Checked?skin.Action:skin.Stripe);
        g.FillRectangle(bg,1,y,d,d);
        ControlPaint.DrawBorder(g,new Rectangle(1,y,d,d),Checked?skin.Accent:skin.Muted,ButtonBorderStyle.Solid);
        if(Checked){
            using var pen=new Pen(skin.ActiveText,Math.Max(2,d/8f));
            g.DrawLines(pen,new Point[]{new(1+d/5,y+d/2),new(1+2*d/5,y+3*d/4),new(1+4*d/5,y+d/4)});
        }
        var rect=new Rectangle(d+9,0,Width-d-9,Height);
        TextRenderer.DrawText(g,Text,Font,rect,Enabled?skin.Text:skin.Muted,
            TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
        if(Focused)ControlPaint.DrawFocusRectangle(g,rect,skin.Text,skin.Body);
    }
}

// Zachowaj obsługę klawiatury, automatyzacji i DialogResult zwykłego przycisku WinForms.
sealed class DeckKey:Button {
    readonly DialogSkin skin;
    readonly bool close;
    readonly bool primary;
    bool over,pressed;
    internal DeckKey(DialogSkin skin,bool primary=false,bool close=false){
        this.skin=skin;this.primary=primary;this.close=close;
        DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        UseMnemonic=false;UseVisualStyleBackColor=false;
    }
    protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
    protected override void OnMouseLeave(EventArgs e){over=false;base.OnMouseLeave(e);Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){pressed=e.Button==MouseButtons.Left;base.OnMouseDown(e);Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;base.OnMouseUp(e);Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)pressed=false;base.OnMouseCaptureChanged(e);Invalidate();}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space){pressed=true;Invalidate();}base.OnKeyDown(e);}
    protected override void OnKeyUp(KeyEventArgs e){pressed=false;base.OnKeyUp(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){pressed=false;base.OnLostFocus(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        if(Width<4 || Height<4)return;
        var g=e.Graphics;
        bool active=primary && Enabled,hover=over && Enabled;
        Color top=active?ControlPaint.Light(skin.Action,hover ? .36f : .17f):hover?Color.White:skin.Winamp?Color.FromArgb(224,231,242):Color.FromArgb(251,251,250);
        Color bottom=active?skin.Action:skin.Winamp?Color.FromArgb(151,161,178):Color.FromArgb(190,190,187);
        Color ink=!Enabled?Color.FromArgb(102,103,109):active?skin.ActiveText:close && hover?Color.Firebrick:Color.FromArgb(35,36,39);
        if(pressed)(top,bottom)=(bottom,top);
        if(!Enabled)top=Color.FromArgb(215,215,215);
        using var fill=new LinearGradientBrush(ClientRectangle,top,bottom,90f);
        g.FillRectangle(fill,ClientRectangle);
        ControlPaint.DrawBorder(g,ClientRectangle,skin.Edge,ButtonBorderStyle.Solid);
        using var light=new Pen(pressed?ControlPaint.Dark(bottom):ControlPaint.LightLight(top));
        using var shade=new Pen(pressed?ControlPaint.LightLight(top):ControlPaint.Dark(bottom));
        g.DrawLines(light,new Point[]{new(1,Height-2),new(1,1),new(Width-2,1)});
        g.DrawLines(shade,new Point[]{new(1,Height-2),new(Width-2,Height-2),new(Width-2,1)});
        var r=ClientRectangle;
        if(pressed)r.Offset(1,1);
        if(close){
            int x=r.X+Width/2,y=r.Y+Height/2,d=Height/5;
            using var pen=new Pen(ink,Math.Max(2,DeviceDpi/48f));
            g.DrawLine(pen,x-d,y-d,x+d,y+d);
            g.DrawLine(pen,x-d,y+d,x+d,y-d);
        }else{
            TextRenderer.DrawText(g,Text,Font,r,ink,TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
        }
        if(Focused && !close){
            using var pen=new Pen(ink){DashStyle=DashStyle.Dot};
            g.DrawRectangle(pen,4,4,Width-9,Height-9);
        }
    }
}

abstract class SkinnedDialog:Form {
    protected readonly DialogSkin Skin;
    protected readonly Font Strong;
    protected readonly Font HeadingFont;
    protected const int Bar=32;
    const int Border=10;
    readonly DeckKey close;
    string title="";
    bool resizable;
    protected int U(int n)=>LogicalToDeviceUnits(n);
    protected SkinnedDialog(Appearance theme,UiLanguage language){
        Skin=new(theme);
        string closeLabel=UiText.Translate(language,"Zamknij");
        AutoScaleMode=AutoScaleMode.Dpi;
        Font=SystemFonts.MessageBoxFont!;
        Strong=new(Font,FontStyle.Bold);
        HeadingFont=new(Font.FontFamily,12,FontStyle.Bold);
        FormBorderStyle=FormBorderStyle.None;
        ShowIcon=ShowInTaskbar=MaximizeBox=MinimizeBox=false;
        StartPosition=FormStartPosition.CenterParent;
        DoubleBuffered=ResizeRedraw=true;
        BackColor=Skin.Body;ForeColor=Skin.Text;
        close=new DeckKey(Skin,close:true){TabStop=false,AccessibleName=closeLabel};
        close.Click+=(_,_)=>Close();
    }
    protected void SetTitle(string caption){
        title=caption.ToUpperInvariant();
        Text=caption;
        close.Bounds=new(ClientSize.Width-31,7,21,19);
        Controls.Add(close);
        close.BringToFront();
    }
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        if(Controls.OfType<Panel>().Any(p=>p.Dock==DockStyle.Fill && p.AutoScroll)){
            var area=Screen.FromControl(Owner??this).WorkingArea;
            int height=Math.Min(Height,area.Height-U(18));
            int width=Math.Min(Width+(height<Height?SystemInformation.VerticalScrollBarWidth:0),area.Width-U(18));
            ClientSize=new(width,height);
        }
        close.Bounds=new(ClientSize.Width-U(31),U(7),U(21),U(19));
    }
    protected override void OnLayout(LayoutEventArgs e){
        base.OnLayout(e);
        if(close?.Parent==this)close.Bounds=new(ClientSize.Width-U(31),U(7),U(21),U(19));
    }
    // Proste formularze projektujemy względem wnętrza w jednostkach 96 DPI.
    protected void Frame(string caption,bool resize=false){
        resizable=resize;
        var size=ClientSize;
        ClientSize=new(size.Width+2*Border,size.Height+Bar+Border);
        Padding=new(Border,Bar,Border,Border);
        foreach(Control control in Controls){
            if(control.Dock==DockStyle.None)control.Location=new(control.Left+Border,control.Top+Bar);
            if(control is TextBox input){
                input.BorderStyle=BorderStyle.FixedSingle;
                input.BackColor=Skin.Stripe;input.ForeColor=Skin.Text;
            }
        }
        SetTitle(caption);
        AutoScaleDimensions=new(96,96);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        if(ClientSize.Width<4 || ClientSize.Height<4)return;
        var g=e.Graphics;
        int w=ClientSize.Width,h=ClientSize.Height;
        using var gradient=new LinearGradientBrush(ClientRectangle,Skin.Top,Skin.Bottom,90f);
        g.FillRectangle(gradient,ClientRectangle);
        void Rim(Rectangle r,Color first,Color second){
            ControlPaint.DrawBorder(g,r,first,1,ButtonBorderStyle.Solid,first,1,ButtonBorderStyle.Solid,
                second,1,ButtonBorderStyle.Solid,second,1,ButtonBorderStyle.Solid);
        }
        Rim(ClientRectangle,Skin.Light,Skin.Edge);
        Rim(Rectangle.Inflate(ClientRectangle,-2,-2),Skin.Top,Skin.Bottom);
        var body=DisplayBody;
        if(body.Width>0 && body.Height>0){
            using var bg=new SolidBrush(Skin.Body);
            g.FillRectangle(bg,body);
            Rim(Rectangle.Inflate(body,2,2),Skin.Edge,Skin.Light);
            Rim(Rectangle.Inflate(body,1,1),Skin.Line,Skin.Bottom);
        }
        var header=new Rectangle(U(5),U(5),w-U(10),U(23));
        using var bar=new SolidBrush(Skin.Title);
        g.FillRectangle(bar,header);
        int tw=Math.Min(w-U(94),TextRenderer.MeasureText(title,Strong).Width+U(14));
        var text=new Rectangle((w-tw)/2,header.Y,tw,header.Height);
        using var stripe=new Pen(Skin.Winamp?Skin.Accent:Color.FromArgb(161,162,162));
        using var shadow=new Pen(Skin.Winamp?Color.FromArgb(137,101,39):Color.White);
        for(int i=0;i<4;i++){
            int y=U(11+i*3);
            foreach(var (a,b) in new[]{(U(10),text.Left),(text.Right,w-U(38))}){
                if(b<=a)continue;
                g.DrawLine(stripe,a,y,b,y);g.DrawLine(shadow,a,y+1,b,y+1);
            }
        }
        TextRenderer.DrawText(g,title,Strong,text,Skin.FrameText,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        if(resizable)ControlPaint.DrawSizeGrip(g,Skin.Bottom,w-U(10),h-U(10),U(9),U(9));
    }
    protected virtual Rectangle DisplayBody=>new(U(Border),U(Bar),ClientSize.Width-U(2*Border),ClientSize.Height-U(Bar+Border));
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg!=0x84 || m.Result!=1)return; // WM_NCHITTEST
        var p=PointToClient(new Point(unchecked((int)m.LParam)));
        if(resizable){
            int dx=p.X<U(7)?-1:p.X>=Width-U(7)?1:0,dy=p.Y<U(7)?-1:p.Y>=Height-U(7)?1:0;
            if(dx!=0 || dy!=0){m.Result=dy<0?13+dx:dy>0?16+dx:dx<0?10:11;return;}
        }
        if(p.Y<U(Bar) && !close.Bounds.Contains(p))m.Result=2;
    }
    protected override void Dispose(bool disposing){
        if(disposing){Strong?.Dispose();HeadingFont?.Dispose();}
        base.Dispose(disposing);
    }
}
