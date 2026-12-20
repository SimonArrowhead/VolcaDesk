namespace VolcaDesk;

sealed partial class Desk {
    internal DeviceCapacity? MemoryAtDownload=>deviceCapacity;
}

static partial class Tests {
    static void CapacityTests(string? preview){
        byte[] request=[240,66,51,0,1,45,0x1b,247];
        for(int op=0;op<256;op++){
            request[6]=(byte)op;
            Library.Check(PortHost.Allowed(request)==(op==0x1b),"Filtr poleceń bez numeru slotu");
        }
        request[6]=0x1b;
        Library.Check(!PortHost.Allowed([..request[..^1],0,247]),"Nadmiarowy parametr dla 1B");
        byte[] answer=[240,66,51,0,1,45,0x4b,21,16,3,15,247];
        using var io=new Fixture{SpaceReply=req=>{
            Library.Check(req.SequenceEqual(request),"Zapytanie o wolną pamięć");
            return answer;
        }};
        Library.Check(Protocol.ReadSpace(io,3,default)==new SampleSectors(2069,1923),"Odczyt obu 14-bitowych liczników");
        foreach(byte[] invalid in new byte[][]{
            [240,66,51,0,1,45,0x24,247],answer[..^1],[..answer,247],[..answer[..7],0,0,0,0,247],
            [..answer[..7],17,0,18,0,247],[..answer[..7],0,16,128,0,247],
            [240,66,50,..answer[3..]],[..answer[..6],0x4d,..answer[7..]],[..answer[..^1],0]
        }){
            io.SpaceReply=_=>invalid;
            Library.Check(Protocol.ReadSpace(io,3,default)==null,"Przyjęto wadliwe liczniki sektorów");
        }
        var estimate=new DeviceCapacity(119,7628674,null);
        var full=new DeviceCapacity(119,7628674,new(2048,2048));
        var allSlots=new DeviceCapacity(200,62500,new(2048,16));
        string usage=$"{7.629m:0.000} / {8.125m:0.000} MB";
        Library.Check(estimate.Sectors==null && estimate.Caption==usage && estimate.Detail.Contains(usage) &&
            estimate.MeterLabel=="VOLCA AUDIO" && estimate.Fraction==7628674d/DiskClip.Limit,"Rozmiar pobranego audio");
        Library.Check(full.MeterLabel=="VOLCA 100%" && full.Caption==usage &&
            DeviceCapacity.Usage(1_000_000)==$"{1m:0.000} / {8.125m:0.000} MB","MB danych i osobny pomiar sektorów");
        Library.Check(full.Fraction==1 && allSlots.Fraction==16/2048d &&
            new DeviceCapacity(0,0,new(2048,0)).Fraction==0,"Zajętość z odczytu sektorów");
        Library.Check(DeviceCapacity.Excess(DiskClip.Limit+2)==$"Ponad limit o {0.000002m} MB" &&
            DeviceCapacity.Excess(DiskClip.Limit+62500,true)==$"Limit +{0.063m} MB","Przekroczenie limitu w MB");

        using(var session=new MidiSession()){
            io.SpaceReply=_=>throw new IOException("Zamknięty port przy 1B");
            var bank=session.Receive(()=>io,_=>{},default);
            Library.Check(bank.Used==5 && bank.Patterns.Count==16 && !session.IsOpen && session.Space==null,
                "Utrata pełnego banku przy błędzie modułu MIDI");
            using var cancel=new CancellationTokenSource();
            io.SpaceReply=_=>{cancel.Cancel();return answer;};
            try{session.Receive(()=>io,_=>{},cancel.Token);throw new Exception("Pominięto anulowanie");}
            catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
        }

        var port=new Fixture();
        int opened=0,restarts=0;
        using var form=new Desk{
            OpenPort=_=>{opened++;return port;},ProbeUsb=(_,_)=>null,
            RestartDevice=_=>{restarts++;return Task.FromResult(0);}
        };
        form.Show();Application.DoEvents();
        void Receive(){
            var task=form.Transfer(true);
            Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            Library.Check(form.Status=="POBRANO" && form.CanSave && form.PendingBank!.Patterns.Count==16 &&
                !form.Recovering && restarts==0 && opened==1,"Odbiór banku mimo braku informacji o miejscu");
        }
        port.SpaceReply=req=>{
            Library.Check(port.patterns==16 && req.SequenceEqual(request),"Moment odczytu i kanał pamięci");
            return [240,66,51,0,1,45,0x4b,0,16,0,15,247];
        };
        Receive();
        Library.Check(form.MemoryAtDownload is { Fraction:0.9375 },"Wskazanie na ekranie");
        foreach(var theme in Enum.GetValues<Appearance>()){
            form.Workspace.PickTheme(theme);
            using var bmp=new Bitmap(form.Width,form.Height);
            form.DrawToBitmap(bmp,form.ClientRectangle);
            form.Workspace.CheckCounts(bmp);
            if(preview!=null)bmp.Save(Path.ChangeExtension(preview,"memory-"+theme+".png"));
        }
        form.MarkSaved();
        port.SpaceReply=_=>[240,66,51,0,1,45,0x24,247];
        Receive();
        Library.Check(form.MemoryAtDownload?.Sectors==null && form.CanRelease,"Stary pomiar po odpowiedzi BUSY");
        form.MarkSaved();
        port.SpaceReply=_=>throw new TimeoutException("Brak odpowiedzi 4B");
        Receive();
        Library.Check(form.MemoryAtDownload is {Sectors:null} && !form.CanRelease && port.memoryReads==3,
            "Timeout po kompletnym pobraniu");
        form.MarkSaved();
        using var unplug=new ManualResetEventSlim();
        port=new Fixture{SpaceReply=_=>{
            if(!unplug.Wait(4000))throw new Exception("Brak symulacji odłączenia");
            return [];
        }};
        var previous=form.PendingBank;
        var read=form.Transfer(true);
        Until(()=>form.Status==MidiSession.ReadingSpace || read.IsCompleted);
        form.UnplugIdle();unplug.Set();
        Until(()=>read.IsCompleted && form.ReleaseComplete);
        read.GetAwaiter().GetResult();
        Library.Check(form.Status=="POBRANO" && form.CanSave && form.PendingBank!=previous && port.closed==1 &&
            form.MemoryAtDownload?.Sectors==null && restarts==0,"Odłączenie USB po ostatnim patternie utraciło bank");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK sample space, filters, bank overflow, snapshots, fallback and timeouts");
    }
}
