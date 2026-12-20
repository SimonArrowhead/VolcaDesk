using System.Drawing.Drawing2D;
namespace VolcaDesk;

sealed partial class Desk {
    const int PrevId=10,PlayId=11,PauseId=12,StopId=13,NextId=14;
    const int SampleId=15,PatternId=16,OrderId=17,VolumeId=18,TempoId=19,SeekId=20;
    int KeyWidth=>Math.Clamp((W-351)/5,41,60);
    int ModeLeft=>19+5*KeyWidth;
    const int ModeWidth=113;
    int VolumeLeft=>ModeLeft+ModeWidth+9;
    int VolumeWidth=>W-VolumeLeft-127;
    double VolumeAt(int x)=>(x/ScaleUI-VolumeLeft-4)*100/(VolumeWidth-9);
    double SeekAt(int x)=>Math.Clamp((x/ScaleUI-19)/(W-38),0,1);

    readonly System.Windows.Forms.Timer tempoPreview=new(){Interval=1500};
    bool ShowingTempo=>down==TempoId || tempoPreview.Enabled;
    void PreviewTempo(){
        tempoPreview.Stop();
        tempoPreview.Start();
        Invalidate();
    }

    void SetTempo(int bpm){
        Audio.Tempo=bpm;
        Workspace.Wave.Invalidate();
        Invalidate();
    }

