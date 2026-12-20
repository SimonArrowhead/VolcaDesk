namespace VolcaDesk;

sealed class VolcaBusyException():IOException("Volca jest zajęta. Zatrzymaj sekwencer i spróbuj ponownie.");

interface IReceiver:IDisposable {
    byte[] Query(byte[] request,int timeoutMs,CancellationToken cancel);
}
// Okno serializuje odczyty i zamykanie. Każdy odczyt ponownie sprawdza model.
sealed partial class MidiSession:IDisposable {
    internal const string ReadingSpace="PAMIĘĆ VOLKI";
    IReceiver? port;
    public bool IsOpen=>port!=null;
    internal SampleSectors? Space {get;private set;}

    public Library Receive(Func<IReceiver> open,Action<Report> report,CancellationToken ct,int delay=1800,bool verifySampleReads=false){
        Space=null;
        for(int attempt=1;;attempt++){
            int channel=-1;
            try{
                ct.ThrowIfCancellationRequested();
                port??=open();
                var bank=Protocol.Download(port,report,ct,c=>channel=c,verifySampleReads);
                // Bank już kompletny. Opcjonalne pytanie o sektory nie może go unieważnić.
                report(new(215,ReadingSpace,"Sprawdzam wolne miejsce…",bank.Used,bank.Size));
                try{Space=Protocol.ReadSpace(port,channel,ct);}
                catch(Exception e) when(e is IOException or TimeoutException or InvalidDataException){
                    // Moduł WinMM kończy się przy błędzie transportu.
                    Disconnect();
                }
                ct.ThrowIfCancellationRequested();
                return bank;
            }catch(Exception ex){
                Disconnect();
                ct.ThrowIfCancellationRequested();
                if(channel>=0 || attempt>=3 || ex is PortOpenTimeoutException or MidiReplyTimeoutException ||
                    ex is not (IOException or TimeoutException))throw;
                report(new(0,$"PONOWIENIE {attempt+1}/3",ex.Message,0,0));
                if(ct.WaitHandle.WaitOne(delay*attempt))ct.ThrowIfCancellationRequested();
            }
        }
    }

    public void Disconnect(){
        var old=port;
        port=null;
        old?.Dispose();
    }
    public void Dispose()=>Disconnect();
}

