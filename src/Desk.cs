using System.Runtime.InteropServices;
namespace VolcaDesk;

sealed partial class Desk:DeckWindow {
    [STAThread] static void Main(string[] args){
        ApplicationConfiguration.Initialize();
        new DeskApplication(()=>new Desk(UiText.InstalledLanguage(AppContext.BaseDirectory)){
            LayoutPath=DeckLayout.DefaultPath,Copies={Folder=BankCopies.DefaultFolder},ReleaseSource=DeskRelease.Fetch
        }).Run(args);
    }
    readonly System.Windows.Forms.Timer timer=new(){Interval=1200};
    bool? usb;
    bool sawVolca,multipleVolcas;
    Report info=new(0,"GOTOWY","Podłącz Volkę przez USB.",0,0);
    Library? pending;
    DeviceCapacity? deviceCapacity;
    readonly BankCopies Copies=new();
    string? currentCopy;
    CancellationTokenSource? active;
    // Anulowanie odblokowuje okno wcześniej niż sterownik zwalnia port.
    readonly SemaphoreSlim midiGate=new(1,1);
    readonly MidiSession session=new();
    Task disconnect=Task.CompletedTask;
    bool error;
    bool Unsaved=>pending!=null && currentCopy==null;
    internal Func<PromptPage,PromptButton> ShowPrompt;
    internal Func<SaveFileDialog,DialogResult> PickFile;
    internal string? SettingsPath=null;
    internal string? LayoutPath;
    internal Func<CancellationToken,IReceiver>? OpenPort=null;
    internal Func<bool>? PreviousWorker=null;
    bool OldWorkerRunning()=>PreviousWorker?.Invoke() ?? (OpenPort==null && Receiver.PreviousWorker());
    internal bool Busy=>active!=null;
    internal bool InProgress=>Busy || Recovering;
    internal string ReceiveLabel=>Recovering?"PRZERWIJ NAPRAWĘ":Busy?"ANULUJ POBIERANIE":
        info.Operation=="WINDOWS ZWALNIA MIDI"?"CZEKAM NA WINDOWS":info.Operation==StuckMidi?"SPRAWDŹ MIDI":
        retryPending?"SPRÓBUJ PONOWNIE":"POBIERZ BIBLIOTEKĘ";
    internal bool CanSave=>pending!=null && !Busy && !Importing;
    internal bool CanRelease=>!Busy && midiGate.CurrentCount!=0 && session.IsOpen;
    bool PreviousBank=>CanSave && info.Step<216;
    internal int ConnectLimitMs=5500;
    internal int RecoveryLimitMs=2500;
    string? listing;
    bool recoveryUsed,waitingForWorker,uploadBlocked;
    Receiver.Opening openingAttempt=new();
    long workerWaitStart;
    internal int WorkerWarningMs=10000;
    const string StuckMidi="MIDI ZABLOKOWANE";
    // Przy zawieszeniu WinMM moduł może być na liście procesów jeszcze po Kill().
    // Nie powtarzaj otwierania ani restartu, dopóki Windows widzi poprzedni proces.
    internal bool CheckWorkerRelease(bool openingFile=false){
        // Po ponownym uruchomieniu okna sterownik może nadal trzymać proces ze starej sesji.
        // Przy otwarciu pliku sprawdzamy tylko listę procesów, bez otwierania portów.
        bool probe=openingFile && Changes.Any && !session.IsOpen && !RestartPending;
        if(InProgress || (!waitingForWorker && !probe))return false;
        if(RestartPending && uploadBlocked)return true;
        if(!probe && !uploadBlocked && info.Operation is not ("TIMEOUT MIDI" or "PORT MIDI ZAJĘTY" or "WINDOWS ZWALNIA MIDI" or StuckMidi)){
            waitingForWorker=false;
            return false;
        }
        bool running=midiGate.CurrentCount==0,other=false;
        try{running|=OldWorkerRunning();}
        catch(PortBusyException){running=other=true;}
        if(running){
            if(probe)uploadBlocked=waitingForWorker=true;
            if(info.Operation is not ("WINDOWS ZWALNIA MIDI" or StuckMidi)){
                workerWaitStart=Environment.TickCount64;
                Restore("WINDOWS ZWALNIA MIDI","Czekam na zakończenie VolcaPort.");
                Workspace.RefreshReceiveButtons();
            }else if(info.Operation!=StuckMidi && Environment.TickCount64-workerWaitStart>=WorkerWarningMs){
                Restore(StuckMidi,other?"Sprawdź inne okno VolcaDesk.":"Odłącz i podłącz USB Volki.");
                Workspace.RefreshReceiveButtons();
            }
            return true;
        }
        waitingForWorker=false;
        if(info.Operation is not ("PORT MIDI ZAJĘTY" or "WINDOWS ZWALNIA MIDI" or StuckMidi)){
            if(uploadBlocked)Workspace.Samples.Invalidate();
            return false;
        }
        error=false;
        Restore("MOŻNA PONOWIĆ",uploadBlocked?"Moduł zamknięty. Ponów wysyłkę.":"Moduł zamknięty. Ponów pobieranie.");
        Workspace.RefreshReceiveButtons();
        return false;
    }
    bool WaitingForWindows=>info.Operation=="CZEKAM NA WINDOWS";
    internal void PortStage(string message){
        // Po liczeniu moduł zgłasza sprawdzanie nazw, zanim spróbuje otworzyć port.
        listing=message.EndsWith(" ms  Liczę wejścia MIDI",StringComparison.Ordinal)?"wejść":
                message.EndsWith(" ms  Liczę wyjścia MIDI",StringComparison.Ordinal)?"wyjść":null;
    }
    long deadline;
    internal void CheckDeadline(){
        if(Sending || !Busy || Environment.TickCount64<deadline)return;
        // Poprzedni proces może czekać wewnątrz WinMM mimo żądania zakończenia.
        // Pozostaw ponowienie MidiSession, bez równoległego otwierania drugiej pary.
        if(!recoveryUsed && listing!=null && (info.Operation=="ŁĄCZENIE" || info.Operation.StartsWith("PONOWIENIE"))){
            recoveryUsed=true;
            deadline=Environment.TickCount64+RecoveryLimitMs;
            Restore("CZEKAM NA WINDOWS",$"Windows nie zwrócił jeszcze listy {listing} MIDI.");
            return;
        }
        var old=active!;
        active=null;error=true;
        bool blocked=info.Operation=="ZWALNIANIE MIDI" || (listing!=null && info.Step==0);
        waitingForWorker=blocked;
        if(blocked)Log("Windows nadal zajmuje MIDI. Pomijam restart USB. Sprawdź port i ponów próbę.");
        if(info.Operation=="ZWALNIANIE MIDI")
            Restore("PORT MIDI ZAJĘTY","Poprzednia sesja nadal zajmuje MIDI.");
        else if(listing!=null && info.Step==0)
            Restore("TIMEOUT MIDI",$"Windows nie zwrócił listy {listing} MIDI.");
        else Restore("TIMEOUT MIDI",info.Step==0?"Brak postępu. Sprawdź połączenie MIDI.":"Transfer zatrzymany. Sprawdź USB.");
        _=old.CancelAsync();
        retryPending=true;
        Workspace.RefreshReceiveButtons();
        if(!blocked && nextRecovery!=RecoveryStep.None)_=Recover(nextRecovery,transferDevice);
        else if(blocked && listing!=null && nextRecovery is RecoveryStep.Midi or RecoveryStep.Device)
            _=Recover(RecoveryStep.Stalled,transferDevice);
    }
    internal string Status=>info.Operation;
    internal const string VersionNumber="0.2.75";

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct WindowPos(nint Window,nint After,int X,int Y,int Width,int Height,uint Flags);

