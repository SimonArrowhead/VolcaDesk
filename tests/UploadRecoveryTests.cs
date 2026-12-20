namespace VolcaDesk;

static partial class Tests {
    static void UploadRecoveryTests(){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-retry-");
        try{
            string path=Path.Combine(dir.FullName,"Beat.vlcspllib");
            var library=Library.Empty();
            library.Slots[157]=new Slot("Local",65535,16384,new byte[4500]);
            library.Patterns[0][Library.PartOffset(0)]=157;
            library.Patterns[0][Library.PartOffset(0)+2]=1;
            library.Save(path);
            const string hubId=@"USB\VID_0001&PID_1234\HUB";
            var device=new UsbNode(@"USB\VID_0944&PID_0147\VOLCA",hubId,2,10,0,true);
            var key=new UsbNode(@"USB\VID_0002&PID_1234\KEY",hubId,1,7,0,true);
            foreach(string mode in new[]{"cancel","retry","reset","changed","repeat","solo","active","busy","after-write","decline","timeout"}){
                UsbPeer peer=new(device,"Volca");
                UsbView current=new(device,new(hubId,PortPower.Shared,mode=="solo"?[peer]:[peer,new(key,"Klawiatura")]));
                int opens=0,restarts=0,hubs=0,confirmations=0,notices=0;
                bool blocked=false;
                using var io=new Fixture();
                io.source.Patterns[0]=Library.BlankPattern();
                var wire=new RecordingVolca(io);
                if(mode=="after-write")wire.OnWritten=()=>throw new TimeoutException("Test po zapisie");
                using var form=new Desk{
                    ProbeUsb=(_,_)=>current,
                    ReadMidiClients=_=>{var clients=new HubUsage();clients.Add(key.Id,"reaper.exe",true);return clients;},
                    ReadAudioClients=_=>new(),
                    PreviousWorker=()=>blocked,
                    RestartDevice=id=>{Library.Check(id==hubId && hubs==1,"Restart bez potwierdzenia");restarts++;return Task.FromResult(0);},
                    CheckIntervalMs=1,CheckCount=3,
                    OpenPort=_=>{
                        opens++;
                        if(mode=="timeout" && opens==1)throw new TimeoutException("Test MIDI");
                        if(mode=="active")blocked=true;
                        if(mode!="after-write" && (opens==1 || mode=="repeat"))throw new PortOpenTimeoutException();
                        return wire;
                    }
                };
                void Wait(Task task){Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
                form.ShowPrompt=p=>{
                    if(p.Heading=="Otworzyć bibliotekę?")return p.Buttons.Single(b=>b.Text=="Otwórz");
                    if(p.Heading=="Nie rozpoczęto wysyłki" && p.Buttons.Count==2){
                        notices++;
                        return mode=="timeout"?p.Buttons.Single(b=>b.Text=="Spróbuj ponownie"):p.Cancel;
                    }
                    if(p.Buttons.Count==1){notices++;return p.Cancel;}
                    if(p.Heading=="Rozłączyć także inne urządzenia USB?"){
                        hubs++;
                        Library.Check(p.Text.Contains("reaper.exe") && p.Text.Contains("Klawiatura") &&
                            p.Text.Contains("Zapis na Volce nie rozpoczął się.") && !p.Text.Contains("odbiór") &&
                            form.ConnectionStatus=="USB OK • BŁĄD MIDI" && form.CopyPath==path && !form.CanSend() &&
                            wire.Messages.Count==0 && restarts==0,"Niewłaściwe pytanie o hub przy wysyłce");
                        if(mode=="changed")current=current with{Device=device with{Arrival=99}};
                        return mode switch{"cancel"=>p.Cancel,"reset" or "changed" or "active"=>p.Buttons[1],_=>p.Buttons[0]};
                    }
                    confirmations++;
                    Library.Check(wire.Messages.Count==0 && p.DefaultButton==p.Cancel,"Zapis przed potwierdzeniem");
                    if(confirmations==2 && mode=="decline")return p.Cancel;
                    if(confirmations==2)Library.Check(p.Rows.Count==1 && p.Rows[0].Pattern,"Zmieniony zakres po ponowieniu");
                    return p.Buttons.Single(b=>b.Text==(confirmations==1?"Wyślij patterny":"Wyślij do Volki"));
                };
                form.Show();Application.DoEvents();form.Observe(current);
                Wait(form.OpenBank(path));
                var original=form.PendingBank;
                blocked=mode=="busy";
                Wait(form.SendChanges());
                Library.Check(form.PendingBank==original && original!.SameContents(library) && form.CopyPath==path &&
                    form.CanSave && form.CanSend(false) && !form.InProgress && io.patterns<=2 &&
                    form.ReceiveLabel=="POBIERZ BIBLIOTEKĘ","Podmiana pliku lub wznowienie pobierania: "+mode);
                bool ok=mode is "retry" or "reset" or "timeout";
                Library.Check(hubs==(mode is "solo" or "busy" or "after-write" or "timeout"?0:1) && restarts==(mode=="reset"?1:0) &&
                    confirmations==(ok || mode is "repeat" or "decline"?2:1) && opens==(mode=="busy"?0:ok || mode=="repeat"?2:1) &&
                    notices==(mode is "after-write" or "repeat" or "solo" or "busy" or "timeout"?1:0) &&
                    form.CanSend(true)!=ok && wire.Messages.Count==(ok || mode=="after-write"?1:0),"Próba wysyłki: "+mode);
                if(ok)Library.Check(form.ConnectionStatus=="VOLCA PODŁĄCZONA" && wire.Messages[0]==(0x4d,0),"Wysłano niewłaściwy zakres");
                if(mode=="busy"){
                    Library.Check(form.CheckWorkerRelease() && form.ConnectionStatus=="USB OK • BŁĄD MIDI","Oczekiwanie na proces");
                    blocked=false;
                    Library.Check(!form.CheckWorkerRelease() && form.Detail.Contains("wysyłkę"),"Opis po zwolnieniu procesu");
                }
                form.Close();Until(()=>form.IsDisposed);
            }
            Console.WriteLine("OK upload MIDI stall from disk, shared hub, retry, scope, changed topology, pending worker, no automatic write or download");
            SlowSendRestart(path,device,key);
            ReopenWithOldWorker(path,device);
            ReplyTimeoutTests(path,device);
        }finally{dir.Delete(true);}
    }
    static void ReopenWithOldWorker(string path,UsbNode device){
        bool blocked=true;
        int confirmations=0;
        using var form=new Desk{
            ProbeUsb=(_,_)=>new(device,null),PreviousWorker=()=>blocked,
            RestartDevice=_=>throw new Exception("Nie zlecać restartu"),OpenPort=_=>throw new Exception("Nie otwierać MIDI"),
            ShowPrompt=p=>{
                if(p.Heading=="Otworzyć bibliotekę?")return p.Buttons.Single(b=>b.Text=="Otwórz");
                confirmations++;
                Library.Check(!blocked && p.Heading=="Co zapisać w Volce?","Przedwczesne potwierdzenie po starcie");
                return p.Cancel;
            }
        };
        form.Show();Application.DoEvents();
        var open=form.OpenBank(path);Until(()=>open.IsCompleted);open.GetAwaiter().GetResult();
        Library.Check(form.Workspace.Samples.SendEnabled && form.SendStatus=="WINDOWS ZWALNIA MIDI" &&
            form.SendCaption=="Ponów wysyłkę","Nie wykryto starego modułu po otwarciu biblioteki");
        var attempt=form.SendChanges();
        Library.Check(form.WaitingToSend && confirmations==0,"Próba przy starym module");
        blocked=false;
        Until(()=>attempt.IsCompleted);attempt.GetAwaiter().GetResult();
        Library.Check(confirmations==1 && form.CanSend() && form.CopyPath==path,"Ponowienie po otwarciu biblioteki");
        form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK leftover MIDI worker on reopening a file, wait for release before prompting");
    }
    static void SlowSendRestart(string path,UsbNode device,UsbNode key){
        void Wait(Task task){Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
        foreach(var mode in new[]{"idle","cancel","escape","decline","retry","failure","timeout","replace","missing","pattern"}){
            var late=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            UsbView current=new(device,new(device.Parent,PortPower.Shared,[new(device,"Volca"),new(key,"Key")]));
            using var io=new Fixture();
            io.source.Patterns[0]=Library.BlankPattern();
            var wire=new RecordingVolca(io);
            int opens=0,restarts=0,confirmations=0;
            bool blocked=false;
            using var form=new Desk{
                ProbeUsb=(_,_)=>current,ReadMidiClients=_=>new(),ReadAudioClients=_=>new(),
                PreviousWorker=()=>blocked,RestartLimitMs=30,SendWaitLimitMs=mode=="timeout"?75:30000,
                RestartDevice=id=>{restarts++;blocked=true;return late.Task;},
                OpenPort=_=>++opens==1?throw new PortOpenTimeoutException():wire
            };
            form.ShowPrompt=p=>{
                if(p.Heading=="Otworzyć bibliotekę?")return p.Buttons.Single(b=>b.Text=="Otwórz");
                if(p.Heading=="Rozłączyć także inne urządzenia USB?")return p.Buttons[1];
                confirmations++;
                Library.Check(p.DefaultButton==p.Cancel && wire.Messages.Count==0 && !blocked,"Zapis podczas restartu");
                if(confirmations==2 && mode=="decline")return p.Cancel;
                if(mode=="pattern")Library.Check(p.Rows.Count==1 && p.Rows[0].Pattern,"Zmieniony zakres patternu");
                return p.Buttons.Single(b=>b.Text==(mode=="pattern"?"Wyślij do Volki":"Wyślij sample"));
            };
            form.Show();Application.DoEvents();form.Observe(current);
            Wait(form.OpenBank(path));
            var bank=form.PendingBank;
            bool? scope=mode=="pattern"?true:null;
            Wait(form.SendChanges(scope));
            var samples=form.Workspace.Samples;
            samples.ShowSlot(157);
            Library.Check(!form.InProgress && samples.SendEnabled && !form.CanSend() &&
                form.SendStatus=="TRWA RESTART USB" && form.SendCaption=="Ponów wysyłkę" &&
                form.ConnectionStatus=="TRWA RESTART USB" && form.Changes.Any,"Niedostępne ponowienie po wyborze sampla");
            int paints=0;
            samples.Invalidated+=(_,_)=>paints++;
            var retry=mode=="idle"?Task.CompletedTask:form.SendChanges(scope);
            if(mode!="idle")Library.Check(form.WaitingToSend && form.SendCaption=="Anuluj czekanie" && form.SendWaitSeconds is >0 and <=30 &&
                samples.SendEnabled && !form.InProgress && form.CanSave,"Brak możliwości przerwania czekania");
            if(mode=="cancel")Wait(form.SendChanges());
            if(mode=="escape")form.Workspace.Patterns.Press(Keys.Escape);
            if(mode=="replace")Wait(form.OpenBank(path));
            if(mode is "cancel" or "escape" or "timeout")Wait(retry);
            if(mode=="missing")current=new(null,null);
            Library.Check(wire.Messages.Count==0 && opens==1 && confirmations==1,"Druga próba przed końcem restartu");
            paints=0;
            late.SetResult(mode=="failure"?5:0);
            Until(()=>paints>0 && form.ConnectionStatus!="TRWA RESTART USB");
            Library.Check(opens==1 && confirmations==1 && wire.Messages.Count==0,"Zapis przed zamknięciem VolcaPort");
            blocked=false;
            form.CheckWorkerRelease();
            Wait(retry);
            bool sent=mode is "retry" or "pattern";
            // Wysyłka sampla sprawdza pojemność przez 200 nagłówków i czyta ponownie tylko zapisany slot.
            Library.Check(io.headers.Sum()==(mode=="retry"?201:0) && io.audio.Sum()==(mode=="retry"?2:0) &&
                io.patterns==(mode=="pattern"?2:0),"Niewłaściwe odczyty podczas ponowienia: "+mode);
            Library.Check(!form.WaitingToSend && restarts==1 && confirmations==(sent || mode=="decline"?2:1) &&
                opens==(sent?2:1) && form.CopyPath==path && (mode=="replace" || form.PendingBank==bank) &&
                samples.SendEnabled &&
                form.CanSend(false)==(mode!="retry") && form.CanSend(true)==(mode!="pattern"),"Ponowienie po restarcie USB: "+mode);
            Library.Check(mode=="retry"?wire.Messages.SequenceEqual([(0x4e,157),(0x4f,157)]):
                mode=="pattern"?wire.Messages.SequenceEqual([(0x4d,0)]):wire.Messages.Count==0,"Nieoczekiwany zapis: "+mode);
            form.Close();Until(()=>form.IsDisposed);
        }
        Console.WriteLine("OK late USB restart, loaded Library repaint, cancel, expiry, failure, missing device, replaced file, explicit sample and pattern retries");
    }
}
