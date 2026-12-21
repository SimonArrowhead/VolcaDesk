using System.IO.Compression;
using System.Xml.Linq;
using System.Text;
namespace VolcaDesk;

sealed class Fixture:IReceiver {
    public readonly Library source=new();
    public bool damaged,changedHeader,failIdentity;
    public int failAtSlot=-1;
    public readonly int[] headers=new int[200],audio=new int[200];
    public int patterns,identifications,closed,memoryReads;
    public Func<byte[],byte[]>? SpaceReply;
    public void Dispose()=>closed++;
    public Fixture(string? path=null){
        using var zip=path==null?null:ZipFile.OpenRead(path);
        byte[] Bytes(string name){
            var entry=zip?.GetEntry(name);
            if(entry==null)return [];
            using var s=entry.Open();var b=new byte[entry.Length];s.ReadExactly(b);return b;
        }
        for(int i=0;i<200;i++){
            if(zip==null){
                var data=i is 1 or 127 or 128 or 157 or 199?new byte[26344]:Array.Empty<byte>();
                new Random(i).NextBytes(data);
                source.Slots.Add(new("TEST "+i,65535,16384,data));
            }else{
                string prefix=$"Smpl_{i:000}.smpl_";
                var meta=XElement.Parse(Encoding.UTF8.GetString(Bytes(prefix+"info")));
                source.Slots.Add(new(meta.Element("Name")!.Value,(int)meta.Element("Level")!,(int)meta.Element("Speed")!,Bytes(prefix+"bin")));
            }
        }
        for(int i=0;i<16;i++){
            var p=zip==null?new byte[7936]:Bytes($"Prog_{i:000}.prog_bin");
            if(zip==null){"PTST"u8.CopyTo(p);"PTED"u8.CopyTo(p.AsSpan(7932));p[128]=(byte)i;}
            source.Patterns.Add(p);
        }
    }
    public byte[] Query(byte[] request,int ms,CancellationToken cancel){
        if(!PortHost.Allowed(request))throw new Exception("Unsafe request");
        if(request.Length==6){
            identifications++;
            if(failIdentity)throw new IOException("Utracono połączenie");
            return [240,66,80,1,3,request[4],45,1,8,0,1,0,0,0,247];
        }
        if(request.Length==8){
            memoryReads++;
            return SpaceReply?.Invoke(request)??[240,66,request[2],0,1,45,0x4b,0,16,32,0,247];
        }
        int i=request[7]+(request.Length==10?request[8]*128:0);
        var s=source.Slots[i];
        byte[] body;
        if(request[6]==29){patterns++;body=source.Patterns[i];}
        else if(request[6]==30){
            if(i==failAtSlot)throw new IOException("Przerwany odczyt.");
            headers[i]++;
            body=new byte[32];Encoding.ASCII.GetBytes(s.Name).Take(24).ToArray().CopyTo(body,0);
            if(changedHeader && i==157 && headers[i]==2)body[0]^=1;
            BitConverter.GetBytes(s.Pcm.Length/2).CopyTo(body,24);
            BitConverter.GetBytes((ushort)s.Level).CopyTo(body,28);BitConverter.GetBytes((ushort)s.Speed).CopyTo(body,30);
        }else{
            body=s.Pcm.ToArray();
            audio[i]++;
            if(damaged && i==157 && audio[i]==2)body[24]^=8;
        }
        var packet=request[..^1].ToList();packet[6]+=48;
        for(int k=0;k<body.Length;k+=7){
            int pos=packet.Count;packet.Add(0);
            for(int j=0;j<7 && j+k<body.Length;j++){
                byte b=body[j+k];packet[pos]|=(byte)((b>>7)<<j);packet.Add((byte)(b&127));
            }
        }
        packet.Add(247);return packet.ToArray();
    }
}