    protected override void WndProc(ref Message m){
        const int WM_ACTIVATEAPP=0x1c,WM_WINDOWPOSCHANGED=0x47;
        const uint SWP_NOZORDER=4;
        base.WndProc(ref m);
        const int WM_DEVICECHANGE=0x0219,DBT_DEVNODES_CHANGED=7,DBT_DEVICEARRIVAL=0x8000,DBT_DEVICEREMOVECOMPLETE=0x8004;
        if(m.Msg==WM_DEVICECHANGE && (int)m.WParam is DBT_DEVNODES_CHANGED or DBT_DEVICEARRIVAL or DBT_DEVICEREMOVECOMPLETE
            && timer is {Enabled:true})Scan(urgent:true);
        // Przy powrocie z paska ekranik bywa już aktywnym oknem wątku.
        // Sama zmiana jego kolejności nie wywołuje wtedy kolejnego Activated.
        if(m.Msg==WM_ACTIVATEAPP && m.WParam!=0 ||
            m.Msg==WM_WINDOWPOSCHANGED && ContainsFocus && m.LParam!=0 &&
            (Marshal.PtrToStructure<WindowPos>(m.LParam).Flags&SWP_NOZORDER)==0)
            Workspace?.QueueGroupRestore();
    }
    public Desk(UiLanguage startupLanguage):base(VersionNumber,82,556,226){
        ShowPrompt=page=>PromptDialog.Ask(this,Workspace,page);
        ShowConflict=dialog=>dialog.ShowDialog(this);
        PickFile=dialog=>dialog.ShowDialog(this);
        PickLibrary=dialog=>dialog.ShowDialog(this);
        Workspace=new(this);
        Workspace.ApplySettings(startupLanguage,Workspace.Theme,Audio.LoopPattern,Workspace.AutoEditor);
        clock.Tick+=(_,_)=>AudioTick();
        tempoPreview.Tick+=(_,_)=>{tempoPreview.Stop();Invalidate();};
        StartPosition=FormStartPosition.CenterScreen;
        Shown+=(_,_)=>{
            Workspace.RestoreLayout(LayoutPath);Scan();
            if(ReleaseSource!=null)_=CheckForUpdates();
        };
        Log("Uruchomiono odbiornik");
        timer.Tick+=(_,_)=>{
            CheckWorkerRelease();CheckDeadline();Scan();
            if(Busy && info.Step==0)Invalidate();
            if(WaitingToSend)Workspace.Samples.Invalidate();
        };
        timer.Start();
        FormClosing+=async (_,e)=>{
            // Drugie Close po zwolnieniu portu nie może ponownie pytać o tę samą kopię.
            if(!timer.Enabled){e.Cancel=!disconnect.IsCompleted;return;}
            if(e.Cancel)return;
            if(Sending){CancelTransfer();e.Cancel=true;return;}
            CancelTransfer();
            if(!LeaveFile(Close)){e.Cancel=true;return;}
            CancelOpen();
            CancelLibraryRead();
            if(Unsaved && !ConfirmClose()){e.Cancel=true;return;}
            importCancel?.Cancel();
            Workspace.SaveLayout(LayoutPath);
            StopAudio();
            timer.Stop();updatesStop.Cancel();Workspace.HidePanels();
            if(CanRelease || !disconnect.IsCompleted){
                e.Cancel=true;Hide();
                await Task.Yield();
                await ReleaseMidi();
                Close();
            }else timer.Dispose();
        };
    }
    internal Task ReleaseMidi(){
        if(!CanRelease || !midiGate.Wait(0))return disconnect;
        return disconnect=DisconnectAsync();
    }
    async Task DisconnectAsync(){
        Log("Zwalniam porty MIDI…");Invalidate();
        try{await Task.Run(session.Disconnect);}
        catch(Exception ex){Log("Błąd zamykania MIDI. "+ex.Message);}
        finally{midiGate.Release();Invalidate();}
    }
    bool releaseAfterSpace;
    void UsbDisconnected(){
        // Po ostatnim patternie utrata USB dotyczy już tylko odczytu liczników.
        if(Busy && info.Operation==MidiSession.ReadingSpace)releaseAfterSpace=true;
        else if(Busy)CancelTransfer(true);
        else _=ReleaseMidi();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            loadingAudio?.Cancel();importCancel?.Cancel();sendWait?.Cancel();
            if(!IsDisposed){updatesStop.Cancel();updatesStop.Dispose();}
            CloseOutput();clock.Dispose();tempoPreview.Dispose();modes.Dispose();
            timer.Dispose();Workspace?.Dispose();
        }
        base.Dispose(disposing);
    }
    void Log(string msg)=>Workspace.Log.Add(msg);
    void UpdateInfo(Report report){info=report;Invalidate();}
    void Restore(string title,string msg){
        // Postęp należy do bieżącej próby. Bank w pamięci może pochodzić z innej.
        Log(msg);
        UpdateInfo(info with{Operation=title,Detail=msg});
    }
    internal void CancelTransfer(bool unplugged=false){
        sendWait?.Cancel();
        if(Sending){
            active?.Cancel();
            Restore("ZATRZYMUJĘ",unplugged?"Utracono łączność USB.":"Kończę bieżącą pozycję…");
            return;
        }
        if(Recovering){recovery!.Cancel();return;}
        var old=active;
        if(old==null)return;
        active=null;
        error=retryPending=unplugged;
        Workspace.RefreshReceiveButtons();
        Log(unplugged?"Odłączono USB podczas odbioru.":"Anulowano odbiór.");
        Restore(unplugged?"BRAK USB":"ANULOWANO",unplugged?"Podłącz Volkę ponownie.":"Możesz pobrać ponownie.");
        // Never block the window on a WinMM driver or the worker's pipe.
        _=old.CancelAsync();
    }
    internal int MidiRetryDelay=1800;
    internal Task Transfer(bool interactive=false)=>TransferCore(interactive?RecoveryStep.Midi:RecoveryStep.None,lastVolca,false);
    async Task TransferCore(RecoveryStep next,UsbNode? target,bool continuing){
        if(WritingAudio || Importing)return;
        if(InProgress){CancelTransfer();return;}
        sendWait?.Cancel();
        if(CheckWorkerRelease())return;
        if(RestartPending){
            next=RecoveryStep.None;
            Log("Restart USB nadal trwa w Windows. Ponawiam tylko odbiór MIDI.");
        }
        if(!continuing && Unsaved){
            var replace=new PromptButton(T("Zastąp"));
            var cancel=new PromptButton(T("Anuluj"));
            if(ShowPrompt(new PromptPage{
                Heading=T("Zastąpić niezapisaną bibliotekę po udanym pobraniu?"),
                Text=T("Zapisz bibliotekę na komputerze, jeśli chcesz zachować bieżące zmiany."),
                Buttons={replace,cancel},DefaultButton=cancel
            })!=replace)return;
        }
        using var cts=new CancellationTokenSource();active=cts;
        CancelOpen();StopAudio();preview=false;
        var token=cts.Token;
        listing=null;recoveryUsed=false;releaseAfterSpace=false;
        var attempt=openingAttempt=new Receiver.Opening();
        uploadBlocked=retryPending=false;nextRecovery=next;transferDevice=target;
        Workspace.RefreshReceiveButtons();
        deadline=Environment.TickCount64+ConnectLimitMs;
        error=false;
        UpdateInfo(new(0,"ŁĄCZENIE","Przygotowuję odbiór…",0,0));
        var progress=new Progress<Report>(r=>{
            if(active!=cts)return;
            bool opening=r.Operation=="ŁĄCZENIE" || r.Operation.StartsWith("PONOWIENIE");
            deadline=Environment.TickCount64+(opening?ConnectLimitMs:90000);
            if(r.Operation.StartsWith("PONOWIENIE")){
                listing=null;
                if(nextRecovery==RecoveryStep.Midi)nextRecovery=RecoveryStep.Device;
                Log(r.Operation+"  "+r.Detail);
            }
            if(r.Operation=="SLOT 000 / 199" && info.Operation=="ŁĄCZENIE")Log("Volca odpowiedziała. Odbieram dane.");
            UpdateInfo(r);
        });
        bool acquired=false,connectionError=false,readingMidi=false;
        Library? received=null;
        try{
            bool verify=Settings.ReadDebug(SettingsPath).VerifySampleReads;
            if(!midiGate.Wait(0)){
                Log("Czekam na zamknięcie poprzedniej sesji.");
                UpdateInfo(new(0,"ZWALNIANIE MIDI","Poprzednia sesja zamyka porty…",0,0));
                await midiGate.WaitAsync(token);
            }
            acquired=true;
            token.ThrowIfCancellationRequested();
            bool reuse=session.IsOpen;
            // Jeżeli system nie rozpoznaje Volki, nie uruchamiaj mogącego utknąć WinMM.
            if(!continuing && !reuse && OpenPort==null){
                var view=await Inspect(false,token);
                if(active!=cts || !CheckUsbForDownload(view))return;
                if(view?.Device is {Volca:true,Healthy:true} detected){
                    transferDevice=detected;
                    Observe(view,preparing:true);
                }
            }
            if(!reuse && OldWorkerRunning()){
                deadline=Environment.TickCount64+RecoveryLimitMs;
                Restore("ZWALNIANIE MIDI","Czekam na zakończenie VolcaPort.");
                do{
                    await Task.Delay(500,token);
                    CheckDeadline();
                    if(active!=cts)return;
                }while(OldWorkerRunning());
                Log("Zakończono poprzedni VolcaPort. Wznawiam próbę.");
            }
            deadline=Environment.TickCount64+ConnectLimitMs;
            Log(reuse?"Kolejny odbiór przez otwarte porty MIDI":"Nowa sesja MIDI  /  szukam portów Volki");
            if(verify)Log("Debug  /  podwójny odczyt zajętych slotów");
            UpdateInfo(new(0,"ŁĄCZENIE",reuse?"Sprawdzam połączenie MIDI…":"Otwieram porty MIDI…",0,0));
            var trace=new Progress<string>(message=>{
                if(IsDisposed || Disposing)return;
                if(active==cts)PortStage(message);
                Log(message);Invalidate();
            });
            IReceiver Open(){
                token.ThrowIfCancellationRequested();
                // Inne okno zgłasza PortBusyException. Zawieszony własny moduł to błąd połączenia.
                if(OldWorkerRunning())throw new IOException("Poprzedni VolcaPort nadal zwalnia MIDI.");
                return OpenPort?.Invoke(token)??new Receiver(token,trace,attempt);
            }
            readingMidi=true;
            var data=await Task.Run(()=>session.Receive(Open,
                ((IProgress<Report>)progress).Report,token,delay:MidiRetryDelay,verifySampleReads:verify),token);
            readingMidi=false;
            if(active!=cts)return;
            AttachFile(null,null);
            sawVolca=true;
            UseBank();pending=data;Audio.SetBank(data);Workspace.SetBank(data);
            deviceCapacity=new(data.Used,data.Size,session.Space);
            Log(deviceCapacity.Detail);
            Log($"Pobrano {data.Used} sampli i 16 patternów.");
            UpdateInfo(new(216,"POBRANO","",data.Used,data.Size));
            received=data;
        }catch(PortOpenTimeoutException){
            if(active!=cts)return;
            error=retryPending=waitingForWorker=true;
            if(nextRecovery is RecoveryStep.Midi or RecoveryStep.Device){
                connectionError=true;
                nextRecovery=RecoveryStep.Stalled;
            }
            Restore("TIMEOUT MIDI",listing==null?"Moduł MIDI przestał odpowiadać.":$"Windows nie zwrócił listy {listing} MIDI.");
        }catch(Exception ex){
            if(active!=cts)return;
            error=true;
            var cause=ex.GetBaseException();
            connectionError=readingMidi && cause is (IOException or TimeoutException) && cause is not VolcaBusyException;
            retryPending=connectionError || cause is PortBusyException or VolcaBusyException;
            Restore(ex is PortBusyException?"PORT MIDI ZAJĘTY":"BŁĄD ODBIORU",ex.Message);
        }finally{
            if(acquired){
                try{
                    if(active!=cts && session.IsOpen)await Task.Run(session.Disconnect);
                }finally{midiGate.Release();}
            }
            if(active==cts){
                active=null;
                if(releaseAfterSpace)_=ReleaseMidi();
                Invalidate();Workspace.RefreshReceiveButtons();
            }
        }
        // Po pełnym odbiorze odłączenie USB lub problem z dyskiem nie może odebrać dostępu do banku.
        if(received!=null)await MatchCopy(received);
        else if(connectionError && nextRecovery!=RecoveryStep.None)await Recover(nextRecovery,transferDevice);
    }
    bool ConfirmClose(){
        var save=new PromptButton(T("Zapisz"));
        var discard=new PromptButton(T("Nie zapisuj"));
        var choice=ShowPrompt(new PromptPage{
            Caption="VolcaDesk",
            Heading=T("Czy zapisać zmiany przed zamknięciem programu?"),
            Text=workingPath==null?T("Biblioteka nie ma zapisanej kopii na komputerze."):
                $"{T("Zapisz zmiany w bibliotece")} {Path.GetFileName(workingPath)}. {T("Zapis na dysku nie zmienia Volki.")}",
            Buttons={save,discard,new PromptButton(T("Anuluj"))},
            DefaultButton=save
        });
        return choice==discard || (choice==save && SaveBank());
    }
    internal bool SaveBank(bool saveAs=false,BankConflict? overwrite=null){
        if(!CanSave)return false;
        var bank=pending!;
        string? path=overwrite?.Path??(saveAs?null:workingPath);
        bool create=overwrite==null && (path==null || !File.Exists(path));
        if(create){
            using var dlg=new SaveFileDialog{Filter="KORG volca sample 2|*.vlcspllib",DefaultExt="vlcspllib",
                FileName=$"Volca-{DateTime.Now:yyyyMMdd-HHmmss}",RestoreDirectory=true,
                Title=saveAs?T("Zapisz bibliotekę jako nowy plik"):T("Utwórz bibliotekę Volca"),OverwritePrompt=false};
            if(PickFile(dlg)!=DialogResult.OK){
                UpdateInfo(info with{Detail="Anulowano zapis. Biblioteka jest w pamięci."});return false;
            }
            path=dlg.FileName;
        }
        try{
            if(create)bank.Save(path!);
            else bank.UpdateFile(path!,overwrite?.Local??savedBank!,overwrite?.FileHash);
            RememberCopy(bank,path!);error=false;
            if(create)Workspace.Explorer.RefreshLibrary(path!);
            UpdateInfo(info with{Operation="ZAPISANO",Detail=Path.GetFileName(path!)});
            return true;
        }catch(Exception e) when(BankCopies.FileError(e)){
            if(!create)currentCopy=null;
            string message=!create && e is InvalidDataException
                ?"Plik zmienił się lub jest uszkodzony. Zachowano oryginał.":e.Message;
            error=true;UpdateInfo(info with{Operation="BŁĄD ZAPISU",Detail=message});
            ShowPrompt(new PromptPage{Caption="VolcaDesk",Heading=T("Nie zapisano biblioteki"),
                Text=T(message)+"\n"+T("Zachowano zmiany w pamięci. Wybierz Zapisz jako… (Ctrl+Shift+S), żeby utworzyć osobny plik."),
                Buttons={PromptButton.OK}});
            return false;
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        switch(key){
            case Keys.Enter:if(CanListen)PlaySound();else _=Transfer(true);return true;
            case Keys.F3:
                try{if(CanRelease && Settings.ReadDebug(SettingsPath).EnableMidiReleaseShortcut)_=ReleaseMidi();}
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){Log(ex.Message);}
                return true;
            case Keys.Escape when !Importing && !InProgress && !WaitingToSend:
                StopAudio();preview=false;
                return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
}