static partial class Protocol {
    // KORG MIDI Implementation (9) i (10). Dwa liczniki po 14 bitów, bez numeru slotu.
    internal static SampleSectors? ReadSpace(IReceiver io,int channel,CancellationToken ct){
        Library.Check(channel is >=0 and <16,"Niepoprawny kanał MIDI.");
        byte[] request=[0xf0,0x42,(byte)(0x30+channel),0,1,0x2d,0x1b,0xf7];
        ct.ThrowIfCancellationRequested();
        byte[] reply=io.Query(request,1200,ct);
        ct.ThrowIfCancellationRequested();
        if(reply.Length!=12 || !reply.AsSpan(0,6).SequenceEqual(request.AsSpan(0,6)) ||
            reply[6]!=0x4b || reply[11]!=0xf7 || reply.AsSpan(7,4).ContainsAnyInRange((byte)128,byte.MaxValue))
            return null;
        int total=reply[7]+128*reply[8],used=reply[9]+128*reply[10];
        return total>0 && used<=total?new SampleSectors(total,used):null;
    }
    public static byte[] Request(int channel,int cmd,int id) {
        Library.Check(channel is >=0 and <16 && id>=0 && ((cmd==0x1d && id<16) || (cmd is 0x1e or 0x1f && id<200)),"Niepoprawne żądanie.");
        List<byte> bytes=[0xf0,0x42,(byte)(0x30+channel),0,1,0x2d,(byte)cmd];
        bytes.Add((byte)(id&127));
        if(cmd!=0x1d)bytes.Add((byte)(id>>7));
        bytes.Add(0xf7);return bytes.ToArray();
    }
    internal static int Channel(IReceiver io,CancellationToken ct,Action? retry=null){
        ct.ThrowIfCancellationRequested();
        byte echo=(byte)Random.Shared.Next(1,127);
        byte[] Identify()=>io.Query([0xf0,0x42,0x50,0,echo,0xf7],2200,ct);
        byte[] answer;
        try{answer=Identify();}
        catch(MidiReplyTimeoutException ex) when(ex.Identity && ex.Received==0){
            // Sterownik może zgubić pierwsze zapytanie tuż po otwarciu portów.
            // Zmienione echo odrzuca spóźnioną odpowiedź. Ponawiamy wyłącznie odczyt modelu.
            retry?.Invoke();
            if(ct.WaitHandle.WaitOne(350))ct.ThrowIfCancellationRequested();
            echo=(byte)(echo%126+1);
            answer=Identify();
        }
        ct.ThrowIfCancellationRequested();
        Library.Check(answer.Length==15 && answer[0]==240 && answer[1]==66 && answer[2]==80 && answer[3]==1
            && answer[4]<16 && answer[5]==echo && answer[6]==0x2d && answer[7]==1 && answer[8]==8
            && answer[9]==0 && answer[14]==247,"Urządzenie nie potwierdziło modelu volca sample 2.");
        return answer[4];
    }
    public static byte[] Parse(byte[] req,byte[] reply,int size,int id){
        Library.Check(reply.Length>=8 && reply[^1]==0xf7 && reply.AsSpan(0,6).SequenceEqual(req.AsSpan(0,6)),"Nieoczekiwana odpowiedź USB.");
        if(reply[6]==0x24)throw new VolcaBusyException();
        Library.Check(reply[6]==req[6]+0x30,$"Odpowiedź Korga 0x{reply[6]:X2} zamiast danych.");
        int offset=req[6]==0x1d?8:9;
        Library.Check(reply.Length==offset+size+(size+6)/7+1,$"Długość ramki {reply.Length} B jest niezgodna z nagłówkiem.");
        Library.Check(reply[7]==(id&127) && (offset==8 || reply[8]==id>>7),"Nieprawidłowy numer odpowiedzi.");
        var raw=new byte[size];
        for(int i=0,k=offset;i<size;){
            int high=reply[k++];Library.Check(high<128,"Uszkodzona maska.");
            for(int j=0;j<7 && i<size;j++){
                int low=reply[k++];Library.Check(low<128,"Uszkodzony bajt.");
                raw[i++]=(byte)(low|(((high>>j)&1)<<7));
            }
        }
        return raw;
    }
    public static Library Download(IReceiver io,Action<Report> report,CancellationToken ct,Action<int>? connected=null,bool verifySampleReads=false){
        var bank=new Library();int step=0;
        void Status(string title,string text){
            ct.ThrowIfCancellationRequested();report(new(step,title,text,bank.Used,bank.Size));
        }
        Status("ŁĄCZENIE","Sprawdzam model i kanał USB…");
        int channel=Channel(io,ct,()=>Status("PONOWIENIE 2/2","Ponawiam identyfikację Volki…"));
        connected?.Invoke(channel);
        byte[] Read(int cmd,int i,int count){
            ct.ThrowIfCancellationRequested();
            var req=Request(channel,cmd,i);
            var reply=io.Query(req,4500+count/12,ct);
            ct.ThrowIfCancellationRequested();return Parse(req,reply,count,i);
        }
        for(int i=0;i<200;i++){
            Status($"SLOT {i:000} / 199","Pobieram nagłówek próbki…");
            try{
                var h=Read(0x1e,i,32);
                var frames=BitConverter.ToUInt32(h,24);
                Library.Check(frames<=4194304 && bank.Size+frames*2L<=8388608,"Długość przekracza pojemność urządzenia.");
                if(frames==0)bank.Slots.Add(new("",0,0,[]));
                else{
                    string name=Library.Name(h,0,24);
                    Status($"SLOT {i:000} / 199",name);
                    int n=(int)frames*2;
                    var pcm=Read(0x1f,i,n);
                    if(verifySampleReads){
                        Status($"KONTROLA {i:000}",name);
                        Library.Check(h.AsSpan().SequenceEqual(Read(0x1e,i,32)),"Nagłówek zmienił się w czasie odbioru.");
                        var second=Read(0x1f,i,n);
                        if(!pcm.AsSpan().SequenceEqual(second)){
                            int k=0;while(pcm[k]==second[k])k++;
                            throw new InvalidDataException($"Różne odczyty PCM od {k/2/31.25:0.00} ms.");
                        }
                    }
                    bank.Slots.Add(new(name,BitConverter.ToUInt16(h,28),BitConverter.ToUInt16(h,30),pcm));
                }
                step++;
            }catch(Exception e) when(e is not OperationCanceledException){throw new IOException($"Slot {i:000}. {e.Message}",e);}
        }
        for(int i=0;i<16;i++){
            Status($"PATTERN {i+1:00} / 16","Pobieram zapisane sekwencje…");
            try{
                byte[] p=Read(0x1d,i,7936);
                Library.PatternValid(p);bank.Patterns.Add(p);step++;
            }catch(Exception e) when(e is not OperationCanceledException){throw new IOException($"Pattern {i+1:00}. {e.Message}",e);}
        }
        // Dopiero okno po zakończeniu odczytu zatwierdza kompletny bank i 100%.
        ct.ThrowIfCancellationRequested();return bank;
    }
}
