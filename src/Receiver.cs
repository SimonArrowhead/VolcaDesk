using System.Diagnostics;
namespace VolcaDesk;

sealed class PortBusyException():InvalidOperationException("VolcaPort nadal działa. Sprawdź USB i inne okna.");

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
    public Receiver(CancellationToken ct,IProgress<string>? trace=null){
        this.trace=trace;
        ct.ThrowIfCancellationRequested();
        worker=Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"VolcaPort.exe"),"--trace"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            RedirectStandardError=true,StandardErrorEncoding=System.Text.Encoding.UTF8
        })??throw new IOException("Nie uruchomiono modułu MIDI.");
        worker.ErrorDataReceived+=(_,e)=>{if(e.Data!=null)trace?.Report(e.Data);};
        worker.BeginErrorReadLine();
        send=new(worker.StandardInput.BaseStream);read=new(worker.StandardOutput.BaseStream);
        try{Exchange(null,5000,ct);}catch{Dispose();throw;}
    }
    public byte[] Query(byte[] request,int timeoutMs,CancellationToken cancel)=>Exchange(request,timeoutMs,cancel);
    public byte[] Write(byte[] data,int timeoutMs)=>Exchange(data,timeoutMs,CancellationToken.None,true);
    void Stop(){
        try{if(!worker.HasExited)worker.Kill();}
        catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    byte[] Exchange(byte[]? request,int ms,CancellationToken ct,bool write=false){
        ct.ThrowIfCancellationRequested();
        // Po anulowaniu daj modułowi czas na dokończenie pakietu SysEx.
        // Bez limitu duży sampel może blokować kolejną sesję przez kilka minut.
        using var limit=new CancellationTokenSource();
        limit.CancelAfter(ms+3500);
        using var stop=limit.Token.Register(Stop);
        using var grace=ct.Register(()=>limit.CancelAfter(3500));
        try{
            if(request!=null){send.Write(write?-request.Length:request.Length);send.Write(ms);send.Write(request);send.Flush();}
            int n=read.ReadInt32();
            if(n==-1)throw new IOException(read.ReadString());
            if(n==-2)throw new InvalidDataException(read.ReadString());
            Library.Check(request==null?n==0:n is >0 and <=10000000,"Niepoprawny rozmiar danych MIDI.");
            byte[] data=new byte[n];read.BaseStream.ReadExactly(data);return data;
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
        read.Dispose();worker.Dispose();
    }
}