    protected override int HitBody(int x,int y){
        if(x>=13 && x<W-13 && y>=136 && y<=156 && ShowingAudio)return SeekId;
        if(y<157 || y>=205)return 0;
        if(x>=W-120 && x<W-12)return TempoId;
        if(x>=VolumeLeft && x<VolumeLeft+VolumeWidth)return VolumeId;
        if(x>=ModeLeft && x<ModeLeft+ModeWidth){
            if(y>=181)return OrderId;
            return CanListen && pending!=null?(x<ModeLeft+ModeWidth/2?SampleId:PatternId):0;
        }
        if(x>=13 && x<13+5*KeyWidth && CanListen)return PrevId+(x-13)/KeyWidth;
        return 0;
    }
    protected override void RunAction(int action){
        switch(action){
            case PrevId:Navigate(-1);break;
            case PlayId:PlaySound();break;
            case PauseId:PauseSound();break;
            case StopId:StopAudio();break;
            case NextId:Navigate(1);break;
            case SampleId:
                int slot=Workspace.Samples.Selection;
                SelectSound(false,slot>=0?slot:pending!.Slots.FindIndex(s=>s.Pcm.Length!=0));break;
            case PatternId:SelectSound(true,Workspace.Patterns.Index);break;
            case OrderId:ShowModes();break;
        }
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        if(down==TempoId){
            if(e.Clicks==2)SetTempo(120);
            BeginAdjustment((e.X-e.Y)/ScaleUI,Audio.Tempo);
        }else if(down==SeekId){
            double pos=SeekAt(e.X);
            GrabSound(BeginAdjustment(pos,FineAdjustment()?Audio.Head.Position:pos));
        }else if(down==VolumeId){
            double pos=VolumeAt(e.X);
            BeginAdjustment(pos,FineAdjustment()?Audio.Volume:pos);
            Adjust(e);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        bool overTempo=hover==TempoId;
        base.OnMouseMove(e);
        if(!Capture && !overTempo && hover==TempoId)PreviewTempo();
        if(Capture)Adjust(e);
        bool show=!Capture && pending!=null && e.Y/ScaleUI is >=205 and <=221 &&
            e.X/ScaleUI>=W-247 && e.X/ScaleUI<W-22;
        if(show!=showSync){showSync=show;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){
        showSync=false;
        base.OnMouseLeave(e);
    }
    void Adjust(MouseEventArgs e){
        switch(down){
            case TempoId:
                SetTempo((int)Math.Round(AdjustTo((e.X-e.Y)/ScaleUI)));
                return;
            case VolumeId:Audio.Volume=(int)Math.Round(AdjustTo(VolumeAt(e.X)));break;
            case SeekId:DragSound(Math.Clamp(AdjustTo(SeekAt(e.X)),0,1));break;
            default:return;
        }
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(down==SeekId)DropSound();
        if(down==TempoId && e.Button==MouseButtons.Left)PreviewTempo();
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture && down==SeekId)DropSound();
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        int over=HitBody((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI));
        if(over==TempoId){
            SetTempo(Audio.Tempo+Math.Sign(e.Delta)*(FineAdjustment()?1:5));
            PreviewTempo();
            return;
        }
        else if(over==VolumeId)Audio.Volume+=Math.Sign(e.Delta)*(FineAdjustment()?1:3);
        else{base.OnMouseWheel(e);return;}
        Invalidate();
    }

    void Triangle(int x,int y,int width,int color){
        using var brush=new SolidBrush(C(color));
        Canvas.FillPolygon(brush,new Point[]{new(x,y-8),new(x+width,y),new(x,y+8)});
    }
    void TransportKey(int id,int y,Playhead h){
        int x=13+(id-PrevId)*KeyWidth;
        Button(id,x,y,KeyWidth,41);
        int d=down==id && hover==id?1:0,cx=x+KeyWidth/2+d,cy=y+20+d;
        bool active=(id==PlayId && h.State==Transport.Playing) || (id==PauseId && h.State==Transport.Paused);
        int color=!CanListen?0x85878a:IsWinamp?0x232b3b:0x303134;
        if(active)Box(x+6,y+34,KeyWidth-12,3,IsWinamp?0x137835:red);
        switch(id){
            case PrevId:Box(cx-9,cy-8,3,16,color);Triangle(cx+1,cy,-8,color);Triangle(cx+10,cy,-8,color);break;
            case PlayId:Triangle(cx-6,cy,14,color);break;
            case PauseId:Box(cx-6,cy-7,4,14,color);Box(cx+2,cy-7,4,14,color);break;
            case StopId:Box(cx-7,cy-7,14,14,color);break;
            case NextId:Triangle(cx-9,cy,8,color);Triangle(cx,cy,8,color);Box(cx+8,cy-8,3,16,color);break;
        }
    }
    void DrawPlayer(Playhead h){
        for(int id=PrevId;id<=NextId;id++)TransportKey(id,160,h);
        for(int i=0;i<2;i++){
            int x=ModeLeft+i*57;
            Button(SampleId+i,x,160,56,19);
            bool on=h.Pattern==(i==1);
            Box(x+6,167,5,5,on?(IsWinamp?0x008541:red):0x85878a);
            Label(i==0?"SMP":"PTN",x+12,159,40,19,12,ink,true,true,1);
        }
        Button(OrderId,ModeLeft,181,ModeWidth,20);
        string name=h.Pattern?(Audio.LoopPattern?"Pętla PTN":"Jeden PTN"):ModeName(Audio.Mode);
        Label(T(name),ModeLeft+1,180,ModeWidth-(h.Pattern?2:14),20,11,ink,true,false,1);
        if(!h.Pattern)for(int i=0;i<4;i++)Box(ModeLeft+ModeWidth-13+i,189+i,7-2*i,1,ink);
        int vx=VolumeLeft,vw=VolumeWidth;
        Label("VOL",vx,158,33,20,12,FrameText,true,true);
        Label(Audio.Volume+"%",vx+30,158,vw-30,20,12,FrameText,true,true,2);
        Panel(vx,182,vw,12,IsWinamp?0x0b1216:0x555658);
        int end=vx+4+(vw-9)*Audio.Volume/100;
        Box(vx+3,185,end-vx-3,6,IsWinamp?gold:IsVolca?red:0xe9e9e9);
        Button(VolumeId,end-4,179,10,18);
        Box(end,183,1,10,edge);
        Label("TEMPO",W-120,169,53,22,12,FrameText,true,true,1);
        DrawTempo(W-40,180,h.Pulse);
    }
    // Skala i wskaźnik obracają się względem środka przezroczystej gałki.
    void DrawTempo(int cx,int cy,bool pulse){
        var g=Canvas;var state=g.Save();
        g.TranslateTransform(cx,cy);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        void Disc(int r,int a,int b){
            using var brush=new LinearGradientBrush(new Rectangle(-r,-r,r*2,r*2),C(a),C(b),65f);
            g.FillEllipse(brush,-r,-r,r*2,r*2);
        }
        using(var tick=new Pen(C(FrameDetail),1.25f)){
            for(int i=0;i<15;i++){
                double angle=(-135+i*270/14d)*Math.PI/180;
                float x=(float)Math.Sin(angle),y=-(float)Math.Cos(angle);
                g.DrawLine(tick,22*x,22*y,25*x,25*y);
            }
        }
        Disc(21,0x64636a,0xfefefe);
        Disc(20,0x19191c,0x59575c);
        Disc(18,IsWinamp?0xa9b8cb:0xfdfdfc,IsWinamp?0x313947:0x898789);
        Disc(16,IsWinamp?0x252a3a:0x727274,IsWinamp?0x636b78:0xece9e8);
        using(var glass=new GraphicsPath()){
            glass.AddEllipse(-15,-15,30,30);
            using var glow=new PathGradientBrush(glass){
                CenterColor=C(pulse?0xffefe3:IsWinamp?0x5b657a:0xf2eeea),
                SurroundColors=[C(pulse?0xf52219:IsWinamp?0x2b3146:0xa8a3a4)]
            };
            g.FillPath(glow,glass);
        }
        Disc(7,pulse?0xff7060:0xa64741,pulse?0xed130e:0x6a201e);
        Disc(4,pulse?0xfff9cd:0xbd5548,pulse?0xff4d24:0x923023);
        using(var arc=new Pen(Color.FromArgb(180,255,255,255),1.6f))g.DrawArc(arc,-14,-14,28,28,195,102);
        g.RotateTransform(-135+(Audio.Tempo-40)*270f/200);
        using(var pointer=new Pen(C(IsWinamp?gold:ink),2.6f))g.DrawLine(pointer,0,-18,0,-9);
        g.Restore(state);
    }
}
