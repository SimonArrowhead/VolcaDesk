namespace VolcaDesk;

sealed partial class Desk {
    internal readonly DeviceChanges Changes=new();
    internal bool Sending {get;private set;}
    // Brak wskazanego zakresu oznacza wspólny przycisk Biblioteki.
    internal bool CanRequestSend(bool? patterns=null)=>CanOrganize && pending is {OverLimit:false} &&
        (patterns is bool p?(p?Changes.Patterns:Changes.Samples).Contains(true):Changes.Any);
    internal bool CanSend(bool? patterns=null)=>CanRequestSend(patterns) && !RestartPending && !WaitingToSend;
    CancellationTokenSource? sendWait;
    internal int SendWaitLimitMs=30000;
    long sendWaitUntil;
    internal bool WaitingToSend=>sendWait!=null;
    internal int SendWaitSeconds=>(int)Math.Max(0,(sendWaitUntil-Environment.TickCount64+999)/1000);
    internal string SendStatus=>!Changes.Any?"":RestartPending?"TRWA RESTART USB":
        Recovering?"SPRAWDZAM USB":Busy?(Sending && info.Operation=="TIMEOUT MIDI"?"ZWALNIANIE MIDI":""):
        waitingForWorker && uploadBlocked?(info.Operation==StuckMidi?StuckMidi:"WINDOWS ZWALNIA MIDI"):
        WaitingToSend?"SPRAWDZAM USB":uploadBlocked?"SPRAWDŹ MIDI":"";
    internal string SendCaption=>WaitingToSend?"Anuluj czekanie":
        (RestartPending || uploadBlocked) && CanRequestSend()?"Ponów wysyłkę":"Wyślij do Volki";
    internal void RefreshChanges(){
        sendWait?.Cancel();
        if(pending!=null)Changes.Compare(pending);
        Workspace.Samples.Invalidate();Workspace.Patterns.Invalidate();Workspace.Editor.Invalidate();Workspace.Wave.Invalidate();Invalidate();
    }
    void UploadSummary(PromptPage page,Upload job){
        string scope=job.Patterns?T("Patterny"):T("Sloty sampli");
        page.Rows.Add(new($"{scope} {T("do zapisu")} ({job.Count})",job.Selection,job.Patterns,false));
        if(job.Removals>0)page.Rows.Add(new($"{T("Pozycje do wyczyszczenia w pamięci Volki")} ({job.Removals})",
            job.Removed,job.Patterns,true));
    }
    Upload[] ConfirmUpload(Library bank,bool? scope){
        Upload? Plan(bool patterns)=> (scope==null || scope==patterns) && CanSend(patterns)
            ?new Upload(bank,patterns,Changes.Indices(patterns)):null;
        var samples=Plan(false);
        var patterns=Plan(true);
        if((samples??patterns) is not {} job)return [];
        bool choose=samples!=null && patterns!=null;
        var confirm=new PromptButton(T(choose?"Wyślij sample":"Wyślij do Volki"));
        var sendPatterns=new PromptButton(T("Wyślij patterny"));
        var sendAll=new PromptButton(T("Wyślij wszystko"));
        var cancel=new PromptButton(T("Anuluj"));
        string text="";
        if(Changes.Local && samples!=null)text+=T("Lokalna biblioteka może zastąpić istniejące nagrania pod wskazanymi numerami. Pozostałe sloty zostaną zachowane.")+"\n";
        if(choose)text+=T("„Wyślij wszystko” zapisze tylko wymienione zmiany. Najpierw sample, potem patterny.")+"\n\n";
        else if(job.Patterns && Changes.Samples.Contains(true))text+=T("Sample mają niewysłane zmiany. Patterny mogą zabrzmieć inaczej.")+"\n";
        else if(!job.Patterns && Changes.Patterns.Contains(true))text+=T("Patterny mają niewysłane zmiany. Wyślij je osobno, aby zaktualizować przypisania.")+"\n";
        var page=new PromptPage{
            Caption=T("Wyślij do Volki"),Heading=T(choose?"Co zapisać w Volce?":job.Patterns?"Zapisać patterny w Volce?":"Zapisać sample w Volce?"),
            Text=text.TrimEnd(),Buttons={confirm,cancel},DefaultButton=cancel,Primary=choose?sendAll:confirm,
            Notice=T("Zapis zmieni pamięć instrumentu. Zatrzymaj sekwencer i nie odłączaj USB ani zasilania. Esc zatrzyma wysyłkę po bieżącej pozycji.")
        };
        UploadSummary(page,job);
        if(choose){
            UploadSummary(page,patterns!);
            page.Buttons.Insert(1,sendPatterns);
            page.Buttons.Insert(2,sendAll);
        }
        var answer=ShowPrompt(page);
        if(answer==confirm)return [job];
        if(samples!=null && patterns!=null){
            if(answer==sendPatterns)return [patterns];
            if(answer==sendAll)return [samples,patterns];
        }
        return [];
    }
    internal static void CheckUploadDevice(UsbView? view){
        if(view==null)return;
        if(view.Multiple)throw new IOException("Wykryto kilka urządzeń Volca. Odłącz pozostałe.");
        if(view.Device?.Volca!=true)throw new IOException("Podłącz Volkę.");
    }
    internal Task SendChanges(bool? scope=null)=>SendChangesCore(scope,true);
    string ReplyDetail(MidiReplyTimeoutException timeout){
        string step=timeout.Command switch{
            0x50=>T("Identyfikacja Volki"),
            0x1d or 0x4d=>$"Pattern {timeout.Index+1:00}",
            _=>$"{T("SLOT")} {timeout.Index:000}  •  {(timeout.Command is 0x1e or 0x4e?T("Nagłówek"):"PCM")}"
        };
        return $"{step}  •  SysEx {timeout.Command:X2}  •  {T("Odebrano")} {timeout.Received} B";
    }
    // Kliknięcie przy zajętym USB czeka wyłącznie na powrót do potwierdzenia.
    // Nie przechowuj zatwierdzonego zlecenia zapisu ani nie uruchamiaj drugiego restartu.
    async Task<bool> WaitForSend(Library bank,bool? scope){
        sendWaitUntil=Environment.TickCount64+SendWaitLimitMs;
        using var wait=sendWait=new CancellationTokenSource(SendWaitLimitMs);
        var target=lastVolca;
        var operation=RestartPending?restart:null;
        Workspace.Samples.Invalidate();
        bool Current()=>!ClosedForRecovery && !wait.IsCancellationRequested && bank==pending && CanRequestSend(scope);
        try{
            while(Current() && (RestartPending || CheckWorkerRelease()))
                await Task.Delay(250,wait.Token);
            if(!Current() || operation!=null && (!operation.IsCompletedSuccessfully || operation.Result!=0))return false;
            var view=await Inspect(false,wait.Token);
            if(!Current())return false;
            Observe(view);
            if(view?.Device is not {Volca:true,Healthy:true} found || view.Multiple ||
                target!=null && !found.SamePort(target) && found.Id!=target.Id){
                Restore("SPRAWDŹ MIDI","Sprawdź USB Volki i ponów wysyłkę.");
                return false;
            }
            return Current() && Enabled && WindowState!=FormWindowState.Minimized &&
                !Application.OpenForms.Cast<Form>().Any(f=>f.Modal);
        }catch(OperationCanceledException) when(wait.IsCancellationRequested){return false;}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or EntryPointNotFoundException){
            if(Current())Restore("SPRAWDŹ MIDI","Sprawdź USB Volki i ponów wysyłkę.");
            return false;
        }
        finally{
            sendWait=null;
            if(!ClosedForRecovery)Workspace.Samples.Invalidate();
        }
    }
    async Task SendChangesCore(bool? scope,bool allowRecovery){
        if(WaitingToSend){sendWait!.Cancel();return;}
        if(!CanRequestSend(scope))return;
        var bank=pending!;
        if(RestartPending || CheckWorkerRelease()){
            if(!await WaitForSend(bank,scope) || !CanSend(scope))return;
            allowRecovery=false;
        }
        var jobs=ConfirmUpload(bank,scope);
        if(jobs.Length==0 || bank!=pending || jobs.Any(job=>!CanSend(job.Patterns)))return;
        using var cts=new CancellationTokenSource();
        var token=cts.Token;
        CancelOpen();StopAudio();preview=false;error=false;Sending=true;active=cts;
        listing=null;transferDevice=lastVolca;retryPending=false;
        RefreshChanges();
        UpdateInfo(new(0,"SPRAWDZAM","Sprawdzam połączenie z Volką…",bank.Used,bank.Size));
        bool acquired=false;
        Exception? failure=null;
        try{
            if(!await midiGate.WaitAsync(RecoveryLimitMs,token))throw new PortBusyException();
            acquired=true;
            if(OpenPort==null){
                var view=await Inspect(false,token);
                CheckUploadDevice(view);
                if(view?.Device is {Volca:true,Healthy:true} found){
                    transferDevice=found;
                    Observe(view,preparing:true);
                }
            }
            if(!session.IsOpen && OldWorkerRunning())throw new PortBusyException();
            var attempt=openingAttempt=new Receiver.Opening();
            var progress=new Progress<Report>(r=>{
                if(active!=cts || token.IsCancellationRequested)return;
                uploadBlocked=r.Operation=="TIMEOUT MIDI";
                if(uploadBlocked || r.Operation=="PONOWIENIE 2/2"){
                    Log(r.Operation+"  "+T(r.Detail));
                    Workspace.Samples.Invalidate();
                }
                UpdateInfo(r);
            });
            var trace=new Progress<string>(s=>{
                if(IsDisposed || Disposing)return;
                if(active==cts)PortStage(s);
                Log(s);
            });
            await Task.Run(()=>session.Send(jobs,Changes,()=>OpenPort?.Invoke(token)??new Receiver(token,trace,attempt),
                ((IProgress<Report>)progress).Report,token),token);
        }catch(Exception e){failure=e;}
        finally{
            if(acquired)midiGate.Release();
            active=null;Sending=false;
        }
        if(IsDisposed || Disposing)return;
        foreach(var job in jobs){
            Changes.Accept(job);
            if(job.Patterns)continue;
            if(job.Verified.Count==job.Count && job.Memory!=null)deviceCapacity=job.Memory;
            else if(job.Unconfirmed!=null || job.Verified.Count!=0)deviceCapacity=null;
        }
        RefreshChanges();
        int verified=jobs.Sum(job=>job.Verified.Count),total=jobs.Sum(job=>job.Count);
        string result=$"{T("Potwierdzono")} {verified} {T("z")} {total}.";
        if(failure==null){
            uploadBlocked=false;
            string ok=jobs.Length>1?"WYSŁANO ZMIANY":jobs[0].Patterns?"WYSŁANO PATTERNY":"WYSŁANO SAMPLE";
            Log(ok+"   "+result);UpdateInfo(new(216,ok,result,bank.Used,bank.Size));
        }else{
            bool cancelled=failure is OperationCanceledException;
            var interrupted=jobs.FirstOrDefault(job=>job.Unconfirmed!=null);
            string detail=interrupted?.Unconfirmed is int i?$"{interrupted.Item(i)} {T("bez potwierdzenia.")} ":"";
            string title=cancelled?"PRZERWANO":"BŁĄD WYSYŁKI";
            error=!cancelled;
            bool started=jobs.Any(j=>j.WriteStarted);
            string diagnostic=failure is MidiReplyTimeoutException reply?ReplyDetail(reply):"";
            if(diagnostic.Length>0)Log(diagnostic);
            if(!started && failure is (TimeoutException or PortBusyException)){
                uploadBlocked=waitingForWorker=true;
                bool timeout=failure is TimeoutException;
                string reason=failure switch{
                    PortBusyException=>"Windows nadal zwalnia MIDI. Poczekaj na zakończenie VolcaPort.",
                    PortOpenTimeoutException when listing!=null=>$"Windows nie zwrócił listy {listing} MIDI.",
                    _=>failure.Message
                };
                Restore(timeout?"TIMEOUT MIDI":"PORT MIDI ZAJĘTY",reason);
                Log("Zapis na Volce nie rozpoczął się.");
                Workspace.Samples.Invalidate();
                var repair=new UploadRecovery();
                if(failure is PortOpenTimeoutException && allowRecovery && !token.IsCancellationRequested)
                    await Recover(RecoveryStep.Stalled,transferDevice,repair);
                if(ClosedForRecovery || pending!=bank || token.IsCancellationRequested)return;
                if(!repair.Prompted && info.Operation is ("TIMEOUT MIDI" or "PORT MIDI ZAJĘTY")){
                    string message=T(reason)+(diagnostic.Length==0?"":"\n"+diagnostic)+"\n\n"+T("Zapis na Volce nie rozpoczął się.");
                    if(failure is MidiReplyTimeoutException {Identity:true,Received:0})
                        message+="\n"+T("Sprawdź kabel USB. Jeśli używasz huba, spróbuj połączenia bezpośrednio z komputerem.");
                    if(timeout && allowRecovery){
                        var retry=new PromptButton(T("Spróbuj ponownie"));
                        var cancel=new PromptButton(T("Anuluj"));
                        repair.Retry=ShowPrompt(new PromptPage{
                            Heading=T("Nie rozpoczęto wysyłki"),Text=message,
                            Buttons={retry,cancel},DefaultButton=cancel,Primary=retry
                        })==retry;
                    }else AudioNotice("Nie rozpoczęto wysyłki",message);
                }
                if(repair.Retry){
                    // Nowe potwierdzenie i nowe obiekty Upload. Nie wznawiaj rozpoczętej operacji zapisu.
                    await SendChangesCore(jobs.Length==1?jobs[0].Patterns:null,false);
                }
                return;
            }
            if(failure is TimeoutException)uploadBlocked=true;
            UpdateInfo(new(216*verified/total,title,!started && !cancelled?T(failure.Message):detail+result,bank.Used,bank.Size));
            Log(title+"   "+detail+result+"   "+failure.Message);
            if(!cancelled)AudioNotice("Nie zakończono wysyłki",detail+T(failure.Message)+
                (diagnostic.Length==0?"":"\n"+diagnostic)+
                (started?"\n"+result+"\n"+T("Zachowano bibliotekę w pamięci komputera. Volca mogła już zapisać część zmian."):""));
        }
    }
}

