namespace VolcaDesk;

abstract partial class DeckWindow {
    protected string Cycle(Playhead h)=>h.Duration>0?$"{T("CYKL")} {h.Duration:0.000} s":T("BRAK KROKÓW");
}

sealed partial class Desk {
    string OperationLabel(string operation){
        int space=operation.IndexOf(' ');
        if(space>0 && operation[..space] is "PONOWIENIE" or "KONTROLA")
            return T(operation[..space])+operation[space..];
        return T(operation);
    }
    string DetailLabel(Report report){
        if(report.Operation.StartsWith("KONTROLA ",StringComparison.Ordinal) ||
            report.Operation.StartsWith("SLOT ",StringComparison.Ordinal) && report.Detail!="Pobieram nagłówek próbki…")
            return report.Detail;
        const string stop="Esc zatrzyma po tej pozycji";
        if(report.Operation=="WYSYŁAM" && report.Detail.EndsWith(stop,StringComparison.Ordinal))
            return report.Detail[..^stop.Length]+T(stop);
        return T(report.Detail);
    }
    const string LostConnection="UTRACONO POŁĄCZENIE";
    const string MidiUnavailable="USB OK • BŁĄD MIDI";
    internal string ConnectionStatus=>RestartPending?"TRWA RESTART USB":multipleVolcas?"KILKA URZĄDZEŃ":
        !(usb??(session.IsOpen && pending!=null))?sawVolca?LostConnection:"BRAK WYKRYTEJ VOLKI":
        uploadBlocked || info.Operation is "TIMEOUT MIDI" or "PORT MIDI ZAJĘTY" or "WINDOWS ZWALNIA MIDI" or StuckMidi or "MOŻNA PONOWIĆ"?MidiUnavailable:"VOLCA PODŁĄCZONA";
    internal string FileStatus=>pending==null?"":Unsaved?"BIBLIOTEKA NIEZAPISANA LOKALNIE":"BIBLIOTEKA ZAPISANA LOKALNIE";
    bool showSync;
    internal string VolcaStatus=>Workspace.Wave.HasEdits?"* NIEWYSŁANE DO VOLKI":!Changes.Local?"ZGODNE Z VOLKĄ":
        Changes.VerifiedChanges?"WYSŁANO ZMIANY":"BIBLIOTEKA LOKALNA";
    protected override void DrawBody(){
        void Digit(int n,int x,int y){
            int mask=n==-2?0x40:n<0?0:new[]{63,6,91,79,102,109,125,7,127,111}[n];
            int L(int i)=>(mask&(1<<i))!=0?Signal:IsWinamp?0x0d2813:0x402725;
            Box(x+3,y,18,4,L(0));Box(x+20,y+4,4,16,L(1));Box(x+20,y+23,4,16,L(2));
            Box(x+3,y+39,18,4,L(3));Box(x,y+23,4,16,L(4));Box(x,y+4,4,16,L(5));Box(x+3,y+19,18,4,L(6));
        }
        Panel(13,34,W-26,99,IsVolca?0xc6c3c2:screen);
        if(IsVolca)Box(15,36,140,95,0x282024);
        var h=Audio.Head;
        bool playing=ShowingAudio && h.Index>=0;
        bool tempo=ShowingTempo,largeTempo=tempo && !InProgress;
        int n=largeTempo?Audio.Tempo:playing?Disk!=null?Workspace.Explorer.ActiveNumber:h.Index+(h.Pattern?1:0):info.Step*100/216;
        bool lostView=!playing && !largeTempo && !InProgress && info.Operation==LostConnection;
        if(lostView){
            Digit(-2,28,49);Digit(-2,59,49);Digit(-2,90,49);
        }else{
            Digit(n>=100 || !largeTempo && playing && !h.Pattern?n/100:-1,28,49);
            Digit(n>=10 || playing?n/10%10:-1,59,49);
            Digit(n%10,90,49);
        }
        if(playing){
            if(h.State==Transport.Playing)Triangle(129,71,12,Signal);
            else if(h.State==Transport.Paused){Box(127,64,4,14,Signal);Box(135,64,4,14,Signal);}
            else Box(127,65,12,12,Signal);
        }else if(!largeTempo && !lostView)Label("%",119,63,38,34,25,Signal,true,true);
        int alert=IsVolca?0x94151b:IsWinamp?gold:led;
        bool occupied=info.Operation=="PORT MIDI ZAJĘTY";
        int heading=occupied?(IsVolca?0x303030:0xdddddd):error?alert:IsVolca?ink:IsWinamp?phosphor:white;
        int detail=occupied?(IsVolca?0x404040:0xbebebe):error?alert:IsVolca?ink:IsWinamp?0x94f39c:pale;
        if(playing){
            string name=Disk is {} clip?Path.GetFileName(clip.FilePath):h.Pattern?pending!.PatternName(h.Index):SampleCaption(pending!.Slots[h.Index]);
            string state=h.State switch{Transport.Playing=>"PLAY",Transport.Paused=>"PAUZA",_=>"STOP"};
            string step=h.Step<0?"":$"    {T("KROK")} {h.Step+1:00}";
            Label(string.IsNullOrEmpty(name)?$"{T("PATTERN")} {h.Index+1:00}":name,169,42,W-196,26,18,IsVolca?ink:IsWinamp?phosphor:white,true,true);
            string timing=h.Pattern?Cycle(h)+step:$"{h.Seconds:0.00} / {h.Duration:0.00} s";
            Label($"{T(state)}    {timing}",169,68,W-188,22,14,IsVolca?ink:IsWinamp?0x94f39c:pale,true,true);
        }else{
            Label(OperationLabel(info.Operation),169,42,W-196,26,19,heading,true,true);
            Label(DetailLabel(info),169,68,W-196,22,13,detail,error && !occupied);
        }
        Box(24,100,115,1,0x535151);
        string caption=playing?Disk!=null?"PLIK Z DYSKU":h.Pattern?"PATTERN":"SAMPEL":"VOLCA SAMPLE 2";
        if(tempo)Label(largeTempo?"BPM":$"{Audio.Tempo} BPM",18,102,128,22,14,Signal,true,true,1);
        else Label(T(caption),18,102,128,22,13,muted,true,true,1);
        if(WaitingForWindows)
            Label($"{T("CZEKAM JESZCZE")} {Math.Max(0,(deadline-Environment.TickCount64+999)/1000)} s    {T("ESC ANULUJE")}",169,97,W-196,27,13,IsVolca?ink:muted,true,true);
        else if(Busy && info.Operation=="ZWALNIANIE MIDI")
            Label($"{T("LIMIT CZASU ZA")} {Math.Max(0,(deadline-Environment.TickCount64+999)/1000)} s",169,97,W-196,27,13,IsVolca?ink:muted,true,true);
        else DrawCapacity();
        Panel(13,138,W-26,16,IsVolca?0xb7b4b3:screen);
        int complete=lostView?0:playing?(int)(h.Position*52):info.Step*52/216;
        for(int i=0;i<52;i++){
            int left=i*(W-36)/52,right=(i+1)*(W-36)/52;
            int color=Theme switch{
                Appearance.Volca=>i<complete?0xe3372f:0x878483,
                Appearance.Studio=>i<complete-1?0xc2cbce:i<complete?led:0x43474b,
                Appearance.Winamp=>i>=complete?0x1b2b20:i<32?phosphor:i<41?0xbbeb4e:i<48?gold:0xff8a30,
                _=>i<complete?led:0x493435
            };
            Box(19+left,142,right-left-2,8,color);
        }
        if(playing)Button(SeekId,15+(int)((W-40)*h.Position),138,10,16);
        DrawPlayer(h);
        int connectionColor=ConnectionStatus is LostConnection or MidiUnavailable?(IsWinamp?gold:Classic || IsVolca?0x94151b:led):FrameText;
        Label(T(ConnectionStatus),13,202,166,22,12,connectionColor,true,true);
        if(pending!=null){
            int fileColor=Unsaved?(Classic?red:IsWinamp?gold:0x94151b):FrameText;
            Label(T(showSync?VolcaStatus:FileStatus),181,202,W-204,22,12,showSync?FrameText:fileColor,true,true,2);
        }
    }
}