static partial class Tests {
    static void Until(Func<bool> done){
        var sw=System.Diagnostics.Stopwatch.StartNew();
        while(!done()){
            Application.DoEvents();Thread.Sleep(1);
            if(sw.ElapsedMilliseconds>5000)throw new TimeoutException("UI stuck");
        }
        Application.DoEvents();
    }
    static void SessionTests(string? preview){
        using(var session=new MidiSession()){
            var stale=new Fixture();
            var fresh=new Fixture();
            session.Receive(()=>stale,_=>{},default);
            stale.failIdentity=true;
            int retries=0;
            session.Receive(()=>{
                Library.Check(stale.closed==1,"Otwarcie przed zwolnieniem starej sesji");
                return fresh;
            },r=>{if(r.Operation.StartsWith("PONOWIENIE"))retries++;},default,1);
            Library.Check(retries==1 && fresh.identifications==1 && fresh.patterns==16,"Ponowienie po utracie identyfikacji");
        }
        using var form=new Desk();form.Show();Application.DoEvents();
        int opens=0;
        var first=new Fixture();
        form.OpenPort=_=>{opens++;return first;};
        void Read(){
            Library.Check(SynchronizationContext.Current is WindowsFormsSynchronizationContext,"Brak kontekstu okna w teście");
            var task=form.Transfer();Until(()=>task.IsCompleted);
            task.GetAwaiter().GetResult();
        }
        Read();
        var bank=form.PendingBank;
        Library.Check(form.CanRelease && form.CanSave && first.closed==0,"Zbyt wczesne zamknięcie portów");
        form.MarkSaved();
        first.source.Slots[157].Pcm[4]^=1;
        Read();
        Library.Check(opens==1 && first.identifications==2 && first.memoryReads==2 && first.patterns==32 && first.headers.All(n=>n==2)
            && first.audio[157]==2 && first.closed==0,"Dwa pobrania powinny korzystać z jednej pary portów");
        Library.Check(form.PendingBank!.Slots[157].Pcm[4]!=bank!.Slots[157].Pcm[4],"Odczytano stary bank");
        if(preview!=null){
            using var bmp=new Bitmap(form.Width,form.Height);
            form.DrawToBitmap(bmp,form.ClientRectangle);
            bmp.Save(Path.ChangeExtension(preview,"session.png"));
        }
        bank=form.PendingBank;form.MarkSaved();
        form.ReleaseByKey();
        Library.Check(first.closed==0 && form.CanRelease,"F3 bez opcji debug");
        var config=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try{
            File.WriteAllText(config,"""{"debug":{"enableMidiReleaseShortcut":true}}""");
            form.SettingsPath=config;form.ReleaseByKey();
            Until(()=>first.closed==1 && form.ReleaseComplete);
        }finally{form.SettingsPath=null;File.Delete(config);}
        Library.Check(!form.CanRelease && form.CanSave && form.PendingBank==bank,"F3 zmienił bank");
        var replacement=new Fixture();
        form.OpenPort=_=>{opens++;return replacement;};
        Read();
        Library.Check(opens==2 && form.CanRelease && replacement.identifications==1,"Otwarcie po F3");
        form.MarkSaved();bank=form.PendingBank;
        replacement.failAtSlot=100;
        Read();
        Library.Check(opens==2 && replacement.closed==1 && !form.CanRelease && form.PendingBank==bank &&
            form.TransferStep==100,$"Błąd po identyfikacji. Otwarcia {opens}, zamknięcia {replacement.closed}, status {form.Status}, krok {form.TransferStep}, bank zachowany {form.PendingBank==bank}");
        var unplugged=new Fixture();
        form.OpenPort=_=>unplugged;
        Read();form.MarkSaved();bank=form.PendingBank;
        form.UnplugIdle();Until(()=>form.ReleaseComplete);
        Library.Check(!form.CanRelease && unplugged.closed==1 && form.PendingBank==bank,"Odłączenie podczas bezczynności");
        var last=new Fixture();
        form.OpenPort=_=>last;
        Read();form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Library.Check(last.closed==1,"Zamykanie okna nie zwolniło portów");
        Console.WriteLine("OK shared port, fresh data and identity, F3, reopen, failed transfer, idle USB loss and window close");
    }
    static void StalledHandshake(){
        foreach(bool cancel in new[]{false,true}){
            using var pipe=new ManualResetEventSlim();
            using var entered=new ManualResetEventSlim();
            using var cleaned=new ManualResetEventSlim();
            using var cts=new CancellationTokenSource();
            int kills=0;
            var open=Task.Run(()=>{
                try{
                    Receiver.AwaitOpening(()=>{
                        entered.Set();pipe.Wait(5000);
                        throw new EndOfStreamException("Delayed EOF");
                    },()=>Interlocked.Increment(ref kills),cleaned.Set,
                    TimeSpan.FromMilliseconds(cancel?5000:200),cts.Token);
                    return "unexpected success";
                }catch(PortOpenTimeoutException){return "timeout";}
                catch(OperationCanceledException){return "cancel";}
            });
            try{
                Library.Check(entered.Wait(2000),"Brak symulacji oczekiwania na WinMM");
                if(cancel)cts.Cancel();
                Library.Check(open.Wait(1800) && open.Result==(cancel?"cancel":"timeout") &&
                    kills==1 && !cleaned.IsSet,"Blokada mimo limitu lub przedwczesne zamknięcie potoku");
            }finally{pipe.Set();}
            Library.Check(cleaned.Wait(2000) && kills==1,"Sprzątanie po spóźnionym zamknięciu potoku");
        }
        Receiver.AwaitOpening(()=>{},()=>throw new Exception("Stop po sukcesie"),
            ()=>throw new Exception("Utrata sesji"),TimeSpan.FromSeconds(2),default);
        Console.WriteLine("OK bounded startup, cancel and timeout, one targeted stop, delayed pipe EOF, normal handshake");
    }
    static void PortListTests(string? preview){
        StalledHandshake();
        var usb=new UsbView(new UsbNode(@"USB\VID_0944&PID_0147\TEST","HUB",2,1,0,true),null);
        using var form=new Desk{ProbeUsb=(_,_)=>usb};
        form.Observe(usb);
        form.Show();Application.DoEvents();
        using var entered=new ManualResetEventSlim();
        using var release=new ManualResetEventSlim();
        int opens=0;
        var good=new Fixture();
        form.OpenPort=_=>{
            if(++opens>1)return good;
            entered.Set();
            release.Wait(4000);
            throw new TimeoutException("WinMM");
        };
        form.ConnectLimitMs=40;
        var read=form.Transfer();Until(()=>entered.IsSet);
        form.PortStage("3 ms  Liczę wejścia MIDI");
        Until(()=>{form.CheckDeadline();return form.Status=="CZEKAM NA WINDOWS";});
        Library.Check(opens==1 && form.Busy && form.TransferStep==0,"Drugie otwarcie podczas blokady");
        if(preview!=null){
            using var bmp=new Bitmap(form.Width,form.Height);
            form.DrawToBitmap(bmp,form.ClientRectangle);
            bmp.Save(Path.ChangeExtension(preview,"waiting.png"));
        }
        form.ConnectLimitMs=12000;
        release.Set();Until(()=>read.IsCompleted);
        Library.Check(opens==2 && good.identifications==1 && good.patterns==16 && form.CanSave &&
            form.TransferStep==216,"Brak wznowienia po zwolnieniu wejścia MIDI");
        var saved=form.PendingBank;
        form.MarkSaved();
        var disconnect=form.ReleaseMidi();Until(()=>disconnect.IsCompleted);
        foreach(var exit in new[]{"timeout","escape","names"}){
            entered.Reset();
            form.OpenPort=ct=>{entered.Set();ct.WaitHandle.WaitOne(4000);throw new IOException("WinMM");};
            form.ConnectLimitMs=40;
            form.RecoveryLimitMs=exit=="escape"?30000:60;
            var task=form.Transfer();Until(()=>entered.IsSet);
            form.PortStage("2 ms  Liczę wyjścia MIDI");
            if(exit=="names")form.PortStage("3 ms  Sprawdzam nazwy wyjść");
            Until(()=>{form.CheckDeadline();return !form.Busy || form.Status=="CZEKAM NA WINDOWS";});
            Library.Check(form.Busy==(exit!="names"),"Nieprawidłowy etap wyszukiwania MIDI");
            if(exit=="escape")form.Press(Keys.Escape);
            Until(()=>{form.CheckDeadline();return task.IsCompleted;});
            Library.Check(form.Status==(exit=="escape"?"ANULOWANO":"TIMEOUT MIDI") &&
                form.Detail.Contains("listy wyjść MIDI")==(exit=="timeout") &&
                form.ConnectionStatus==(exit=="escape"?"VOLCA PODŁĄCZONA":"USB OK • BŁĄD MIDI") &&
                form.PendingBank==saved && form.CanSave && form.TransferStep==0,"Utrata poprzedniego banku lub błędna diagnoza MIDI");
        }
        bool occupied=true;
        form.PreviousWorker=()=>occupied;
        form.OpenPort=_=>{opens++;return new Fixture();};
        form.ConnectLimitMs=12000;
        form.RecoveryLimitMs=50;
        var blocked=form.Transfer();
        Until(()=>blocked.IsCompleted);
        Library.Check(opens==2 && form.Status=="PORT MIDI ZAJĘTY" && form.PendingBank==saved,"Otwarto port mimo starego procesu");
        form.RecoveryLimitMs=30000;
        for(int i=0;i<3;i++){
            Library.Check(form.Transfer().IsCompleted && !form.Busy && form.Status=="WINDOWS ZWALNIA MIDI" &&
                form.ReceiveLabel=="CZEKAM NA WINDOWS" && opens==2,"Ponowne otwarcie lub nowa kolejka podczas blokady");
        }
        form.WorkerWarningMs=0;
        Library.Check(form.CheckWorkerRelease() && form.Status=="MIDI ZABLOKOWANE" && form.Detail.Contains("USB Volki") &&
            form.ReceiveLabel=="SPRAWDŹ MIDI" && opens==2 && !form.InProgress,"Ciągłe czekanie mimo trwałej blokady MIDI");
        occupied=false;
        Library.Check(!form.CheckWorkerRelease() && form.Status=="MOŻNA PONOWIĆ" &&
            form.ReceiveLabel=="SPRÓBUJ PONOWNIE" && opens==2 && form.PendingBank==saved,"Brak odświeżenia po zamknięciu modułu");
        var resume=form.Transfer();
        Until(()=>resume.IsCompleted);
        Library.Check(opens==3 && form.TransferStep==216 && form.CanSave,"Brak wznowienia po zamknięciu starego procesu");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK WinMM list stall, automatic retry after release, old process, persistent stall, Esc, stage change and previous bank");
    }

