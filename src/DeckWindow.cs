namespace VolcaDesk;

// Wspólna ramka niezależnych okien. Współrzędne skórki są logiczne.
abstract partial class DeckWindow:Form {
    static readonly Icon? Logo=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    internal static readonly Rectangle MenuButton=new(9,7,20,18);
    internal static readonly Rectangle GuideButton=new(32,7,20,18);
    protected const int ScrollId=-1;
    const int TitleId=-2,RollId=-3,MinimizeId=-4,CloseId=-5,MenuId=-6,ResizeId=-7;
    protected const int ReceiveId=-8;
    const int CancelId=-9,GuideId=-10;
    bool EmptyPanel=>this is SampleWindow {Bank:null} or PatternWindow {Bank:null} ||
        this is PatternEditor && Workspace.Patterns.Bank==null ||
        this is WaveWindow && Workspace.Samples.Bank==null && Workspace.Main.Disk==null;
    Rectangle ReceiveButton=>new(W/2-106,H/2-2,212,36);
    int ReceiveAction=>Workspace.Main.InProgress?CancelId:ReceiveId;
    const int BarHeight=32;
    readonly string Title;
    readonly int TitleWidth;
    internal Size Design {get;}
    internal Workspace Workspace=null!;
    protected int down,hover;
    protected string T(string key)=>Workspace.T(key);
    protected string SampleCaption(Slot slot)=>slot.Pcm.Length==0 || string.IsNullOrWhiteSpace(slot.Name)?T(slot.Caption):slot.Name;
    internal void UpdateCaption(){
        if(!IsMain)Text=T(Title)+"  •  VolcaDesk";
    }
    bool IsMain=>this is Desk;
    protected virtual bool HasMenu=>IsMain || this is PatternEditor;
    protected Point MenuAnchor=>new((int)(MenuButton.Left*ScaleUI),(int)(MenuButton.Bottom*ScaleUI));
    protected virtual void ShowPanelMenu()=>Workspace.ShowMenu();
    internal bool Floating=>Visible && WindowState==FormWindowState.Normal;
    int savedHeight;
    internal bool RolledUp=>savedHeight>0;
    // Po zwinięciu zachowujemy skalę paska i liczbę wierszy niewidocznej listy.
    int LayoutHeight=>RolledUp?savedHeight:ClientSize.Height;
    protected virtual float ScaleFor(int width,int height)=>Math.Max(0.1f,Math.Min(width/(float)Design.Width,height/(float)Design.Height));
    internal float ScaleUI=>ScaleFor(ClientSize.Width,LayoutHeight);
    internal int RolledHeight(int width)=>(int)Math.Round(BarHeight*ScaleFor(width,savedHeight));
    protected int W=>(int)Math.Round(ClientSize.Width/ScaleUI);
    protected int H=>(int)Math.Round(LayoutHeight/ScaleUI);
    Point grab;
    Rectangle start;
    // Sumuj tylko nowy odcinek ruchu. Zmiana Shift w trakcie gestu nie przelicza całej drogi.
    protected Func<bool> FineAdjustment=()=>ModifierKeys.HasFlag(Keys.Shift);
    double lastPointer,adjustment;
    protected double BeginAdjustment(double pointer,double value){
        lastPointer=pointer;
        return adjustment=value;
    }
    protected double AdjustTo(double pointer)=>AdjustTo(pointer,FineAdjustment()?0.1:1);
    protected double AdjustTo(double pointer,double rate){
        adjustment+=(pointer-lastPointer)*rate;
        lastPointer=pointer;
        return adjustment;
    }
    [Flags] internal enum Edge{Left=1,Top=2,Right=4,Bottom=8}
    Edge sizing;
    Workspace.SharedBorder? shared;

