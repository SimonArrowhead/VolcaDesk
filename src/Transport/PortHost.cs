using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;

internal sealed class PortHost : IDisposable {
    [DllImport("winmm.dll")]static extern int midiInGetNumDevs();
    [DllImport("winmm.dll")]static extern int midiOutGetNumDevs();
    [DllImport("winmm.dll")]static extern int midiInGetDevCapsW(UIntPtr id,[Out]byte[] b,int size);
    [DllImport("winmm.dll")]static extern int midiOutGetDevCapsW(UIntPtr id,[Out]byte[] b,int size);
    [DllImport("winmm.dll")]static extern int midiInOpen(out IntPtr h,int id,IntPtr cb,IntPtr ctx,int flags);
    [DllImport("winmm.dll")]static extern int midiOutOpen(out IntPtr h,int id,IntPtr cb,IntPtr ctx,int flags);
    [DllImport("winmm.dll")]static extern int midiInPrepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")]static extern int midiInUnprepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")]static extern int midiOutPrepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")]static extern int midiOutUnprepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")]static extern int midiInAddBuffer(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")]static extern int midiOutLongMsg(IntPtr h,IntPtr p,int size);
    [DllImport("winmm.dll")]static extern int midiInStart(IntPtr h);
    [DllImport("winmm.dll")]static extern int midiInReset(IntPtr h);
    [DllImport("winmm.dll")]static extern int midiInClose(IntPtr h);
    [DllImport("winmm.dll")]static extern int midiOutClose(IntPtr h);
    const int H=64, N=32768; // x86 MIDIHDR
    IntPtr input,output;
    List<IntPtr> buffers=new List<IntPtr>();
    int head;
    static readonly Stopwatch elapsed=new Stopwatch();
    static bool trace;
    static void Stage(string text){
        if(trace)try{Console.Error.WriteLine(elapsed.ElapsedMilliseconds+" ms  "+text);}catch(IOException){}
    }
    static void Check(int rc) {
        if(rc==4)throw new IOException("Port zajęty. Zwolnij go w innych programach MIDI.");
        if(rc!=0)throw new IOException("Błąd WinMM "+rc+". Sprawdź USB i spróbuj ponownie.");
    }
    static int Find(bool incoming) {
        Stage(incoming?"Liczę wejścia MIDI":"Liczę wyjścia MIDI");
        int n=incoming?midiInGetNumDevs():midiOutGetNumDevs(), index=-1;
        Stage(incoming?"Sprawdzam nazwy wejść":"Sprawdzam nazwy wyjść");
        for(int i=0;i<n;i++){
            byte[] b=new byte[84];var id=new UIntPtr((uint)i);
            int rc=incoming?midiInGetDevCapsW(id,b,76):midiOutGetDevCapsW(id,b,84);
            if(rc!=0)continue;
            string name=Encoding.Unicode.GetString(b,8,64).Split('\0')[0].ToLowerInvariant();
            if(!name.Contains("volca") || !name.Contains("sample"))continue;
            if(index>=0)throw new InvalidDataException("Wykryto kilka portów Volki. Podłącz tylko jedną.");
            index=i;
        }
        if(index<0)throw new IOException("Brak portu MIDI "+(incoming?"IN":"OUT")+" Volki. Sprawdź USB i ponów próbę.");
        return index;
    }
    static IntPtr Header(int size) {
        IntPtr p=Marshal.AllocHGlobal(H+size);
        Marshal.Copy(new byte[H],0,p,H);
        Marshal.WriteIntPtr(p,IntPtr.Add(p,H));Marshal.WriteInt32(p,4,size);return p;
    }
    static bool Done(IntPtr p){return (Marshal.ReadInt32(p,16)&1)!=0;}
    void Open(){
        if(IntPtr.Size!=4)throw new IOException("Wymagany moduł x86.");
        Stage("Szukam MIDI IN");int a=Find(true);
        Stage("Szukam MIDI OUT");int b=Find(false);
        Stage("Otwieram MIDI IN");
        Check(midiInOpen(out input,a,IntPtr.Zero,IntPtr.Zero,0));
        Stage("Otwieram MIDI OUT");
        Check(midiOutOpen(out output,b,IntPtr.Zero,IntPtr.Zero,0));
        Stage("Bufory MIDI");
        for(int i=0;i<24;i++){
            var p=Header(N);buffers.Add(p);
            Check(midiInPrepareHeader(input,p,H));Check(midiInAddBuffer(input,p,H));
        }
        Stage("Start MIDI IN");
        Check(midiInStart(input));
        Stage("Porty gotowe");
    }
    internal static bool Allowed(byte[] b){
        if(b.Length<6 || b[0]!=240 || b[1]!=66 || b[b.Length-1]!=247)return false;
        if(b.Length==6)return b[2]==80 && b[3]==0 && b[4]<128;
        if(b[2]<48 || b[2]>63 || b[3]!=0 || b[4]!=1 || b[5]!=45)return false;
        if(b.Length==8)return b[6]==0x1b;
        if(b.Length==9)return b[6]==29 && b[7]<16;
        return b.Length==10 && (b[6]==30 || b[6]==31) && b[7]<128 && b[7]+128*b[8]<200;
    }
    // Osobny filtr zapisu. Dane sampla muszą odpowiadać ostatniemu potwierdzonemu nagłówkowi.
    internal sealed class WriteFilter {
        int channel=-1,slot=-1,length;
        static int Packed(int bytes){return bytes+(bytes+6)/7;}
        static byte Value(byte[] b,int offset,int i){
            int pos=offset+i/7*8;
            return (byte)(b[pos+1+i%7]|((b[pos]>>(i%7)&1)<<7));
        }
        internal bool Accept(byte[] b){
            if(b.Length<11 || b[0]!=240 || b[1]!=66 || b[2]<48 || b[2]>63 || b[3]!=0 || b[4]!=1 ||
                b[5]!=45 || b[b.Length-1]!=247)return false;
            for(int i=6;i<b.Length-1;i++)if(b[i]>127)return false;
            if(length>0)return b[6]==0x4f && b[2]==channel && b[7]+128*b[8]==slot && b.Length==10+Packed(length);
            if(b[6]==0x4d){
                if(b[7]>=16 || b.Length!=9+Packed(7936))return false;
                for(int i=0;i<4;i++)if(Value(b,8,i)!="PTST"[i] || Value(b,8,7932+i)!="PTED"[i])return false;
                for(int i=0;i<10;i++)if(Value(b,8,128+768*i)>=200)return false;
                return true;
            }
            if(b[6]!=0x4e || b[7]+128*b[8]>=200 || b.Length!=47)return false;
            int frames=0;
            for(int i=27;i>=24;i--)frames=(frames<<8)|Value(b,9,i);
            if(frames<0 || frames>4194304)return false;
            channel=b[2];slot=b[7]+128*b[8];length=frames*2;
            return true;
        }
        internal void Reply(byte[] request,byte[] reply){
            if(request[6]!=0x4e || reply.Length!=8 || reply[6]!=0x23 || reply[7]!=247){length=0;return;}
            for(int i=0;i<6;i++)if(request[i]!=reply[i])length=0;
        }
        internal bool NeedsData {get{return length!=0;}}
    }
    readonly WriteFilter filter=new WriteFilter();
    // Osobny wynik potoku dla wysłanego zapytania bez kompletnej odpowiedzi.
    // Liczba odebranych bajtów odróżnia ciszę od urwanej ramki.
    internal sealed class ReplyTimeout:TimeoutException {
        internal readonly int Received;
        internal ReplyTimeout(int received){Received=received;}
    }
    byte[] Query(byte[] request,int timeout,bool write){
        if(timeout<1 || timeout>800000 || !(write?filter.Accept(request):!filter.NeedsData && Allowed(request)))
            throw new InvalidDataException("Niedozwolone polecenie.");
        bool identify=request.Length==6;
        if(identify)Stage("Identyfikacja / zapytanie");
        var timer=Stopwatch.StartNew();
        var tx=Header(request.Length);
        Marshal.Copy(request,0,IntPtr.Add(tx,H),request.Length);
        Check(midiOutPrepareHeader(output,tx,H));
        Check(midiOutLongMsg(output,tx,H));
        while(!Done(tx)){
            if(timer.ElapsedMilliseconds>(write?timeout:2000))throw new IOException("Timeout przy wysyłaniu zapytania.");
            Thread.Sleep(1);
        }
        Check(midiOutUnprepareHeader(output,tx,H));Marshal.FreeHGlobal(tx);
        if(identify)Stage("Identyfikacja / wysłano");
        var result=new MemoryStream();var chunk=new byte[N];
        while(timer.ElapsedMilliseconds<timeout){
            IntPtr p=buffers[head];
            if(!Done(p)){Thread.Sleep(1);continue;}
            int n=Marshal.ReadInt32(p,8);
            if(n<=0 || n>N)throw new IOException("Przerwany odbiór MIDI.");
            Marshal.Copy(IntPtr.Add(p,H),chunk,0,n);
            Marshal.WriteInt32(p,8,0);Check(midiInAddBuffer(input,p,H));head=(head+1)%buffers.Count;
            for(int i=0;i<n;i++){
                byte x=chunk[i];if(x>=248)continue;
                if((result.Length==0 && x!=240) || (result.Length!=0 && x>127 && x!=247) || result.Length>=10000000)
                    throw new InvalidDataException("Uszkodzona ramka MIDI.");
                result.WriteByte(x);
                if(x==247){
                    if(identify)Stage("Identyfikacja / odpowiedź");
                    var reply=result.ToArray();
                    if(write)filter.Reply(request,reply);
                    return reply;
                }
            }
        }
        Stage((identify?"Identyfikacja":"SysEx "+request[6].ToString("X2"))+" / timeout "+result.Length+" B");
        throw new ReplyTimeout((int)result.Length);
    }
    public void Dispose(){
        if(input!=IntPtr.Zero){
            Stage("Zwrot buforów IN");
            midiInReset(input);
            foreach(var p in buffers)if(midiInUnprepareHeader(input,p,H)==0)Marshal.FreeHGlobal(p);
            Stage("Zamykam MIDI IN");
            int rc=midiInClose(input);
            Stage("MIDI IN / wynik "+rc);
        }
        if(output!=IntPtr.Zero){
            Stage("Zamykam MIDI OUT");
            int rc=midiOutClose(output);
            Stage("MIDI OUT / wynik "+rc);
        }
        Stage("Koniec sesji");
    }
    internal static int Serve(BinaryReader read,BinaryWriter write,Func<byte[],int,bool,byte[]> query){
        bool retryIdentity=false;
        while(true){
            int len=read.ReadInt32();if(len==0)return 0;
            bool saving=len<0;
            if(saving)len=-len;
            if(len<6 || len>(saving?10000000:10))throw new InvalidDataException();
            int limit=read.ReadInt32();
            var packet=read.ReadBytes(len);
            if(packet.Length!=len)throw new EndOfStreamException();
            if(retryIdentity && (saving || len!=6 || !Allowed(packet)))throw new InvalidDataException("Wymagana identyfikacja.");
            try{
                var data=query(packet,limit,saving);
                retryIdentity=false;
                write.Write(data.Length);write.Write(data);write.Flush();
            }catch(ReplyTimeout e){
                write.Write(-3);write.Write(e.Received);write.Flush();
                // Po całkowitej ciszy pozwól jeszcze raz zapytać o model na tych samych portach.
                if(retryIdentity || saving || len!=6 || e.Received!=0)return 1;
                retryIdentity=true;
            }
        }
    }
    static int Main(string[] args){
        elapsed.Start();
        trace=args.Length==1 && args[0]=="--trace";
        if(trace)Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});
        var read=new BinaryReader(Console.OpenStandardInput());
        var write=new BinaryWriter(Console.OpenStandardOutput());
        var port=new PortHost();
        try{
            port.Open();write.Write(0);write.Flush();
            return Serve(read,write,port.Query);
        }catch(Exception e){
            try{write.Write(e is IOException?-1:-2);write.Write(e.Message);write.Flush();}catch(IOException){}
            return 1;
        }finally{port.Dispose();}
    }
}
