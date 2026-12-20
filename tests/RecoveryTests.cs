namespace VolcaDesk;

sealed partial class Desk {
    internal void NotifyUsbChange(){
        var message=Message.Create(Handle,0x219,7,0);
        WndProc(ref message);
    }
    internal bool ScanningUsb=>scanning;
}

sealed partial class Workspace {
    internal bool HasMidiEntry=>menu.Items.Cast<ToolStripItem>().Concat(view.DropDownItems.Cast<ToolStripItem>())
        .Any(item=>item.Text?.Contains("MIDI")==true);
}

static partial class Tests {
    static void RecoveryTests(string? preview){
        const string hubId=@"USB\VID_0001&PID_1234\HUB";
        var volca=new UsbNode(@"USB\VID_0944&PID_0147\VOLCA",hubId,2,10,0,true);
        var unknown=new UsbNode(@"USB\VID_0000&PID_0002\BAD",hubId,2,11,43,false);
        var key=new UsbNode(@"USB\VID_0002&PID_1234\KEY",hubId,1,7,0,true);
        UsbView View(UsbNode node,bool alone=false,PortPower power=PortPower.Shared){
            var peer=new UsbPeer(node,node.Volca?"Volca":"Nieznane USB");
            return new(node,new(hubId,power,alone?[peer]:
                [new(key,"Klawiatura"),peer,new(unknown with {Port=4},"Inne USB","3.4")]));
        }
        var good=View(volca);
        var fault=View(unknown);
        Library.Check(UsbTopology.IsPortFault(volca,unknown) && !UsbTopology.IsPortFault(volca,unknown with{Port=4}) &&
            !UsbTopology.IsPortFault(volca,unknown with{Parent="inne"}) && !UsbTopology.IsPortFault(volca,key with {Port=2,Problem=43}) &&
            !good.KnownFault && fault.Target(false)==null && fault.Target(true)==hubId,"Kod 43 w innym gnieździe");
        Library.Check(!good.StillMatches(View(volca with{Arrival=11}),false) &&
            !good.StillMatches(View(volca,power:PortPower.Individual),true) && new UsbView(volca,null).Target(true)==null &&
            !good.StillMatches(View(volca,true),true) && !new UsbView(volca,new(hubId,PortPower.Shared,[])).StillMatches(good,true),
            "Restart innego urządzenia lub huba");
        var cmd=DeviceRestart.Command(volca.Id);
        Library.Check(cmd.ArgumentList.SequenceEqual(new[]{"/restart-device",volca.Id}) && cmd.Verb=="runas" &&
            cmd.FileName==Path.Combine(Environment.SystemDirectory,"pnputil.exe"),"Zakres komendy restartu");
        var users=new HubUsage();
        MidiClients.Parse("""
            {"sessions":[{"processName":"reaper.exe","connections":[{"endpointId":"test"},{"endpointId":"test"}]},
            {"processName":"klawisze.exe","connections":[{"endpointId":"inne"}]},{"processName":"host.exe"},
            {"processName":"MidiSrv.exe","connections":[{"endpointId":"test"}]},
            {"processName":"spoza.exe","connections":[{"endpointId":"nieznane"}]}]}
            """,id=>id=="test"?key.Id:id=="inne"?volca.Id:null,users);
        users.Add(key.Id,"audio.exe",false);
        var report=users.Describe(good.Hub!);
        var lines=report.Split("\n\n");
        Library.Check(lines[0].Contains("Klawiatura") && lines[0].Contains("MIDI") && lines[0].Contains("reaper.exe") &&
            lines[0].Contains("audio.exe") && !lines[0].Contains("klawisze") && lines[1].Contains("klawisze.exe") &&
            report.Split("reaper.exe").Length==2 && !report.Contains("spoza") && !report.Contains("MidiSrv") &&
            !report.Contains("host.exe") && lines[2].Contains("3.4") && lines[2].Contains("43"),"Przypisanie sesji MIDI i audio");
        Console.WriteLine("OK USB port, sibling error 43, device arrival, scoped restart, MIDI and audio sessions by device");

        UsbView? current=good;
        var ids=new List<string>();
        var pages=new List<PromptPage>();
        int reports=0;
        void Scenario(Action<Desk> run){
            current=good;ids.Clear();pages.Clear();reports=0;
            using var form=new Desk{
                ProbeUsb=(_,_)=>current,
                ReadMidiClients=hub=>{if(hub.Devices.Length>1)reports++;return users;},
                ReadAudioClients=_=>new(),
                RestartDevice=id=>{ids.Add(id);return Task.FromResult(0);},
                OpenPort=_=>throw new IOException("Brak MIDI"),
                CheckIntervalMs=1,CheckCount=4,MidiRetryDelay=1
            };
            form.ShowPrompt=page=>{pages.Add(page);return page.Buttons.Last();};
            form.Show();Application.DoEvents();form.Observe(good);
            Library.Check(!form.Workspace.HasMidiEntry,"Zbędne menu MIDI");
            run(form);
            if(form.CanSave)form.MarkSaved();
            form.Close();Until(()=>form.IsDisposed);
        }
        void Read(Desk form){
            var task=form.Transfer(true);
            Until(()=>task.IsCompleted);
            task.GetAwaiter().GetResult();
            Library.Check(!form.Recovering && !form.Busy,"Trwa odzyskiwanie MIDI");
        }
        Scenario(form=>{
            const string connected="VOLCA PODŁĄCZONA",lost="UTRACONO POŁĄCZENIE";
            void Picture(string name){
                if(preview==null)return;
                using var bmp=new Bitmap(form.Width,form.Height);
                form.DrawToBitmap(bmp,form.ClientRectangle);
                bmp.Save(Path.ChangeExtension(preview,"footer-"+name+".png"));
            }
            Library.Check(form.ConnectionStatus==connected && form.FileStatus=="" && !form.CanRelease,
                "Wykrycie przed pobraniem i otwarciem portu");
            Picture("connected");
            current=new(null,null);form.Observe(current);
            Library.Check(form.ConnectionStatus==lost && form.Status==lost && form.FileStatus=="","Utrata Volki bez biblioteki");
            form.Observe(null);
            Library.Check(form.ConnectionStatus==lost && UiText.Translate(UiLanguage.English,lost)=="CONNECTION LOST","Stan po braku wyniku USB");
            Picture("empty");
            current=good;form.Observe(current);
            form.OpenPort=_=>new Fixture();
            Read(form);
            Library.Check(form.ConnectionStatus==connected && form.FileStatus=="BIBLIOTEKA NIEZAPISANA LOKALNIE","Stan po odbiorze");
            Picture("loaded");
            current=new(null,null);form.Observe(current);Until(()=>form.ReleaseComplete);
            Library.Check(form.ConnectionStatus==lost && form.Status==lost &&
                form.FileStatus=="BIBLIOTEKA NIEZAPISANA LOKALNIE","Utrata Volki przy otwartej bibliotece");
            foreach(var theme in Enum.GetValues<Appearance>()){
                form.Workspace.PickTheme(theme);
                form.Size=form.MinimumSize;
                Picture("small-"+theme);
            }
            form.MarkSaved();
            current=good;form.Observe(current);
            Library.Check(form.ConnectionStatus==connected && form.FileStatus=="BIBLIOTEKA ZAPISANA LOKALNIE" && !form.CanRelease,"Ponowne wykrycie bez otwarcia portu");
            Picture("saved");
        });
        using(var absent=new Desk{ProbeUsb=(_,_)=>new(null,null)}){
            absent.Show();Until(()=>!absent.ScanningUsb);
            Library.Check(absent.ConnectionStatus=="BRAK WYKRYTEJ VOLKI" && absent.Status=="GOTOWY","Start bez Volki");
            absent.Close();Until(()=>absent.IsDisposed);
        }
        Scenario(form=>{
            const string connected="VOLCA PODŁĄCZONA",lost="UTRACONO POŁĄCZENIE";
            var ports=new List<Fixture>();
            form.OpenPort=_=>{var io=new Fixture();ports.Add(io);return io;};
            Read(form);
            form.SetName(true,0,"USB test");
            var bank=form.PendingBank;
            current=null;form.Observe(current);
            Library.Check(form.ConnectionStatus==connected && form.CanRelease,"Niepełny skan rozłączył MIDI");
            current=new(null,null);
            form.NotifyUsbChange();
            Until(()=>form.ConnectionStatus==lost && form.ReleaseComplete);
            Library.Check(ports[0].closed==1 && !form.CanRelease && form.PendingBank==bank && form.Changes.Patterns[0],
                "Odłączenie usunęło edycję lub nie zwolniło portu");
            current=View(volca with{Arrival=11});
            form.NotifyUsbChange();
            Until(()=>form.ConnectionStatus==connected);
            Library.Check(!form.CanRelease && form.Status==connected && form.PendingBank==bank && ports.Count==1,
                "Powrót do tego samego gniazda sam pobrał bibliotekę");
            form.MarkSaved();Read(form);
            Library.Check(ports.Count==2 && form.CanRelease && form.Status=="POBRANO","Nowy odbiór po powrocie");
            bank=form.PendingBank;
            current=View(volca with{Parent="ROOT",Port=7,Arrival=12});
            form.NotifyUsbChange();
            Until(()=>ports[1].closed==1 && form.ReleaseComplete);
            Library.Check(form.Status==connected && form.ConnectionStatus==connected && !form.CanRelease &&
                form.PendingBank==bank && ids.Count==0 && pages.Count==0,"Bezpośrednie przepięcie do innego portu");
            current=new(null,null);form.Observe(current);
            form.CheckUsbForDownload(current);
            current=good;form.Observe(current);
            Library.Check(form.ConnectionStatus==connected && form.Status==connected && form.ReceiveLabel=="POBIERZ BIBLIOTEKĘ",
                "Po ponownym podłączeniu został błąd braku USB");
            current=fault;form.Observe(current);
            Library.Check(form.Status=="BŁĄD USB 43","Brak szczegółów awarii portu");
            current=View(volca with{Parent="ROOT",Port=3,Arrival=13});
            form.Observe(current);
            Library.Check(form.Status==connected && form.ConnectionStatus==connected && ids.Count==0 && ports.Count==2 &&
                form.PendingBank==bank,"Nie usunięto błędu starego portu");
        });
        Console.WriteLine("OK USB loss, missing scan, same port, direct switch to different hub, fresh MIDI and saved / unsaved library");
        Scenario(form=>{
            Library.Check(!form.CheckUsbForDownload(new(null,null)) && form.Status=="BRAK USB" &&
                !form.CheckUsbForDownload(new(null,null,true)) && form.CheckUsbForDownload(good) &&
                form.CheckUsbForDownload(null) && form.CheckUsbForDownload(fault) && ids.Count==0,
                "Rozpoznanie USB przed wejściem w WinMM");
            current=new(null,null);
            form.OpenPort=null;
            form.PreviousWorker=()=>throw new InvalidOperationException("Nie wolno otwierać WinMM");
            form.Observe(current);
            Read(form);
            Library.Check(form.Status=="BRAK USB" && ids.Count==0 && !form.InProgress,"Próba MIDI mimo braku USB");
        });
        Scenario(form=>{
            var stale=new Fixture{failAtSlot=2};
            int opens=0;
            form.OpenPort=_=>++opens==1?stale:new Fixture();
            Read(form);
            Library.Check(form.Status=="POBRANO" && opens==2 && stale.closed==1 && ids.Count==0 && pages.Count==0,
                "Samo ponowne otwarcie pary MIDI");
        });
        Scenario(form=>{
            int opens=0;
            var io=new Fixture();
            form.OpenPort=_=>++opens<=3?throw new IOException("Timeout"):io;
            Read(form);
            Library.Check(form.Status=="POBRANO" && opens==4 && ids.SequenceEqual([volca.Id]) &&
                reports==0 && pages.Count==0,"Restart tylko Volki");
            form.MarkSaved();
            var bank=form.PendingBank;
            current=View(volca with{Arrival=20});
            form.Observe(current);Until(()=>form.ReleaseComplete);
            Library.Check(io.closed==1 && !form.CanRelease,"Pominięto szybkie przepięcie USB");
            current=fault;form.Observe(fault);form.Observe(fault);
            Library.Check(form.Status=="BŁĄD USB 43" && !form.Recovering && pages.Count==0 && ids.Count==1 &&
                bank==form.PendingBank,"Monit lub restart przy bezczynności");
        });
        Scenario(form=>{
            current=View(volca,true);
            form.OpenPort=_=>ids.Contains(hubId)?new Fixture():throw new IOException();
            Read(form);
            Library.Check(form.Status=="POBRANO" && ids.SequenceEqual([volca.Id,hubId]) && reports==0 && pages.Count==0,
                "Samodzielny hub wymagał zgody");
        });
        Scenario(form=>{
            var completed=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            form.RestartDevice=id=>{ids.Add(id);return completed.Task;};
            form.OpenPort=_=>ids.Count==0?throw new IOException():new Fixture();
            var read=form.Transfer(true);
            Until(()=>form.Detail.Contains("klawisze.exe") || read.IsCompleted);
            Library.Check(form.Status=="RESTART VOLKI" && form.Workspace.Log.Latest.Contains("klawisze.exe") &&
                !form.Detail.Contains("reaper.exe") && pages.Count==0,"Programy tracące MIDI samej Volki");
            completed.SetResult(0);
            Until(()=>read.IsCompleted);
            read.GetAwaiter().GetResult();
            Library.Check(form.Status=="POBRANO" && ids.SequenceEqual([volca.Id]),"Ponowienie po komunikacie o przerwie MIDI");
        });
        Scenario(form=>{
            current=View(unknown,true);form.Observe(current);
            form.RestartDevice=id=>{ids.Add(id);current=good;return Task.FromResult(0);};
            form.OpenPort=_=>ids.Count>0?new Fixture():throw new IOException();
            Read(form);
            Library.Check(form.Status=="POBRANO" && ids.SequenceEqual([hubId]) && reports==0 && pages.Count==0,
                "Próba restartu nieznanego urządzenia przy kodzie 43");
        });
        Console.WriteLine("OK no MIDI menu or passive prompt, MIDI only, Volca only, solo hub, automatic read and hotplug");

        Scenario(form=>{
            form.RestartDevice=id=>{ids.Add(id);current=fault;return Task.FromResult(0);};
            form.ShowPrompt=page=>{
                pages.Add(page);
                return ClickPrompt(form,page,page.Cancel,dialog=>{
                    var expand=dialog.Controls.OfType<Panel>().Single().Controls.OfType<Button>().Single();
                    int height=dialog.Height;
                    expand.PerformClick();
                    Library.Check(expand.Text.Contains("Ukryj") && dialog.Height>=height,"Rozwinięcie szczegółów huba");
                    expand.PerformClick();
                });
            };
            Read(form);
            var prompt=pages.Single();
            Library.Check(ids.SequenceEqual([volca.Id]) && reports==1 && prompt.Text!.Contains("kod 43") &&
                prompt.Text.Contains("Klawiatura") && prompt.Text.Contains("reaper.exe") && prompt.Text.Contains("3.4") &&
                prompt.DefaultButton!.Text=="Spróbuj ponownie" && prompt.Expander!.Text!.Contains("wspólne") &&
                form.Detail.Contains("Anulowano"),"Jedno ostrzeżenie o wspólnym hubie lub anulowanie");
        });
        Scenario(form=>{
            bool ready=false;
            form.OpenPort=_=>ready?new Fixture():throw new IOException();
            form.ShowPrompt=page=>{pages.Add(page);ready=true;return page.DefaultButton!;};
            Read(form);
            Library.Check(ids.SequenceEqual([volca.Id]) && pages.Count==1 && form.Status=="POBRANO",
                "Spróbuj ponownie wykonało kolejny reset");
        });
        PromptButton Accept(PromptPage page){
            pages.Add(page);
            return page.Buttons.Single(b=>b.Text=="Restartuj cały hub");
        }
        Scenario(form=>{
            form.ShowPrompt=Accept;
            form.OpenPort=_=>ids.Contains(hubId)?new Fixture():throw new IOException();
            Read(form);
            Library.Check(ids.SequenceEqual([volca.Id,hubId]) && pages.Count==1 && reports==1 && form.Status=="POBRANO",
                "Odbiór po potwierdzonym restarcie");
        });
        Scenario(form=>{
            form.ShowPrompt=Accept;
            form.RestartDevice=id=>{
                ids.Add(id);
                current=id==hubId?good:View(volca with{Started=false,Problem=43,Arrival=15});
                return Task.FromResult(0);
            };
            form.OpenPort=_=>ids.Contains(hubId)?new Fixture():throw new IOException();
            Read(form);
            Library.Check(form.Status=="POBRANO" && ids.SequenceEqual([volca.Id,hubId]) && pages.Count==1,
                "Kod 43 po ponownej rejestracji KORG w tym samym porcie");
        });
        Scenario(form=>{
            form.ShowPrompt=page=>{current=View(volca,true);return Accept(page);};
            Read(form);
            Library.Check(ids.SequenceEqual([volca.Id]) && pages.Count==1 && form.Detail.Contains("Zmieniły"),
                "Zmiana listy gniazd przed restartem");
        });
        Scenario(form=>{
            int detailed=0;
            form.ProbeUsb=(_,details)=>details && ++detailed==1?View(volca,true):good;
            Read(form);
            Library.Check(ids.SequenceEqual([volca.Id]) && pages.Count==0 && form.Detail.Contains("Zmieniły"),
                "Nowe urządzenie przed automatycznym restartem");
        });
        Scenario(form=>{
            current=View(volca,power:PortPower.Individual);
            form.ShowPrompt=Accept;
            form.ReadAudioClients=_=>throw new IOException();
            Read(form);
            Library.Check(ids.SequenceEqual([volca.Id,hubId]) && pages.Single().Text!.Contains("niedostępna") &&
                pages.Single().Text!.Contains("reaper.exe") && pages.Single().Expander!.Text!.Contains("osobne") && form.Status=="BŁĄD ODBIORU","Zapętlenie odzyskiwania");
        });
        Console.WriteLine("OK one skinned shared-hub prompt, cancel, retry without USB, consent, changed devices and limited recovery");
        Scenario(form=>{
            foreach(var bad in new UsbView?[]{new(null,null,true),null,new(null,null),View(volca with{Port=3}),
                View(unknown with{Port=4}),View(volca with{Arrival=999})}){
                current=bad;
                Read(form);
            }
            Library.Check(ids.Count==0 && pages.Count==0,"Niejednoznaczny port USB");
        });
        Scenario(form=>{
            form.OpenPort=_=>throw new PortBusyException();Read(form);
            Library.Check(form.Status=="PORT MIDI ZAJĘTY","Druga aplikacja VolcaDesk");
            form.OpenPort=_=>throw new InvalidDataException();Read(form);
            form.OpenPort=_=>throw new IOException("Slot 002",new VolcaBusyException());Read(form);
            Library.Check(ids.Count==0 && pages.Count==0,"Reset przy błędzie danych lub zajętym sekwencerze");
        });
        Scenario(form=>{
            form.RestartDevice=id=>{ids.Add(id);return Task.FromResult(5);};
            Read(form);
            Library.Check(form.Detail.Contains("kod 5") && form.Status=="SPRAWDŹ MIDI","Błąd systemowy");
            form.RestartDevice=id=>{ids.Add(id);throw new System.ComponentModel.Win32Exception(1223);};
            Read(form);
            Library.Check(form.Detail.Contains("Anulowano") && ids.SequenceEqual([volca.Id,volca.Id]) && pages.Count==0,"Odmowa UAC");
        });
        Scenario(form=>{
            form.RecoveryLimitMs=1;
            form.PreviousWorker=()=>ids.Count==0;
            form.OpenPort=_=>new Fixture();
            var blocked=form.Transfer(true);
            Until(()=>{form.CheckDeadline();return !form.Busy && !form.Recovering && blocked.IsCompleted;});
            Library.Check(ids.Count==0 && pages.Count==0 && form.Status=="PORT MIDI ZAJĘTY" &&
                form.ConnectionStatus=="USB OK • BŁĄD MIDI","Restart nad aktywnym modułem lub błędna stopka");
            form.PreviousWorker=()=>false;
            Read(form);
            Library.Check(form.Status=="POBRANO" && form.ConnectionStatus=="VOLCA PODŁĄCZONA","Ponowienie po zwolnieniu portu");
        });
        foreach(bool other in new[]{true,false}){
            Scenario(form=>{
                int opens=0;
                form.PreviousWorker=()=>opens==0 || ids.Count>0?false:other?throw new PortBusyException():true;
                form.OpenPort=_=>++opens==1?new Fixture{failIdentity=true}:new Fixture();
                Read(form);
                Library.Check(ids.Count==0 && opens==1 && form.Status==(other?"PORT MIDI ZAJĘTY":"SPRAWDŹ MIDI"),
                    "Blokada własnego modułu i druga kopia programu");
            });
        }
        Scenario(form=>{
            var late=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            form.RestartLimitMs=30;
            form.RestartDevice=id=>{ids.Add(id);return late.Task;};
            Read(form);
            Library.Check(form.Status=="RESTART W TLE" && !form.Recovering,"Oczekiwanie na Windows blokuje okno");
            Read(form);
            form.OpenPort=_=>new Fixture();
            Read(form);
            late.SetResult(0);
            Until(()=>form.Workspace.Log.Latest.Contains("zakończył restart"));
            Library.Check(form.Status=="POBRANO" && ids.Count==1 && pages.Count==0,"Równoległy restart albo utrata wyniku odbioru");
        });
        foreach(var exit in new[]{"Esc","panel","menu","limit"}){
            Scenario(form=>{
                var delayed=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                form.RestartDevice=id=>{ids.Add(id);return delayed.Task;};
                if(exit=="limit")form.RepairLimitMs=200;
                var first=form.Transfer(true);
                Until(()=>ids.Count>0 && form.Recovering);
                Library.Check(form.ReceiveLabel=="PRZERWIJ NAPRAWĘ","Nieaktywna naprawa");
                if(exit=="Esc")form.Workspace.Patterns.Press(Keys.Escape);
                if(exit=="panel")form.Workspace.Samples.ClickReceive();
                if(exit=="menu")form.Workspace.BankCommand("Przerwij naprawę");
                Until(()=>first.IsCompleted);first.GetAwaiter().GetResult();
                Library.Check(!form.InProgress && form.ReceiveLabel=="SPRÓBUJ PONOWNIE" &&
                    form.Status==(exit=="limit"?"LIMIT NAPRAWY":"PRZERWANO NAPRAWĘ"),"Anulowanie "+exit);
                form.OpenPort=_=>new Fixture();
                Read(form);
                delayed.SetResult(0);
                Until(()=>form.Workspace.Log.Latest.Contains("zakończył restart"));
                Library.Check(form.Status=="POBRANO" && ids.Count==1 && form.CanRelease,"Spóźniony restart po "+exit);
            });
        }
        Scenario(form=>{
            form.ConnectLimitMs=30;form.RecoveryLimitMs=30;
            using var entered=new ManualResetEventSlim();
            form.OpenPort=ct=>{entered.Set();ct.WaitHandle.WaitOne(3000);ct.ThrowIfCancellationRequested();throw new IOException();};
            var read=form.Transfer(true);
            Until(()=>entered.IsSet);
            form.PortStage("2 ms  Liczę wejścia MIDI");
            Until(()=>{form.CheckDeadline();return read.IsCompleted && !form.InProgress;});
            Library.Check(form.Status=="TIMEOUT MIDI" && ids.Count==0 && pages.Count==1 &&
                pages[0].Text!.Contains("Windows nie zakończył otwierania MIDI"),"Brak wczesnego monitu lub restart bez zgody");
        });
        Scenario(form=>{
            int opens=0;
            bool stalled=false;
            form.PreviousWorker=()=>stalled;
            form.OpenPort=_=>{opens++;stalled=true;throw new PortOpenTimeoutException();};
            Read(form);
            Library.Check(form.Status=="TIMEOUT MIDI" && opens==1 && form.CheckWorkerRelease() &&
                form.Status=="WINDOWS ZWALNIA MIDI" && !form.InProgress,"Powtórne otwarcie lub brak informacji o blokadzie");
            Read(form);
            Library.Check(opens==1 && ids.Count==0 && pages.Count==1,"Restart przy zatrzymanym procesie lub ponowny monit");
            current=new(null,null);form.Observe(current);
            stalled=false;
            Library.Check(!form.CheckWorkerRelease() && form.Status=="UTRACONO POŁĄCZENIE","Zakończenie starego modułu zasłoniło utratę USB");
            current=good;form.Observe(good);
            form.OpenPort=_=>new Fixture();
            Read(form);
            Library.Check(form.Status=="POBRANO" && form.CanSave && ids.Count==0,"Brak odbioru po powrocie USB");
        });
        foreach(string choice in new[]{"retry","reset","changed","solo","passive","active","repeat"}){
            Scenario(form=>{
                int opens=0;
                if(choice=="solo")current=View(volca,true);
                form.OpenPort=_=>++opens==1 || choice=="repeat"?throw new PortOpenTimeoutException():new Fixture();
                form.PreviousWorker=()=>choice=="active" && opens>0;
                form.ShowPrompt=page=>{
                    pages.Add(page);
                    Library.Check(page.Text!.Contains("Windows nie zakończył otwierania MIDI") &&
                        page.Text.Contains("Klawiatura") && page.Text.Contains("reaper.exe") && ids.Count==0,
                        "Błędny powód, brak klientów lub reset przed potwierdzeniem");
                    if(choice=="changed")current=View(volca with{Arrival=999});
                    return page.Buttons[choice is "retry" or "repeat"?0:1];
                };
                if(choice=="passive"){var task=form.Transfer();Until(()=>task.IsCompleted);}
                else Read(form);
                bool success=choice is "reset" or "retry";
                Library.Check(pages.Count==(choice is "solo" or "passive"?0:1) &&
                    (choice=="reset"?ids.SequenceEqual([hubId]):ids.Count==0) &&
                    opens==(success || choice=="repeat"?2:1) && form.CanSave==success,
                    "Monit po pierwszym zastoju MIDI: "+choice);
            });
        }
        Console.WriteLine("OK early shared hub prompt, retry, consent, changed devices, active worker, no loop or passive restart");
        Console.WriteLine("OK first MIDI stall, recovery timeout, Esc, menu and panel cancellation, no duplicate restart");
        Console.WriteLine("OK no reset on invalid data, ambiguity or busy sequencer, UAC, MIDI timeout, pending Windows restart");
    }
}