    protected DeckWindow(string title,int titleWidth,int width,int height){
        Title=title;TitleWidth=titleWidth;
        ShowInTaskbar=ShowIcon=MinimizeBox=IsMain;
        MaximizeBox=false;
        if(IsMain)Icon=Logo;
        Text=IsMain?$"VolcaDesk {title}  •  volca sample 2":title+"  •  VolcaDesk";
        FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
        Design=new(width,height);
        StartPosition=FormStartPosition.Manual;
        MinimumSize=SizeAt(.7f);
        ClientSize=SizeAt(DeviceDpi/96f);
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(224,224,222);
    }
    // Reveal aktywuje wybrany panel jawnie. Powrót całej grupy nie powinien oddawać mu fokusu.
    protected override bool ShowWithoutActivation=>!IsMain;
    protected override CreateParams CreateParams {
        get{
            const int WS_EX_TOOLWINDOW=0x80,WS_EX_APPWINDOW=0x40000;
            var style=base.CreateParams;
            // Tylko ekranik reprezentuje aplikację w Alt+Tab. Panele nadal przyjmują fokus.
            if(!IsMain)style.ExStyle=(style.ExStyle & ~WS_EX_APPWINDOW) | WS_EX_TOOLWINDOW;
            return style;
        }
    }
    internal Size SizeAt(float scale)=>new((int)Math.Round(Design.Width*scale),(int)Math.Round(Design.Height*scale));
    protected override void OnDpiChanged(DpiChangedEventArgs e){
        // The skin scales to the physical client rectangle. WinForms scaling
        // individual panels again would break seams when crossing monitors.
        e.Cancel=true;
        base.OnDpiChanged(e);
    }
    internal int DisplayLimit(int width)=>(int)Math.Round(Math.Max(width,MinimumSize.Width)*(double)Design.Height/Design.Width);
    protected override void SetBoundsCore(int x,int y,int width,int height,BoundsSpecified specified){
        // Po przyciągnięciu krawędzi znamy ostateczną szerokość ekranika.
        if(IsMain && Design.Width>0 && WindowState==FormWindowState.Normal && !RolledUp){
            int limit=DisplayLimit(width);
            if(height>limit){
                if(down==ResizeId && sizing.HasFlag(Edge.Top))y+=height-limit;
                height=limit;
                specified|=BoundsSpecified.Height;
            }
        }
        base.SetBoundsCore(x,y,width,height,specified);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!IsMain && e.CloseReason==CloseReason.UserClosing){
            if(this is LogWindow)Workspace.CloseConsole();
            e.Cancel=true;Hide();
        }
        base.OnFormClosing(e);
    }
    internal void Reveal(bool activate=true){
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        // Pokaż pasek przed rozwinięciem, aby przesunąć przypięte pod nim okna.
        if(!Visible){Workspace.BeforeReveal(this);Show();}
        Expand();
        if(Floating && !Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(new Rectangle(Left,Top,Width,24))))
            Location=Screen.FromControl(Workspace.Main).WorkingArea.Location;
        if(activate)Activate();
    }
    void ToggleRoll(){
        if(RolledUp){Expand();return;}
        var before=Bounds;
        savedHeight=Height;
        MinimumSize=new(MinimumSize.Width,1);
        Height=(int)Math.Round(BarHeight*ScaleUI);
        Workspace.FollowBottom(this,before);
    }
    internal void Expand(){
        if(!RolledUp)return;
        var before=Bounds;
        Height=savedHeight;
        savedHeight=0;
        MinimumSize=SizeAt(.7f);
        Workspace.FollowBottom(this,before);
        Invalidate();
    }
    void Zoom(float factor,bool free){
        Expand();
        var area=Screen.FromControl(this).WorkingArea;
        // Zachowaj też proporcje Biblioteki wyrównanej do szerokości odtwarzacza.
        var basis=Size;
        float limit=Math.Min(area.Width/(float)basis.Width,area.Height/(float)basis.Height);
        float scale=Math.Min(factor,limit);
        var size=new Size(Math.Max(MinimumSize.Width,(int)Math.Round(basis.Width*scale)),
                          Math.Max(MinimumSize.Height,(int)Math.Round(basis.Height*scale)));
        var origin=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-size.Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-size.Height)));
        Bounds=Workspace.SnapResize(this,new Rectangle(origin,size),Edge.Right|Edge.Bottom,free);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        switch(key & ~Keys.Shift){
            case Keys.Control|Keys.Add:case Keys.Control|Keys.Oemplus:Zoom(1.15f,key.HasFlag(Keys.Shift));return true;
            case Keys.Control|Keys.Subtract:case Keys.Control|Keys.OemMinus:Zoom(1/1.15f,key.HasFlag(Keys.Shift));return true;
        }
        switch(key){
            case Keys.Enter when EmptyPanel && !RolledUp:
                _=Workspace.Main.Transfer(true);
                return true;
            case Keys.Control|Keys.D0:Workspace.Arrange();return true;
            case Keys.F1:Workspace.OpenGuide(this);return true;
            case Keys.F2:Workspace.Samples.Reveal();return true;
            case Keys.F4:Workspace.Patterns.Reveal();return true;
            case Keys.F5:Workspace.Log.Reveal();return true;
            case Keys.F6:Workspace.Wave.Reveal();return true;
            case Keys.F7:Workspace.Explorer.Reveal();return true;
            case Keys.F8:Workspace.Editor.Reveal();return true;
            case Keys.Control|Keys.S when this is SampleWindow or PatternWindow or PatternEditor:Workspace.Main.SaveBank();return true;
            case Keys.Control|Keys.Shift|Keys.S when this is SampleWindow or PatternWindow or PatternEditor:Workspace.Main.SaveBank(true);return true;
            case Keys.Alt|Keys.W:Workspace.Main.Reveal();Workspace.ShowMenu(true);return true;
            case Keys.Alt|Keys.B:Workspace.Main.Reveal();Workspace.ShowMenu();return true;
        }
        return Workspace.Main.PlaybackKey(key) || base.ProcessCmdKey(ref msg,key);
    }
    protected virtual int HitBody(int x,int y)=>0;
    protected virtual void RunAction(int action){}
    protected virtual void StartScroll(int y){}
    protected virtual void DragScroll(int y){}
    Edge Borders(int x,int y){
        if(RolledUp)return 0;
        if(x>=W-18 && y>=H-18)return Edge.Right|Edge.Bottom;
        return (x<5?Edge.Left:x>=W-5?Edge.Right:0)|(y<5?Edge.Top:y>=H-5?Edge.Bottom:0);
    }
    int Hit(Point pt){
        if(!ClientRectangle.Contains(pt))return 0;
        int x=(int)(pt.X/ScaleUI),y=(int)(pt.Y/ScaleUI);
        if(Borders(x,y)!=0)return ResizeId;
        if(y<29 || RolledUp){
            if(y>=6 && y<26){
                if(HasMenu && MenuButton.Contains(x,y))return MenuId;
                if(IsMain && GuideButton.Contains(x,y))return GuideId;
                if(x>=W-29 && x<W-9)return CloseId;
                if(x>=W-52 && x<W-32)return IsMain?MinimizeId:RollId;
            }
            return TitleId;
        }
        if(EmptyPanel)return ReceiveButton.Contains(x,y)?ReceiveAction:0;
        return HitBody(x,y);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        down=hover=Hit(e.Location);
        // Drugie kliknięcie w przycisk nie może anulować właśnie rozpoczętego odbioru.
        if(e.Clicks==2 && down is ReceiveId or CancelId){down=0;return;}
        // Pierwsze puszczenie myszy już wybrało wiersz. Dwuklik nie uruchamia drugiego odsłuchu.
        if(e.Clicks==2 && down is >0 and <=200 && this is (SampleWindow or PatternWindow)){down=0;return;}
        grab=PointToScreen(e.Location);start=Bounds;
        if(down==TitleId)Workspace.BeginMove(this);
        if(down==ResizeId){
            sizing=Borders((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI));
            shared=Workspace.BeginResize(this,sizing);
        }
        if(down==ScrollId)StartScroll((int)(e.Y/ScaleUI));
        Capture=true;Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(down==TitleId || down==ResizeId){
            var point=PointToScreen(e.Location);
            int dx=point.X-grab.X,dy=point.Y-grab.Y;
            if(down==TitleId)Workspace.MoveGroup(dx,dy,ModifierKeys.HasFlag(Keys.Shift));
            else{
                bool free=ModifierKeys.HasFlag(Keys.Shift);
                var basis=free || shared==null?start:shared.DragStart;
                var target=Rectangle.FromLTRB(
                    sizing.HasFlag(Edge.Left)?Math.Min(basis.Left+dx,basis.Right-MinimumSize.Width):basis.Left,
                    sizing.HasFlag(Edge.Top)?Math.Min(basis.Top+dy,basis.Bottom-MinimumSize.Height):basis.Top,
                    sizing.HasFlag(Edge.Right)?Math.Max(basis.Right+dx,basis.Left+MinimumSize.Width):basis.Right,
                    sizing.HasFlag(Edge.Bottom)?Math.Max(basis.Bottom+dy,basis.Top+MinimumSize.Height):basis.Bottom);
                target=Workspace.SnapResize(this,target,sizing,free,shared);
                if(shared==null)Bounds=target;
                else shared.Resize(target,free);
            }
            return;
        }
        if(down==ScrollId)DragScroll((int)(e.Y/ScaleUI));
        int over=Hit(e.Location);
        Cursor=Borders((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI)) switch {
            Edge.Left or Edge.Right=>Cursors.SizeWE,
            Edge.Top or Edge.Bottom=>Cursors.SizeNS,
            Edge.Left|Edge.Top or Edge.Right|Edge.Bottom=>Cursors.SizeNWSE,
            Edge.Left|Edge.Bottom or Edge.Right|Edge.Top=>Cursors.SizeNESW,
            _=>over is 0 or TitleId?Cursors.Default:Cursors.Hand
        };
        if(hover!=over){hover=over;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){hover=0;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){down=0;shared=null;Invalidate();}
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        int action=down;down=0;Capture=false;Invalidate();
        if(action==Hit(e.Location)){
            switch(action){
                case CloseId:Close();return;
                case RollId:ToggleRoll();break;
                case MinimizeId:WindowState=FormWindowState.Minimized;break;
                case MenuId:ShowPanelMenu();break;
                case GuideId:Workspace.OpenGuide(this);break;
                case ReceiveId:case CancelId:_=Workspace.Main.Transfer(true);break;
                case >0:RunAction(action);break;
            }
        }
        // Po zwinięciu lub przeciągnięciu paska Alt+Tab ma wychodzić z VolcaDesk.
        if(!IsMain && RolledUp && ContainsFocus)Workspace.Main.Focus();
    }
}
