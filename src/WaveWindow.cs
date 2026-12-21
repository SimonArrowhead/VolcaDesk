using System.Runtime.InteropServices;
namespace VolcaDesk;

sealed partial class WaveWindow {
    sealed record PlotColors(int Background,int Wave,int CutArea,int CutWave,int Grid,int Zero,int Scale,
        int StepLine,int StepNumber,int Handle,int HandleText,int Cursor,int Clip){
        internal static readonly PlotColors ClassicPlot=new(
            Background:0x1d1f22,Wave:0xe5e6e1,CutArea:0x101113,CutWave:0x606468,
            Grid:0x373a3d,Zero:0x52565a,Scale:0xacb2b4,StepLine:0x4a4b4d,StepNumber:0xb6b8bc,
            Handle:0xe0bb76,HandleText:ink,Cursor:0xff615b,Clip:0xff816b);
        internal static readonly PlotColors Studio=ClassicPlot with{Wave=0x96d9ed};
        internal static readonly PlotColors Winamp=ClassicPlot with{
            Background=0x020605,Wave=phosphor,Grid=0x14321c,Handle=gold,Cursor=gold};
        internal static readonly PlotColors Volca=new(
            Background:TableColors.Pearl.Background,Wave:TableColors.Pearl.Text,
            CutArea:0xd3d0ce,CutWave:0x868180,Grid:0xd9d6d4,Zero:0xa8a3a1,Scale:TableColors.Pearl.Muted,
            StepLine:TableColors.Silver.Background,StepNumber:TableColors.Pearl.Number,
            Handle:0x484446,HandleText:white,Cursor:red,Clip:TableColors.Pearl.Highlight);
    }
    PlotColors Plot=>Theme switch{
        Appearance.Volca=>PlotColors.Volca,Appearance.Studio=>PlotColors.Studio,
        Appearance.Winamp=>PlotColors.Winamp,_=>PlotColors.ClassicPlot
    };
    const int ScrubId=1,StartId=2,EndId=3,SpeedId=4,LevelId=5,UndoId=6,ResetId=7,ExportId=8,
        MinusId=9,PlusId=10,SaveId=11,LeftHandle=12,RightHandle=13,
        PreviousId=14,PlayId=15,NextId=16;
    const int LeftEdge=19;
    int TopEdge=>Disk!=null?77:57;
    int RightEdge=>W-20;
    int BottomEdge=>H-(shownPattern?34:69);
    int PlotWidth=>RightEdge-LeftEdge;
    int FieldWidth=>(W-30-(Disk==null?146:211))/4;
    int ControlsTop=>H-62;
    byte[] data=[];
    int channels,frames,peak,first,span,shownIndex=-1;
    bool shownPattern;
    SampleEdit? draft;
    (int First,int Span,int Width) cached;
    (int Min,int Max)[] columns=[];
    internal WaveWindow():base("WAVEFORM",146,626,226){}
    protected override bool HasMenu=>Workspace!=null && Engine.Head.Pattern;
    protected override void ShowPanelMenu()=>ShowPatternExport(MenuAnchor);
    Rectangle NameArea=>new(14,30,W-288,21);
    void ShowPatternExport(Point location){
        var head=Engine.Head;
        if(head.Pattern)Workspace.Patterns.ShowPatternMenu(this,location,head.Index);
    }
    int FrameAt(int x)=>Math.Clamp(first+(int)Math.Round((x-LeftEdge)*(double)span/PlotWidth),0,frames);
    int XAt(double frame)=>LeftEdge+(int)Math.Round((frame-first)*PlotWidth/span);
    void EnsureView(Playhead h){
        byte[] next=h.Index<0?[]:h.Pattern?Mix(h.Index,Engine.Tempo):Original(h.Index).Pcm;
        if(data==next && shownIndex==h.Index && shownPattern==h.Pattern)return;
        data=next;shownIndex=h.Index;shownPattern=h.Pattern;
        draft=null;cached=default;
        channels=h.Pattern?2:1;
        first=0;span=frames=data.Length/(channels*2);
        peak=0;
        foreach(short value in MemoryMarshal.Cast<byte,short>(data))peak=Math.Max(peak,Math.Abs((int)value));
    }
    void Envelope(){
        if(cached==(first,span,PlotWidth))return;
        cached=(first,span,PlotWidth);
        if(columns.Length!=PlotWidth)columns=new (int,int)[PlotWidth];
        var pcm=MemoryMarshal.Cast<byte,short>(data);
        for(int x=0;x<PlotWidth;x++){
            int a=first+(int)((long)x*span/PlotWidth);
            int b=first+(int)((long)(x+1)*span/PlotWidth);
            int low=short.MaxValue,high=short.MinValue;
            for(int i=a*channels;i<Math.Max(a+1,b)*channels;i++){
                int v=pcm[i];low=Math.Min(low,v);high=Math.Max(high,v);
            }
            columns[x]=(low,high);
        }
    }
    Rectangle ControlBounds(int id){
        if(id is >=PreviousId and <=NextId)return new(W-(shownPattern?181:260)+34*(id-PreviousId),H-26,32,19);
        if(id==SaveId)return new(W-155,H-26,75,19);
        if(id<=LevelId)return new(15+(id-StartId)*FieldWidth,ControlsTop,FieldWidth-3,32);
        if(Disk!=null && id<=ExportId){
            if(id==ExportId)return new(W-119,ControlsTop,103,32);
            return new(W-226+(id-UndoId)*54,ControlsTop,51,32);
        }
        if(id==ExportId)return Rectangle.Empty;
        if(id<=ResetId)return new(W-161+(id-UndoId)*73,ControlsTop,70,32);
        return new(W-76+28*(id-MinusId),H-26,25,19);
    }
    void Key(int id,string caption,bool enabled=true){
        var r=ControlBounds(id);
        Button(id,r.X,r.Y,r.Width,r.Height);
        Label(T(caption),r.X,r.Y,r.Width,r.Height,11,enabled?ink:0x797979,true,false,1);
    }
    bool CanTransport(int id)=>Player.CanListen && shownIndex>=0 && (id!=PlayId || frames>0);
    void TransportButtons(Playhead head){
        for(int id=PreviousId;id<=NextId;id++){
            var r=ControlBounds(id);
            Button(id,r.X,r.Y,r.Width,r.Height);
            int shift=down==id && hover==id?1:0;
            int x=r.X+r.Width/2+shift,y=r.Y+r.Height/2+shift;
            int color=CanTransport(id)?IsWinamp?0x232b3b:0x303134:0x85878a;
            using var brush=new SolidBrush(C(color));
            void Triangle(int start,int width)=>Canvas.FillPolygon(brush,
                new Point[]{new(start,y-5),new(start+width,y),new(start,y+5)});
            if(id==PlayId){
                if(head.State==Transport.Playing){
                    Box(x-4,y-5,3,10,color);Box(x+1,y-5,3,10,color);
                }else Triangle(x-4,9);
            }else{
                int dir=id==PreviousId?-1:1;
                Triangle(x-dir*7,dir*6);Triangle(x,dir*6);
                Box(x+dir*7-1,y-5,2,10,color);
            }
        }
    }
    void Field(int id,string label,string value){
        var r=ControlBounds(id);
        Panel(r.X,r.Y,r.Width,r.Height,IsVolca?TrackColors.Background:IsWinamp?0x030605:0x303134);
        int color=IsVolca?TrackColors.Text:IsWinamp?phosphor:white;
        int caption=IsVolca?TrackColors.Muted:IsWinamp?gold:0xbdbfc0;
        Label(T(label),r.X+2,r.Y+1,r.Width-4,14,10,caption,true,true,1);
        Label(value,r.X+2,r.Y+12,r.Width-4,18,13,color,true,true,1);
        if(hover==id || down==id)Rim(r.X,r.Y,r.Width,r.Height,IsWinamp?gold:red,IsWinamp?gold:red);
    }
    void Marker(int x,bool start,PlotColors colors){
        if(x<LeftEdge || x>RightEdge)return;
        int y=start?TopEdge:BottomEdge-15;
        Box(x,TopEdge,1,BottomEdge-TopEdge,colors.Handle);
        int left=Math.Clamp(start?x:x-15,LeftEdge,RightEdge-15);
        Box(left,y,16,15,colors.Handle);
        Label(start?"A":"B",left,y,16,15,12,colors.HandleText,true,true,1);
    }
    protected override void DrawBody(){
        if(Bank==null && Disk==null){EmptyBank("WAVEFORM");return;}
        var h=Engine.Head;
        EnsureView(h);
        string name=Disk is {} source?$"{T("DYSK")}{(source.Dirty?"*":"")}   {Path.GetFileName(source.FilePath)}":h.Index<0?T("Brak sampli"):h.Pattern?$"PTN {h.Index+1:00}   {Bank!.PatternName(h.Index)}":
            $"SMP {h.Index:000}{(IsEdited(h.Index)?"*":"")}   {SampleCaption(Original(h.Index))}";
        var title=NameArea;
        Label(name,title.X,title.Y,title.Width,title.Height,14,FrameText,true,true);
        if(frames==0){
            Panel(13,54,W-26,H-84,IsVolca?ListColors.Background:screen);
            Label(T(h.Pattern?"Brak aktywnych kroków":"Wybierz zajęty slot w Bibliotece"),20,55,W-40,H-86,14,
                IsVolca?ListColors.Text:IsWinamp?phosphor:white,true,true,1);
            TransportButtons(h);
            return;
        }
        var range=h.Pattern?new SampleEdit(0,frames,65535,16384):draft??Range(h.Index);
        var active=h.Pattern?range:Range(h.Index);
        double cursor=active.Start+h.Position*(active.End-active.Start);
        bool changed=!h.Pattern && range!=new SampleEdit(Original(h.Index));
        int rate=h.Pattern?PreviewEngine.Rate:Slot.SampleRate;
        string peakText=peak==0?"−∞":$"{20*Math.Log10(peak/32768d):0.0}";
        string format=h.Pattern?$"{Engine.Tempo} BPM   MIX":changed?T("PCM   EDYCJA"):"PCM   31 250 Hz";
        if(Disk is {} clip){
            format=$"{clip.Rate} Hz  {clip.Channels} {T("kan.")}";
            bool warn=!clip.Compatible || (range.End-range.Start)*2d/(range.Speed==0?1:range.Speed/16384d)>DiskClip.Limit;
            string status=Player.WritingAudio?"ZAPISUJĘ PLIK…":!clip.Compatible?
                "Format niezgodny z Volką. Zapisz WAV dla Volki. Import do biblioteki konwertuje plik.":
                warn?"Za duży dla Volki. Skróć fragment A–B lub zwiększ prędkość.":
                "WAV zgodny z Volką   •   mono   •   PCM 16 bit   •   31 250 Hz";
            Label(T(status),14,50,W-28,19,12,warn?(IsWinamp?gold:0x94151b):FrameDetail,true);
        }
        Label($"{format}    PEAK {peakText} dBFS",W-297,30,282,21,12,FrameText,true,true,2);
        var colors=Plot;
        Panel(13,TopEdge-5,W-26,BottomEdge-TopEdge+11,colors.Background);
        int center=(TopEdge+BottomEdge)/2,half=(BottomEdge-TopEdge-34)/2;
        int playColor=colors.Cursor;
        int ax=XAt(range.Start),bx=XAt(range.End);
        if(!h.Pattern){
            int left=Math.Clamp(ax,LeftEdge,RightEdge),right=Math.Clamp(bx,LeftEdge,RightEdge);
            if(left>LeftEdge)Box(LeftEdge,TopEdge,left-LeftEdge,BottomEdge-TopEdge,colors.CutArea);
            if(right<RightEdge)Box(right,TopEdge,RightEdge-right,BottomEdge-TopEdge,colors.CutArea);
        }
        int grid=colors.Grid;
        foreach(int y in new[]{center-half/2,center,center+half/2})Box(LeftEdge,y,PlotWidth,1,y==center?colors.Zero:grid);
        int ticks=Math.Max(3,PlotWidth/110);
        for(int t=0;t<=ticks;t++){
            int x=LeftEdge+t*PlotWidth/ticks;
            Box(x,TopEdge,1,BottomEdge-TopEdge-1,grid);
            double seconds=(first+span*(double)t/ticks)/rate;
            string time=span<rate/8?$"{seconds*1000:0.00} ms":$"{seconds:0.000} s";
            int width=time.Length*7+6;
            int tx=x-(t==0?0:t==ticks?width:width/2);
            if(!h.Pattern && bx>=LeftEdge && bx<=RightEdge && bx>=tx && bx<tx+width+17){
                if(t!=ticks || bx<RightEdge-15)continue;
                tx=bx-width-17;
            }
            Label(time,tx,BottomEdge-15,width,15,11,colors.Scale,false,true,t==0?0:t==ticks?2:1);
        }
        if(h.Pattern){
            int mask=Bank!.ActiveSteps(h.Index),order=0;
            int total=System.Numerics.BitOperations.PopCount((uint)mask);
            for(int i=0;i<16;i++){
                if((mask&(1<<i))==0)continue;
                int x=XAt(order++*(double)frames/total);
                if(x<LeftEdge || x>RightEdge-17)continue;
                Box(x,TopEdge,1,BottomEdge-TopEdge-16,colors.StepLine);
                Label($"{i+1:00}",x+1,TopEdge,20,15,11,h.Step==i?playColor:colors.StepNumber,true,true);
            }
        }
        Envelope();
        using var pen=new Pen(C(colors.Wave),1);
        int Y(int v)=>center-(int)Math.Round(v*half/32768d);
        int previous=0;
        for(int i=0;i<columns.Length;i++){
            int x=i+LeftEdge;
            var (low,high)=columns[i];
            int top=Y(high),bottom=Y(low);
            bool outside=x<ax || x>=bx;
            pen.Color=C(outside?colors.CutWave:low==short.MinValue || high==short.MaxValue?colors.Clip:colors.Wave);
            if(i>0 && (previous<top || previous>bottom))Canvas.DrawLine(pen,x-1,previous,x,Math.Clamp(previous,top,bottom));
            Canvas.DrawLine(pen,x,top,x,Math.Max(top+1,bottom));
            previous=Math.Clamp(previous,top,bottom);
        }
        if(!h.Pattern){Marker(ax,true,colors);Marker(bx,false,colors);}
        int cx=XAt(cursor);
        if(cx>=LeftEdge && cx<=RightEdge){
            if(IsVolca)Box(cx-1,TopEdge+14,3,BottomEdge-TopEdge-30,white);
            Box(cx,TopEdge+14,1,BottomEdge-TopEdge-30,playColor);
            for(int j=0;j<6;j++)Box(cx-5+j,TopEdge+12+j,11-2*j,1,playColor);
        }
        if(!h.Pattern){
            Field(StartId,"A  START",$"{range.Start/(double)rate:0.0000} s");
            Field(EndId,"B  KONIEC",$"{range.End/(double)rate:0.0000} s");
            Field(SpeedId,"PRĘDKOŚĆ",$"{(range.Speed==0?1:range.Speed/16384d):0.000} ×");
            Field(LevelId,"POZIOM",$"{range.Level*100d/65535:0.0} %");
            Key(UndoId,"Cofnij",HasUndo(h.Index));
            Key(ResetId,"Reset",changed);
            Key(SaveId,"Zapisz");
        }
        if(Disk!=null)Key(ExportId,"WAV dla Volki…");
        TransportButtons(h);
        Key(MinusId,"−",span<frames);Key(PlusId,"+",span>Math.Min(16,frames));
        string hint=hover switch{
            PreviousId=>"Poprzedni (Z)",
            PlayId=>h.State==Transport.Playing?"Pauza (Spacja)":"Odtwórz (Spacja)",
            NextId=>"Następny (B)",
            StartId or EndId=>"Przeciągnij lub użyj kółka   •   Shift = 4× wolniej",
            LeftHandle or RightHandle=>"Shift + przeciąganie = 4× wolniej   •   Shift + kółko = lewo / prawo",
            SpeedId or LevelId=>"Shift = dokładniej   •   Dwuklik = przywróć",
            ResetId=>Disk!=null?"Przywróć plik sprzed edycji.":"Przywróć stan z pobrania lub importu.",
            UndoId=>"Cofnij ostatnią zmianę tego sampla (Ctrl+Z).",
            ExportId when Disk!=null=>"Nowy WAV mono z prędkością i poziomem. Oryginał zostaje na dysku.",
            SaveId when Disk!=null=>"Zapis na dysku. Nadpisanie wymaga potwierdzenia (Ctrl+S).",
            SaveId=>"Zapisz wszystkie zmiany w bibliotece (Ctrl+S).",
            ScrubId=>$"{cursor/rate:0.0000} s   {T("Kółko = zoom   Shift + kółko = w lewo / w prawo")}",
            _=>$"{cursor/rate:0.0000} s    •    ZOOM {frames/(double)span:0.#}×"
        };
        if(h.Pattern && hover!=ScrubId && hover is not (>=PreviousId and <=NextId))
            hint=$"{T("MIKS")}  •  {rate/1000} kHz  •  {Cycle(h)}  •  {hint}";
        Label(T(hint),14,H-26,ControlBounds(PreviousId).Left-18,20,h.Pattern?12:11,FrameText,true,true);
    }
}
