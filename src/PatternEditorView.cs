namespace VolcaDesk;

sealed partial class PatternEditor {
    // Wspólne granice dla myszy i rysowania, z odstępem co cztery kroki.
    Rectangle Area(int x,int y,int width,int height){
        int Y(int v)=>30+(v-30)*(H-30)/(Design.Height-30);
        return new(x,Y(y),width,Y(y+height)-Y(y));
    }
    Rectangle Row(int n,int count,int left,int y,int height,bool beats=false){
        int width=W-13-left+3-(beats?15:0);
        int x=left+n*width/count+(beats?5*(n/4):0);
        return Area(x,y,(n+1)*width/count-n*width/count-3,height);
    }
    Rectangle RegionFor(int id)=>id switch{
        Previous=>Area(13,36,29,28),Next=>Area(43,36,29,28),
        Rename=>Area(W-230,36,99,28),Play=>Area(W-128,36,115,28),
        Choose=>Area(13,100,W-26,30),
        <Flags=>Row(id-Level,3,13,202,31),
        <Parts=>Row(id-Flags,5,13,238,27),
        <Hits=>Row(id-Parts,10,75,69,26),
        _=>Row(id-Hits,16,13,157,36,true)
    };
    void Caption(string text,Rectangle r,int color,int size=13,int align=1,bool mono=false)=>
        Label(text,r.X+4,r.Y,r.Width-8,r.Height,size,color,true,mono,align);
    void Key(int id,string text,bool lit=false,bool lamp=false){
        var r=RegionFor(id);
        bool enabled=Available(id);
        Button(enabled?id:-100,r.X,r.Y,r.Width,r.Height);
        if(lamp){
            int x=r.X+8,y=r.Top+(r.Height-7)/2;
            Box(x,y,7,7,lit?(IsWinamp?0x008825:red):0x85858a);
            if(lit)Box(x+1,y+1,5,4,IsWinamp?phosphor:led);
            r.X+=9;r.Width-=9;
        }else if(lit){
            Panel(r.X,r.Y,r.Width,r.Height,TrackColors.Background);
            Caption(text, r,IsWinamp?phosphor:IsVolca?0x94151b:led,15,1,true);
            return;
        }
        Caption(T(text),r,enabled?ink:0x727379,12);
    }
    void Pad(int id,byte[] data){
        int step=id-Hits;
        bool hit=IsOn(data,id),active=IsOn(data,id,active:true);
        var r=RegionFor(id);
        int x=r.X,y=r.Y,w=r.Width,h=r.Height;
        int fill=active?(IsWinamp?0x162720:IsVolca?0xb7b4b3:0x444549):
            IsWinamp?0x101915:IsVolca?0xd4d0ce:0x28282a;
        Panel(x,y,w,h,fill);
        if(hit){
            int light=active?(IsWinamp?phosphor:IsVolca?red:led):
                IsWinamp?0x45684b:IsVolca?0xc09491:0x80514f;
            Box(x+3,y+3,w-6,h-6,light);
            Box(x+3,y+h-6,w-6,3,IsWinamp?0x2a9349:0x9d2824);
        }
        int color=hit && active?(IsWinamp?0x09200c:IsVolca?white:0x281616):
            IsVolca?ink:!active && !hit?0xbabac0:white;
        Caption(active?$"{step+1:00}":"×",r,color,active?15:19,1,true);
        if(hover==id)Rim(x+1,y+1,w-2,h-2,IsWinamp?gold:ink,IsWinamp?gold:ink);
        if(Player.PlayingStep==step)Box(x,y+h+1,w,3,IsWinamp?gold:red);
    }
    void Parameter(int id,string title,byte[] data){
        var r=RegionFor(id);
        int n=Value(data,id);
        int shown=id==Pan || (id==Speed && data[Offset+12]<128)?n-64:n;
        int level=id==Speed && data[Offset+12]<128?Math.Clamp((n-40)*127/48,0,127):n;
        var colors=TrackColors;
        Panel(r.X,r.Y,r.Width,r.Height,hover==id?colors.Hover:colors.Background);
        Label(T(title),r.X+7,r.Y,r.Width-65,r.Height-4,12,colors.Text,true,true);
        Label($"{shown}",r.Right-56,r.Y,48,r.Height-4,15,colors.Number,true,true,2);
        Box(r.X+6,r.Bottom-7,r.Width-12,3,IsVolca?0x92908f:0x454947);
        Box(r.X+6,r.Bottom-7,(r.Width-12)*level/127,3,IsWinamp?phosphor:IsVolca?0x555555:led);
    }
    string Hint()=>hover switch{
        >=Hits=>"Pominięcie kroku dotyczy wszystkich tracków",
        >=Level and <=Speed=>"Przeciągnij lub użyj kółka  •  Shift precyzyjnie",
        Choose=>"Wybierz slot z Biblioteki dla tego tracku",
        Flags+3=>"Motion może zastąpić ustawienia tracku",
        Flags+4=>"Pogłos usłyszysz na Volce po wysłaniu",
        _ when Bank.ActiveSteps(Index)==0=>"Włącz krok prawym przyciskiem, aby odtworzyć pattern",
        _ when !HasSample=>"Pusty slot  •  Wybierz sampel z Biblioteki",
        _ when (Data[Offset+9]&16)==0=>"Track wyciszony  •  Wyłącz Mute, aby go usłyszeć",
        _ when Player.Changes.Patterns[Index]=>"* Zmiany patternu niewysłane do Volki",
        _=>"Spacja   Play / Stop     ↑ ↓   Track     ← →   Pattern"
    };
    Rectangle NameArea=>Area(77,36,W-312,28);
    protected override void DrawBody(){
        if(Patterns.Bank==null){EmptyBank("PATTERN EDITOR");return;}
        var data=draft??Data;
        Key(Previous,"◀");Key(Next,"▶");
        var r=NameArea;
        Panel(r.X,r.Y,r.Width,r.Height,ListColors.Background);
        string name=Bank.PatternName(Index);
        Caption($" PTN {Index+1:00}{(Player.Changes.Patterns[Index]?"*":"")}   {(name==""?"—":name)}",r,ListColors.Number,15,0,true);
        Key(Rename,"Zmień nazwę");
        Key(Play,Running?"■   Stop":"▶   Graj PTN");
        Caption(T("KROKI"),Area(10,133,100,21),FrameText,12,0);
        Caption(T("LPM  Uderzenie     •     PPM  Aktywny krok"),Area(113,133,W-123,21),FrameDetail,12,2);
        Caption(T("TRACK"),Area(10,69,63,26),FrameText,12,0);
        for(int i=0;i<10;i++){
            Key(Parts+i,$"{i+1:00}",Patterns.PartMarked(i));
            if(i==Part && Patterns.TrackColumn && Patterns.GroupLabel.Length>0){
                var selected=RegionFor(Parts+i);
                Box(selected.Left+3,selected.Bottom-4,selected.Width-6,2,IsWinamp?gold:led);
            }
        }
        var slot=RegionFor(Choose);
        Panel(slot.X,slot.Y,slot.Width,slot.Height,hover==Choose?ListColors.Hover:ListColors.Background);
        Caption($" {T("SLOT")} {SlotNo:000}   {SampleCaption(Bank.Slots[SlotNo])}",slot with{Width=slot.Width-30},ListColors.Text,15,0,true);
        Button(Choose,slot.Right-28,slot.Top,28,slot.Height);
        Label("▼",slot.Right-28,slot.Top,28,slot.Height,11,ink,true,false,1);
        for(int i=0;i<16;i++)Pad(Hits+i,data);
        Parameter(Level,"GŁOŚNOŚĆ",data);
        Parameter(Pan,"PANORAMA",data);
        Parameter(Speed,data[Offset+12]<128?"PÓŁTONY":"PRĘDKOŚĆ",data);
        for(int i=0;i<features.Length;i++){
            var (label,bit)=features[i];
            bool lit=((data[Offset+9]&bit)!=0)^(bit==16);
            Key(Flags+i,label,lit,true);
        }
        DrawSampleTarget();
        string hint=Patterns.GroupLabel is {Length:>0} groupText?$"{groupText}   •   {T(Hint())}":T(Hint());
        Caption(DropHint??hint,Area(10,273,W-30,27),FrameDetail,12,0);
    }
}
