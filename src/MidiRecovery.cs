using System.ComponentModel;
using System.Diagnostics;
namespace VolcaDesk;

static class DeviceRestart {
    internal static ProcessStartInfo Command(string id){
        // Tylko jedna instancja USB. Bez filtrów, zmiany sterownika i restartu komputera.
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"pnputil.exe")){
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
        };
        start.ArgumentList.Add("/restart-device");
        start.ArgumentList.Add(id);
        return start;
    }
    internal static async Task<int> Run(string id){
        using var process=Process.Start(Command(id))??throw new IOException("Nie uruchomiono narzędzia Windows.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}

sealed partial class Desk {
    internal Func<UsbNode?,bool,UsbView?> ProbeUsb=UsbTopology.Scan;
    internal Func<string,Task<int>> RestartDevice=DeviceRestart.Run;
    internal Func<UsbHub,HubUsage> ReadMidiClients=HubUsage.ReadMidi,ReadAudioClients=HubUsage.ReadAudio;
    enum RecoveryStep { None,Midi,Device,Hub,Stalled }
    RecoveryStep nextRecovery;
    UsbNode? transferDevice;
    internal int CheckIntervalMs=400,CheckCount=12,RestartLimitMs=5000,RepairLimitMs=12000;
    CancellationTokenSource? recovery;
    internal bool Recovering=>recovery!=null;
    bool retryPending,scanning;
    UsbNode? lastVolca,notifiedFault;
    Task<int>? restart;
    bool RestartPending=>restart is {IsCompleted:false};
    bool ClosedForRecovery=>IsDisposed || Disposing || !timer.Enabled;

    internal bool CheckUsbForDownload(UsbView? view){
        // Brak wyniku skanowania nie oznacza braku instrumentu. Błąd znanego portu
        // nadal obsługuje osobna ścieżka odzyskiwania z weryfikacją huba.
        if(view==null || view.Device!=null && !view.Multiple)return true;
        error=retryPending=true;
        Restore(view.Multiple?"KILKA URZĄDZEŃ":"BRAK USB",view.Multiple?"Podłącz tylko jedną Volkę.":
            "Windows nie rozpoznaje Volki. Sprawdź USB.");
        return false;
    }

    bool rescan;
    int usbRevision;
    async void Scan(bool urgent=false){
        if(Recovering || ClosedForRecovery)return;
        if(scanning){rescan|=urgent;return;}
        scanning=true;
        try{
            do{
                rescan=false;
                int revision=usbRevision;
                var last=lastVolca;
                var view=await Task.Run(()=>ProbeUsb(last,false));
                if(Recovering || ClosedForRecovery)return;
                // W międzyczasie odbiór lub odzyskiwanie mogły już potwierdzić inny port.
                if(revision==usbRevision && last==lastVolca)Observe(view);
            }while(rescan);
        }catch(Exception ex) when(ex is Win32Exception or EntryPointNotFoundException){
            if(!ClosedForRecovery)Log("Nie można sprawdzić USB.");
        }finally{scanning=false;}
    }
    internal void Observe(UsbView? view,bool preparing=false){
        // Brak wyniku z Windows to nie potwierdzenie odłączenia.
        if(view==null)return;
        usbRevision++;
        var device=view.Device;
        bool now=!view.Multiple && device is {Volca:true,Healthy:true};
        bool replaced=now && lastVolca!=null && device!.Reappeared(lastVolca);
        bool changed=usb!=now || multipleVolcas!=view.Multiple || replaced;
        bool wasConnected=usb??(session.IsOpen && pending!=null);
        bool returning=now && (sawVolca || usb==false) && changed;
        multipleVolcas=view.Multiple;
        if(view.Multiple)lastVolca=null;
        if(now){
            sawVolca=true;
            lastVolca=device;
            notifiedFault=null;
            if(Busy)transferDevice??=device;
        }
        usb=now;
        if(changed){
            // Odejście oraz powrót widoczne w dwóch skanach zamykają sesję tylko raz.
            // Przy szybkim przepięciu bez pustego skanu rozstrzygają port i czas pojawienia.
            if(!preparing && wasConnected && (!now || replaced))UsbDisconnected();
            Log(view.Multiple?"Wykryto kilka urządzeń Volca":now?
                $"Wykryto volca sample 2 na USB, port {device!.Port}.":sawVolca?"Utracono połączenie USB.":"Nie wykryto urządzenia na USB");
            if(!InProgress && !RestartPending){
                if(view.Multiple){
                    error=true;
                    Restore("KILKA URZĄDZEŃ","Podłącz tylko jedną Volkę.");
                }else if(!now && sawVolca && !view.KnownFault){
                    error=true;
                    Restore(LostConnection,"Podłącz Volkę ponownie.");
                }else if(now && (returning || info.Operation is "GOTOWY" or "BRAK USB" or "BŁĄD USB 43" or "KILKA URZĄDZEŃ")){
                    if(!waitingForWorker)uploadBlocked=false;
                    error=retryPending=false;
                    UpdateInfo(info with{Operation=pending==null?"GOTOWY":"VOLCA PODŁĄCZONA",
                        Detail=pending==null?"▼  Pobierz bibliotekę  (Ctrl+D)":"Biblioteka na komputerze bez zmian."});
                }
            }
            Workspace.RefreshReceiveButtons();
            Invalidate();
        }
        if(view.KnownFault && device!=notifiedFault && !InProgress){
            notifiedFault=device;
            error=retryPending=true;
            Restore("BŁĄD USB 43",$"Windows zgłasza błąd portu {device!.Port}.");
            Workspace.RefreshReceiveButtons();
        }
    }

    static string PowerNotice(PortPower power)=>power switch{
        PortPower.Shared=>"Hub ma wspólne zasilanie gniazd. Odcięcie zasilania portu Volki wymaga wyłączenia całego huba.",
        PortPower.Individual=>"Hub zgłasza osobne sterowanie zasilaniem gniazd. Możesz najpierw przepiąć tylko przewód Volki.",
        PortPower.Fixed=>"Hub nie obsługuje przełączania zasilania gniazd. Możesz przepiąć przewód Volki lub wyłączyć zasilanie całego huba.",
        _=>"Nie udało się ustalić sposobu zasilania gniazd. Przepięcie samego przewodu Volki ogranicza przerwę do jednego urządzenia."
    };
    enum Decision { Cancel,Retry,Hub }
    Decision ConfirmHub(UsbView view,HubUsage clients,bool stalled,bool upload){
        var hub=view.Hub!;
        var retry=new PromptButton(T("Spróbuj ponownie"));
        var reset=new PromptButton(T("Restartuj cały hub"));
        var cancel=new PromptButton(T("Anuluj"));
        string reason=stalled && view.Device!.Volca?T("Windows nie zakończył otwierania MIDI. Możesz ponowić próbę lub zrestartować wspólny hub."):
            view.Device!.Volca?T("Samo odświeżenie Volki nie przywróciło połączenia."):
            $"{T("Windows zgłasza kod 43 na ostatnim porcie Volki")} ({view.Device.Port}). {T("Sprawdź, czy nadal jest tam Volka.")}";
        var choice=ShowPrompt(new PromptPage{
            Caption="VolcaDesk • Hub USB",Heading=T("Rozłączyć także inne urządzenia USB?"),
            Text=reason+" "+T("Restart tego huba na chwilę rozłączy poniższe urządzenia. Programy pozostaną otwarte.")+"\n\n"+
                clients.Describe(hub,Workspace.Language)+"\n\n"+T(upload?
                    "Zapisz pracę i bezpiecznie odłącz dyski. „Spróbuj ponownie” pomija reset USB. Przed wysyłką ponownie potwierdzisz zakres.":
                    "Zapisz pracę i bezpiecznie odłącz dyski. „Spróbuj ponownie” powtórzy odbiór bez resetu USB."),
            Notice=upload?T("Zapis na Volce nie rozpoczął się."):"",
            Expander=new PromptDetails{CollapsedButtonText=T("Zasilanie huba"),ExpandedButtonText=T("Ukryj zasilanie huba"),
                Text=T(PowerNotice(hub.Power))+" "+T("Restart w Windows może nie odciąć zasilania.")},
            Buttons={retry,reset,cancel},DefaultButton=retry
        });
        return choice==reset?Decision.Hub:choice==retry?Decision.Retry:Decision.Cancel;
    }
    async Task<UsbView?> Inspect(bool details,CancellationToken ct){
        var last=lastVolca;
        try{return await Task.Run(()=>ProbeUsb(last,details),ct).WaitAsync(TimeSpan.FromSeconds(2),ct);}
        catch(TimeoutException){return null;}
    }
    static async Task<HubUsage> Clients(UsbHub hub,Func<UsbHub,HubUsage> read){
        try{return await Task.Run(()=>read(hub)).WaitAsync(TimeSpan.FromSeconds(3));}
        catch(Exception){return new(){Incomplete=true};}
    }
    async Task<HubUsage> HubClients(UsbHub hub){
        // Zawieszony sterownik audio nie może ukryć działającego raportu MIDI i odwrotnie.
        var parts=await Task.WhenAll(Clients(hub,ReadMidiClients),Clients(hub,ReadAudioClients));
        var users=new HubUsage();
        foreach(var part in parts)users.Merge(part);
        return users;
    }
    static bool SameTarget(UsbNode? before,UsbView? view){
        if(before is not {Volca:true} || view?.Device is not UsbNode now || view.Multiple)return false;
        if(!now.Volca)return UsbTopology.IsPortFault(before,now);
        return now.Id==before.Id && !now.Reappeared(before);
    }
    // Po błędzie otwarcia przed wysyłką wolno tylko wrócić do wyboru zakresu.
    // Pobranie w tym miejscu zastąpiłoby lokalną bibliotekę użytkownika.
    sealed class UploadRecovery {
        internal bool Prompted,Retry;
    }
    async Task Recover(RecoveryStep next,UsbNode? target,UploadRecovery? upload=null){
        if(Busy || Recovering || ClosedForRecovery || RestartPending)return;
        if(upload!=null && next!=RecoveryStep.Stalled)return;
        if(next==RecoveryStep.Midi){
            Log("Otwieram od nowa tylko wejście i wyjście MIDI Volki.");
            await TransferCore(RecoveryStep.Device,target,true);
            return;
        }
        bool stalled=next==RecoveryStep.Stalled;
        using var cancel=new CancellationTokenSource();
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        limit.CancelAfter(RepairLimitMs);
        var ct=limit.Token;
        recovery=cancel;Invalidate();Workspace.RefreshReceiveButtons();
        RecoveryStep? resume=null;
        try{
            var view=await Inspect(false,ct);
            if(ClosedForRecovery)return;
            if(!SameTarget(target,view)){
                if(stalled)return;
                RecoveryError(view?.Multiple==true?"Podłącz tylko jedną Volkę.":"Sprawdź USB Volki i ponów pobieranie.");
                return;
            }
            if(next==RecoveryStep.Device && view!.Target(false) is string deviceId){
                Log("Ponowne otwarcie MIDI nie pomogło. Restartuję tylko Volkę.");
                var result=await Restart(view,false,deviceId,ct);
                if(ClosedForRecovery)return;
                if(result.Ready){
                    target=lastVolca;
                    resume=RecoveryStep.Hub;
                }else if(result.Fault==null)return;
                else if(result.Fault.Device is {Volca:true} failed && failed.Id==target!.Id)target=failed;
            }
            if(resume==null){
                view=await Inspect(true,ct);
                if(ClosedForRecovery)return;
                if(!SameTarget(target,view) || view!.Target(true) is not string hubId){
                    if(stalled)return;
                    RecoveryError("Nie potwierdzono huba Volki. Sprawdź USB.");
                    return;
                }
                var hub=view.Hub!;
                bool others=hub.HasOthers(view.Device!);
                // Sam timeout nie może automatycznie rozłączyć USB.
                if(stalled && !others)return;
                var choice=Decision.Hub;
                if(others){
                    var users=await HubClients(hub).WaitAsync(ct);
                    if(ClosedForRecovery)return;
                    ct.ThrowIfCancellationRequested();
                    limit.CancelAfter(Timeout.Infinite);
                    if(upload!=null)upload.Prompted=true;
                    choice=ConfirmHub(view,users,stalled,upload!=null);
                    limit.CancelAfter(RepairLimitMs);
                    ct.ThrowIfCancellationRequested();
                }
                if(choice==Decision.Retry)resume=RecoveryStep.None;
                else if(choice==Decision.Hub){
                    Log(others?"Potwierdzono restart wspólnego huba.":"Na hubie jest tylko Volka. Odświeżam hub.");
                    var result=await Restart(view,true,hubId,ct,stalled,upload!=null);
                    if(result.Ready)resume=RecoveryStep.None;
                }else if(!stalled)RecoveryError("Anulowano restart huba.");
            }
        }catch(OperationCanceledException) when(ct.IsCancellationRequested){
            if(!ClosedForRecovery){
                error=retryPending=true;
                Restore(cancel.IsCancellationRequested?"PRZERWANO NAPRAWĘ":"LIMIT NAPRAWY",
                    RestartPending?"Windows kończy restart USB w tle.":upload!=null?"Sprawdź USB Volki i ponów wysyłkę.":"Sprawdź USB Volki i ponów pobieranie.");
            }
        }catch(Win32Exception ex) when(ex.NativeErrorCode==1223){
            if(!ClosedForRecovery)RecoveryError("Anulowano zgodę administratora.");
        }catch(Exception ex){
            if(!ClosedForRecovery)RecoveryError(ex is TimeoutException?"Windows nie zwrócił stanu USB.":ex.Message);
        }finally{
            recovery=null;
            if(upload!=null)retryPending=false;
            if(!ClosedForRecovery){Invalidate();Workspace.RefreshReceiveButtons();}
        }
        if(!resume.HasValue || ct.IsCancellationRequested || ClosedForRecovery)return;
        if(upload!=null){upload.Retry=true;return;}
        await TransferCore(resume.Value,target,true);
    }
    void RecoveryError(string message){
        error=retryPending=true;
        Restore("SPRAWDŹ MIDI",message);
    }
    async Task FinishLate(Task<int> operation,bool upload){
        string message;
        try{
            int code=await operation;
            message=code!=0?$"Błąd restartu w Windows (kod {code}).":
                upload?"Windows zakończył restart. Sprawdź MIDI przed wysyłką.":"Windows zakończył restart. Sprawdź odbiór.";
        }catch(Win32Exception ex) when(ex.NativeErrorCode==1223){
            message="Anulowano zgodę administratora.";
        }catch(Exception ex){message=ex.Message;}
        if(ClosedForRecovery || operation!=restart)return;
        if(info.Operation is "RESTART W TLE" or "PRZERWANO NAPRAWĘ" or "LIMIT NAPRAWY")Restore("SPRAWDŹ MIDI",message);
        else Log(message);
        if(upload)CheckWorkerRelease();
        Workspace.RefreshReceiveButtons();
        Invalidate();
    }
    async Task<(bool Ready,UsbView? Fault)> Restart(UsbView view,bool hub,string id,CancellationToken ct,bool stalled=false,bool upload=false){
        StopAudio();preview=false;
        Restore(hub?"RESTART HUBA":"RESTART VOLKI","Zwalniam połączenie VolcaDesk…");
        var device=view.Device!;
        // Dla samej Volki wystarczy status i wpis w Konsoli. Nie pytaj o zgodę na port.
        var usage=!hub?Clients(new(device.Parent,PortPower.Unknown,[new(device,"Volca")]),ReadMidiClients):null;
        // Sterownik może blokować zakończenie VolcaPort. Nie czekaj na niego bez końca.
        await ReleaseMidi().WaitAsync(TimeSpan.FromSeconds(3),ct);
        var apps=usage==null?"":(await usage.WaitAsync(ct)).Apps(device.Id,true);
        if(ClosedForRecovery)return default;
        var fresh=await Inspect(hub,ct);
        if(ClosedForRecovery)return default;
        if(fresh==null || !view.StillMatches(fresh,hub)){
            RecoveryError("Zmieniły się urządzenia USB. Ponów wybór.");
            return default;
        }
        // Drugie okno mogło przejąć MIDI podczas oczekiwania na zgodę.
        if(midiGate.CurrentCount==0 || OldWorkerRunning() && !(stalled && hub && openingAttempt.OnlyTerminating())){
            RecoveryError("Windows nadal zajmuje MIDI. Ponów po zwolnieniu portu.");
            return default;
        }
        if(device.Volca)lastVolca=device;
        if(hub)Restore("RESTART HUBA","Czekam na Windows i zgodę administratora…");
        else Restore("RESTART VOLKI",apps.Length==0?"MIDI Volki będzie chwilowo niedostępne.":"Przerwa w MIDI Volki  •  "+apps);
        ct.ThrowIfCancellationRequested();
        restart=Task.Run(()=>RestartDevice(id),ct);
        int code;
        try{code=await restart.WaitAsync(TimeSpan.FromMilliseconds(RestartLimitMs),ct);}
        catch(OperationCanceledException) when(ct.IsCancellationRequested){
            _=FinishLate(restart,upload);
            throw;
        }
        catch(TimeoutException){
            if(!ClosedForRecovery){
                retryPending=true;
                Restore("RESTART W TLE",upload?"Windows kończy restart USB w tle.":"Windows kończy restart. Ponów tylko MIDI.");
                _=FinishLate(restart,upload);
            }
            return default;
        }
        ct.ThrowIfCancellationRequested();
        if(ClosedForRecovery)return default;
        if(code!=0){
            RecoveryError($"Windows nie wykonał restartu (kod {code}).");
            return default;
        }
        Restore("SPRAWDZAM USB","Czekam na powrót Volki…");
        UsbView? current=null;
        for(int i=0;i<CheckCount;i++){
            await Task.Delay(CheckIntervalMs,ct);
            if(ClosedForRecovery)return default;
            current=await Inspect(false,ct);
            if(ClosedForRecovery)return default;
            if(current?.Device is {Volca:true,Healthy:true} found &&
                (found.SamePort(device) || found.Id==device.Id)){
                Observe(current);
                error=false;retryPending=false;
                Restore("USB GOTOWE",upload?"Sprawdź USB Volki i ponów wysyłkę.":"Windows widzi Volkę. Sprawdź odbiór MIDI.");
                return (true,null);
            }
            if(current?.KnownFault==true && i>=2)break;
        }
        current=await Inspect(true,ct);
        if(ClosedForRecovery)return default;
        if(current?.KnownFault==true)notifiedFault=current.Device;
        RecoveryError(current?.KnownFault==true?"Port USB nadal zgłasza kod 43.":"Nie potwierdzono powrotu Volki.");
        return (false,current?.Device?.SamePort(device)==true?current:null);
    }
}
