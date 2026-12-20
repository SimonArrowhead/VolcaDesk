using System.Diagnostics;
namespace VolcaDesk;

sealed class PortBusyException():InvalidOperationException("VolcaPort nadal działa. Sprawdź USB i inne okna.");

sealed class PortOpenTimeoutException():TimeoutException("Moduł MIDI przestał odpowiadać.");

sealed class MidiReplyTimeoutException(byte[] request,int received):TimeoutException(
    request.Length==6 && received==0?"Volca nie odpowiedziała na pytanie o model.":"Brak pełnej odpowiedzi Volki."){
    internal readonly int Received=received;
    internal readonly bool Identity=request.Length==6;
    internal readonly int Command=request.Length==6?0x50:request[6];
    internal readonly int Index=request.Length<=8?-1:request[6] is 0x1d or 0x4d?request[7]:request[7]+128*request[8];
}

sealed class Receiver:IWriter {
    readonly Process worker;
    readonly BinaryWriter send;
    readonly BinaryReader read;
    readonly IProgress<string>? trace;
    static bool Running(string name,int except=0){
        var existing=Process.GetProcessesByName(name);
        try{return existing.Any(p=>p.Id!=except);}
        finally{foreach(var p in existing)p.Dispose();}
    }
    internal static bool PreviousWorker(){
        if(!Running("VolcaPort"))return false;
        if(Running("VolcaDesk",Environment.ProcessId))throw new PortBusyException();
        return true;
    }
    // Tylko przy potwierdzonym restarcie huba. Przy otwieraniu kolejnej pary
    // MIDI nigdy nie pomijaj procesu, który Windows wciąż widzi po Kill().
    internal sealed class Opening {
        int id;
        long started;
        internal void Stopping(Process p){
            try{started=p.StartTime.Ticks;Volatile.Write(ref id,p.Id);}
            catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        }
        internal bool OnlyTerminating(){
            int expected=Volatile.Read(ref id);
            if(expected==0)return false;
            var workers=Process.GetProcessesByName("VolcaPort");
            try{
                return workers.Length==1 && workers[0].Id==expected && workers[0].StartTime.Ticks==started && workers[0].HasExited;
            }catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
            finally{foreach(var p in workers)p.Dispose();}
        }
    }
    public Receiver(CancellationToken ct,IProgress<string>? trace=null,Opening? opening=null){
        this.trace=trace;
        ct.ThrowIfCancellationRequested();
        worker=Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"VolcaPort.exe"),"--trace"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            RedirectStandardError=true,StandardErrorEncoding=System.Text.Encoding.UTF8
        })??throw new IOException("Nie uruchomiono modułu MIDI.");
        worker.ErrorDataReceived+=(_,e)=>{if(e.Data!=null)trace?.Report(e.Data);};
        worker.BeginErrorReadLine();
        send=new(worker.StandardInput.BaseStream);read=new(worker.StandardOutput.BaseStream);
        void StopOpening(){opening?.Stopping(worker);Stop();}
        try{AwaitOpening(()=>ReadReply(read,null),StopOpening,CloseStreams,TimeSpan.FromMilliseconds(8500),ct);}
        catch(Exception ex) when(ex is not (PortOpenTimeoutException or OperationCanceledException)){
            // Zwykła odpowiedź z błędem pozwala zamknąć porty w module.
            Dispose();throw;
        }
    }
    // WinMM może przetrzymać uchwyt potoku po Kill(). Czekamy tylko na gotowość
    // modułu, nigdy na zwolnienie uchwytu przez sterownik. Nie ma jeszcze SysEx.
    internal static void AwaitOpening(Action readReady,Action stop,Action cleanup,TimeSpan timeout,CancellationToken ct){
        var ready=Task.Run(readReady);
        try{
            ready.WaitAsync(timeout,ct).GetAwaiter().GetResult();
        }catch(Exception ex) when(ex is TimeoutException or OperationCanceledException){
            // Nie zamykaj czytnika z drugiego wątku w trakcie synchronicznego Read.
            stop();
            _=ready.ContinueWith(t=>{
                _=t.Exception;
                cleanup();
            },CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
            if(ex is TimeoutException)throw new PortOpenTimeoutException();
            throw;
        }
    }
    public byte[] Query(byte[] request,int timeoutMs,CancellationToken cancel)=>Exchange(request,timeoutMs,cancel);
    public byte[] Write(byte[] data,int timeoutMs)=>Exchange(data,timeoutMs,CancellationToken.None,true);
    void Stop(){
        try{if(!worker.HasExited)worker.Kill();}
        catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    internal static byte[] ReadReply(BinaryReader read,byte[]? request){
        int n=read.ReadInt32();
        if(n==-1)throw new IOException(read.ReadString());
        if(n==-2)throw new InvalidDataException(read.ReadString());
        if(n==-3 && request!=null)throw new MidiReplyTimeoutException(request,read.ReadInt32());
        Library.Check(request==null?n==0:n is >0 and <=10000000,"Niepoprawny rozmiar danych MIDI.");
        byte[] data=new byte[n];read.BaseStream.ReadExactly(data);return data;
    }
    byte[] Exchange(byte[] request,int ms,CancellationToken ct,bool write=false){
        ct.ThrowIfCancellationRequested();
        // Po anulowaniu daj modułowi czas na dokończenie pakietu SysEx.
        // Bez limitu duży sampel może blokować kolejną sesję przez kilka minut.
        using var limit=new CancellationTokenSource();
        limit.CancelAfter(ms+3500);
        using var stop=limit.Token.Register(Stop);
        using var grace=ct.Register(()=>limit.CancelAfter(3500));
        try{
            send.Write(write?-request.Length:request.Length);send.Write(ms);send.Write(request);send.Flush();
            return ReadReply(read,request);
        }catch(IOException) when(limit.IsCancellationRequested){
            ct.ThrowIfCancellationRequested();throw new TimeoutException("Moduł MIDI przestał odpowiadać.");
        }
    }
    public void Dispose(){
        try{send.Write(0);send.Flush();}catch(IOException){}
        // Po udanej identyfikacji samo midiInClose zajmowało do 5,01 s.
        if(!worker.WaitForExit(8000)){
            trace?.Report("Limit zamykania MIDI. Sprawdź USB.");
            Stop();
        }
        CloseStreams();
    }
    void CloseStreams(){
        read.Dispose();
        try{send.Dispose();}catch(IOException){}
        worker.Dispose();
    }
}