sealed partial class SampleWindow {
    const int SendId=202,EmptySlotsId=203;
    bool CompactFooter=>W<500;
    Rectangle SendButton=>CompactFooter?new(W-127,H-29,105,22):new(W-186,H-29,164,22);
    Rectangle ReadButton=>CompactFooter?new(SendButton.Left-104,H-29,99,22):new(SendButton.Left-125,H-29,120,22);
    Rectangle EmptySlotsButton=>new(13,H-29,Math.Min(157,ReadButton.Left-74),22);
    void DrawSlotFilter(int used){
        var r=EmptySlotsButton;
        int x=r.X,y=r.Y+4;
        Box(x,y,14,14,ShowEmptySlots?Colors.Selection:white);
        Rim(x,y,14,14,hover==EmptySlotsId?FrameText:edge,hover==EmptySlotsId?FrameText:edge);
        if(ShowEmptySlots){
            for(int j=0;j<4;j++)Box(x+2+j,y+6+j,2,2,Colors.Highlight);
            for(int j=0;j<7;j++)Box(x+5+j,y+9-j,2,2,Colors.Highlight);
        }
        Label(T("Pokaż puste sloty"),x+17,r.Y,r.Width-17,r.Height,r.Width<130?11:12,FrameText);
        Label($"{used} / 200",r.Right,r.Y,ReadButton.Left-r.Right-4,r.Height,11,FrameText,true,true);
    }
    bool ReadyToRead=>Workspace.Main.CanOrganize && !Workspace.Main.WaitingToSend;
    // Odstęp nad i pod przyciskiem po 4 px wewnątrz ramki okna.
    protected override int PanelBottom=>SendButton.Top-4;
    bool ReadyToSend=>Workspace.Main.WaitingToSend || Workspace.Main.CanRequestSend();
    int SendAction(int x,int y)=>EmptySlotsButton.Contains(x,y)?EmptySlotsId:
        ReadButton.Contains(x,y) && ReadyToRead?ReceiveId:
        SendButton.Contains(x,y) && ReadyToSend?SendId:0;
    void DrawSendButton(){
        var read=ReadButton;
        int offset=down==ReceiveId && hover==ReceiveId?1:0;
        Button(ReceiveId,read.X,read.Y,read.Width,read.Height);
        Label(T("Pobierz z Volki"),read.X+offset,read.Y+offset,read.Width,read.Height,CompactFooter?11:12,
            ReadyToRead?ink:0x747478,true,false,1);
        var r=SendButton;
        bool enabled=ReadyToSend,pressed=down==SendId && hover==SendId;
        Button(SendId,r.X,r.Y,r.Width,r.Height);
        int color=0x747478;
        if(enabled){
            var (top,bottom,text)=Theme switch{
                Appearance.Winamp=>(0x254532,0x0b2015,phosphor),
                Appearance.Studio=>(0x336889,0x203f56,white),
                _=>(0xc62d37,0x911824,white)
            };
            Gradient(r.X+2,r.Y+2,r.Width-4,r.Height-4,pressed?bottom:top,pressed?top:bottom);
            if(hover==SendId)Rim(r.X+2,r.Y+2,r.Width-4,r.Height-4,text,text);
            color=text;
        }
        int shift=pressed?1:0;
        if(CompactFooter){
            Label(T(Workspace.Main.SendCaption),r.X+shift,r.Y+shift,r.Width,r.Height,11,color,true,false,1);
            return;
        }
        int x=r.X+16+shift,y=r.Y+5+shift;
        for(int i=0;i<5;i++)Box(x-i,y+i,2*i+1,1,color);
        Box(x-1,y+5,3,4,color);
        Box(x-6,y+8,2,4,color);Box(x+5,y+8,2,4,color);Box(x-6,y+10,13,2,color);
        Label(T(Workspace.Main.SendCaption),r.X+21+shift,r.Y+shift,r.Width-26,r.Height,12,color,true,false,1);
    }
}