    static void CancelTests(string? preview){
        using var form=new Desk();form.Show();Application.DoEvents();
        using var gate=new ManualResetEventSlim();
        using var started=new ManualResetEventSlim();
        form.OpenPort=_=>{started.Set();gate.Wait(4000);throw new IOException("late");};
        var old=form.Transfer();Until(()=>started.IsSet);
        form.Transfer().GetAwaiter().GetResult();
        Library.Check(!form.Busy && !form.CanSave && form.Status=="ANULOWANO","Cancel during open");
        using var reopened=new ManualResetEventSlim();
        form.OpenPort=_=>{reopened.Set();throw new IOException("Timeout");};
        var retry=form.Transfer();
        Until(()=>reopened.IsSet || form.Status=="ZWALNIANIE MIDI");
        Library.Check(!reopened.IsSet,"Nowa sesja otworzyła port przed zakończeniem poprzedniej.");
        gate.Set();Until(()=>old.IsCompleted && form.Status.StartsWith("PONOWIENIE"));
        Library.Check(form.Busy,"Late completion");
        form.CancelTransfer();Until(()=>retry.IsCompleted);
        Library.Check(!form.Busy,"Cancel retry");
        form.ConnectLimitMs=20;
        form.OpenPort=_=>{Thread.Sleep(250);throw new IOException("late");};
        var stalled=form.Transfer();
        Until(()=>{form.CheckDeadline();return !form.Busy;});
        Library.Check(!form.Busy && form.Status=="TIMEOUT MIDI","Independent watchdog");
        form.ConnectLimitMs=12000;
        Console.WriteLine("OK independent timeout");
        form.OpenPort=_=>new Fixture();
        var next=form.Transfer();Until(()=>next.IsCompleted && stalled.IsCompleted);
        Library.Check(form.CanSave && form.Status=="POBRANO","Download after cancel");
        form.MarkSaved();
        var saved=form.PendingBank;
        var closeFirst=form.ReleaseMidi();Until(()=>closeFirst.IsCompleted);
        using var closing=new ManualResetEventSlim();
        using var release=new ManualResetEventSlim();
        form.OpenPort=_=>new SlowFixture(()=>{closing.Set();release.Wait(4000);});
        var unplug=form.Transfer();Until(()=>form.Status.StartsWith("SLOT"));
        form.CancelTransfer(true);Until(()=>closing.IsSet);
        Library.Check(form.Status=="BRAK USB" && form.CanSave,"Utrata USB");
        reopened.Reset();
        form.OpenPort=_=>{reopened.Set();return new Fixture();};
        var waiting=form.Transfer();
        Until(()=>reopened.IsSet || form.Status=="ZWALNIANIE MIDI");
        form.CancelTransfer();Until(()=>waiting.IsCompleted);
        form.ConnectLimitMs=20;
        var blocked=form.Transfer();
        Until(()=>{form.CheckDeadline();return blocked.IsCompleted;});
        Library.Check(form.Status=="PORT MIDI ZAJĘTY" && !reopened.IsSet && form.PendingBank==saved,"Timeout poprzedniej sesji");
        Library.Check(form.TransferStep==0 && form.CanSave,"Timeout sesji wyświetla postęp starego banku.");
        form.CheckPreviousBankView();
        if(preview!=null){
            using var bmp=new Bitmap(form.Width,form.Height);
            form.DrawToBitmap(bmp,form.ClientRectangle);
            bmp.Save(Path.ChangeExtension(preview,"timeout.png"));
        }
        form.ConnectLimitMs=12000;
        Console.WriteLine("OK blocked session timeout, no new port, bank retained");
        release.Set();Until(()=>unplug.IsCompleted);
        Library.Check(!reopened.IsSet && form.CanSave && form.PendingBank==saved,"Anulowanie w kolejce");
        Console.WriteLine("OK USB loss, exclusive session, cancel while waiting, bank retained");
        form.OpenPort=_=>new SlowFixture();
        var read=form.Transfer();Until(()=>form.Status.StartsWith("SLOT"));
        form.CancelTransfer();Until(()=>read.IsCompleted);
        Library.Check(form.CanSave && !form.Busy && form.Status=="ANULOWANO","Cancel and retain");
        Library.Check(form.TransferStep==0 && form.PendingBank==saved,"Postęp po anulowaniu");
        form.OpenPort=_=>new Fixture{failAtSlot=100};
        var partial=form.Transfer();Until(()=>partial.IsCompleted);
        Library.Check(form.Status=="BŁĄD ODBIORU" && form.TransferStep==100 && form.PendingBank==saved,"Błąd w połowie pobierania");
        form.OpenPort=_=>throw new InvalidOperationException("Blokada MIDI");
        var failed=form.Transfer();Until(()=>failed.IsCompleted);
        Library.Check(form.TransferStep==0 && form.Detail=="Blokada MIDI" && form.CanSave,"Błąd przed transferem");
        form.OpenPort=_=>throw new PortBusyException();
        var occupied=form.Transfer();Until(()=>occupied.IsCompleted);
        Library.Check(form.TransferStep==0 && form.Status=="PORT MIDI ZAJĘTY" && form.PendingBank==saved,"Zajęty moduł");
        form.Workspace.CheckPortMessage(preview);
        form.OpenPort=_=>new Fixture();
        var recovered=form.Transfer();Until(()=>recovered.IsCompleted);
        Library.Check(form.Status=="POBRANO" && form.TransferStep==216 && form.PendingBank!=saved,"Pełny odbiór po błędzie");
        form.MarkSaved();
        Console.WriteLine("OK progress 0/216 before opening, 100/216 on partial error, 216/216 only on success");
        form.Close();
        Until(()=>form.IsDisposed);
        Console.WriteLine("OK UI cancel on open/retry/slot, old session ignored, retained bank, no automatic save dialog");
    }
    sealed class SlowFixture(Action? onClose=null):IReceiver {
        readonly Fixture source=new();
        public byte[] Query(byte[] request,int timeout,CancellationToken cancel){
            if(request.Length>6)cancel.WaitHandle.WaitOne(1200);
            cancel.ThrowIfCancellationRequested();
            return source.Query(request,timeout,cancel);
        }
        public void Dispose()=>onClose?.Invoke();
    }
    static void ExpectError(Action a){
        try{a();}catch(Exception e)when(e is InvalidDataException or IOException or OperationCanceledException){
            Console.WriteLine("OK "+e.Message);return;
        }
        throw new Exception("Error expected");
    }
    static void ModeTests(){
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try{
            Library.Check(!Settings.ReadDebug(path).VerifySampleReads,"Brak konfiguracji");
            foreach(bool debug in new[]{false,true}){
                File.WriteAllText(path,debug?"""{"debug":{"verifySampleReads":true}}""":"""{"debug":{"verifySampleReads":false}}""");
                bool verify=Settings.ReadDebug(path).VerifySampleReads;
                Library.Check(verify==debug,"Tryb odczytu");
                var io=new Fixture();
                using var session=new MidiSession();
                int checks=0;
                var bank=session.Receive(()=>io,r=>{if(r.Operation.StartsWith("KONTROLA"))checks++;},default,verifySampleReads:verify);
                for(int i=0;i<200;i++){
                    var pcm=io.source.Slots[i].Pcm;
                    int count=pcm.Length==0?0:debug?2:1;
                    Library.Check(io.audio[i]==count && io.headers[i]==Math.Max(count,1),"Liczba odczytów "+i);
                    Library.Check(bank.Slots[i].Pcm.SequenceEqual(pcm),"PCM "+i);
                }
                Library.Check(io.patterns==16 && checks==(debug?bank.Used:0),"Postęp i patterny");
                Console.WriteLine($"OK debug={debug}, headers={io.headers.Sum()}, PCM={io.audio.Sum()}, patterns={io.patterns}, checks={checks}");
            }
            File.WriteAllText(path,"""{"debug":{"verifySampleReads":"false"}}""");
            ExpectError(()=>Settings.ReadDebug(path));
        }finally{File.Delete(path);}
        ExpectError(()=>Protocol.Download(new Fixture{damaged=true},_=>{},default,verifySampleReads:true));
        ExpectError(()=>Protocol.Download(new Fixture{changedHeader=true},_=>{},default,verifySampleReads:true));
    }
    [STAThread] static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        if(args is ["--test-open",var path]){ShellLibraryTest(path);return;}
        if(args is ["--check-github"]){
            var live=DeskRelease.Fetch(default).GetAwaiter().GetResult();
            Library.Check(live!=null && DeskRelease.Notes(live.Body,UiLanguage.English).Length>0,"GitHub Releases");
            Console.WriteLine("Latest GitHub release "+live!.Number+" / installed "+DeskRelease.Installed);
            return;
        }
        // Jak w programie, Progress<T> i kontynuacje muszą trafiać do pętli okna.
        using var context=new ApplicationContext();
        Exception? failed=null;
        void RunUiTests(object? sender,EventArgs e){
            Application.Idle-=RunUiTests;
            try{
                using(var start=new Desk{ProbeUsb=(_,_)=>null}){
                    start.Show();Application.DoEvents();
                    start.Workspace.CheckTaskbarReturn();
                    start.Close();
                }
                SlotFilterTests(args.FirstOrDefault());
                PromptTests(args.FirstOrDefault());
                UploadRecoveryTests();
                UpdateTests();
                OpenLibraryTests();
                PatternSelectionTests(args.FirstOrDefault());
                PatternDropTests(args.FirstOrDefault());
                MultiSelectionTests(args.FirstOrDefault());
                LanguageTests(args.FirstOrDefault());
                GuideTests(args.FirstOrDefault());
                StartLayoutTests(args.FirstOrDefault());
                PatternImportTests(args.FirstOrDefault());
                RenameTests(args.FirstOrDefault());
                DialogTests(args.FirstOrDefault());
                PatternEditorTests(args.FirstOrDefault());
                SharedResizeTests();
                LibraryUndoTests();
                if(args.Length>0)ReadmePreview(args[0]);
                UploadTests(args.FirstOrDefault());
                ExplorerTests(args.FirstOrDefault());
                SoundTests();
                CapacityTests(args.FirstOrDefault());
                EditorSaveTests(args.FirstOrDefault());
                WaveTests(args.FirstOrDefault());
                LayoutTests();
                PlayerWindowTests(args.FirstOrDefault());
                RecoveryTests(args.FirstOrDefault());
                CloseTests();
                CopyTests();
                BankConflictTests(args.FirstOrDefault());
                WindowTests(args.FirstOrDefault());
                SessionTests(args.FirstOrDefault());
                PortListTests(args.FirstOrDefault());
                CancelTests(args.FirstOrDefault());
                if(args.Length>0){
                    using var form=new Desk();form.Show();Application.DoEvents();
                    using var bmp=new Bitmap(form.Width,form.Height);
                    form.DrawToBitmap(bmp,form.ClientRectangle);bmp.Save(args[0]);form.Close();
                }
            }catch(Exception ex){failed=ex;}
            finally{context.ExitThread();}
        }
        Application.Idle+=RunUiTests;
        Application.Run(context);
        if(failed!=null)throw new Exception("Testy okna",failed);
        var sim=new Fixture();
        using var session=new MidiSession();
        int opened=0;
        var bank=session.Receive(()=>++opened<3?throw new IOException("Timeout"):sim,_=>{},default,1);
        Library.Check(opened==3 && bank.Used==5 && bank.Patterns.Count==16 && bank.Slots[157].Pcm.SequenceEqual(sim.source.Slots[157].Pcm),"Retry");
        Console.WriteLine("OK three attempts, 200 samples, 16 patterns");
        SaveTests.Run(bank);
        ModeTests();
        ExpectError(()=>Protocol.Download(sim,_=>{},new CancellationToken(true)));
        var req=Protocol.Request(3,30,157);var reply=sim.Query(req,1,default);
        ExpectError(()=>Protocol.Parse(req,reply[..^1],32,157));
        reply[7]++;ExpectError(()=>Protocol.Parse(req,reply,32,157));
        for(int op=0;op<256;op++){
            req[6]=(byte)op;Library.Check(PortHost.Allowed(req)==(op==30 || op==31),"Command filter");
        }
        Console.WriteLine("OK command filter");
        foreach(string? name in new string?[]{null}.Concat(args.Skip(1))){
            using var src=new Fixture(name);
            var result=Protocol.Download(src,_=>{},default);
            if(name!=null){
                RenderBank(result);
                var difference=result.Difference(name);
                Library.Check(difference==null,"Porównanie z plikiem odniesienia. "+difference);
            }
            var dst=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".vlcspllib");
            try{
                result.Save(dst);ExpectError(()=>result.Save(dst));
                Library.Check(result.Difference(dst)==null,"Rozpoznanie własnej kopii");
                using var restored=new Fixture(dst);
                for(int i=0;i<200;i++){
                    var a=src.source.Slots[i];var b=restored.source.Slots[i];
                    Library.Check(a.Pcm.SequenceEqual(b.Pcm),"PCM "+i);
                    if(a.Pcm.Length>0)Library.Check(a.Level==b.Level && a.Speed==b.Speed,"params "+i);
                }
                for(int i=0;i<16;i++)Library.Check(src.source.Patterns[i].SequenceEqual(restored.source.Patterns[i]),"pattern "+i);
                Console.WriteLine($"OK roundtrip {result.Used} samples, {result.Size} bytes, 16 patterns");
            }finally{if(File.Exists(dst))File.Delete(dst);}
        }
    }
}
sealed partial class Desk {
    // Starsze scenariusze sprawdzają polskie podpisy niezależnie od języka instalatora.
    internal Desk():this(UiLanguage.Polish){}
    internal void ReleaseByKey(){Message key=default;ProcessCmdKey(ref key,Keys.F3);}
    internal bool ReleaseComplete=>disconnect.IsCompleted;
    internal void UnplugIdle()=>UsbDisconnected();
    internal void CheckPreviousBankView(){
        Press(Keys.F5);
        Library.Check(PreviousBank && Workspace.Log.Visible && Workspace.Log.Latest.Contains(info.Detail),"Brak dziennika po błędzie");
        Workspace.Samples.Close();
        Message key=default;
        ProcessCmdKey(ref key,Keys.F2);
        Library.Check(Workspace.Samples.Visible && Workspace.Samples.Bank==pending && Workspace.Patterns.Bank==pending &&
            Workspace.Log.Visible,"Brak poprzedniego banku lub dziennika po F2");
    }
    internal int TransferStep=>info.Step;
    internal string Detail=>info.Detail;
    internal Library? PendingBank=>pending;
    internal void MarkSaved()=>currentCopy="test.vlcspllib";
}
