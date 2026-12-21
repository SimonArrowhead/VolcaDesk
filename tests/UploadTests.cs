namespace VolcaDesk;

sealed partial class SampleWindow {
    internal bool SendEnabled=>HitBody(SendButton.Left+SendButton.Width/2,SendButton.Top+SendButton.Height/2)==SendId;
    internal void ClickSendEdge()=>Mouse(SendButton.Left+3,SendButton.Top+SendButton.Height/2);
    internal void CheckSendMargin(string? preview){
        var old=Bounds;
        int first=First;
        foreach(float scale in new[]{.7f,1f,1.25f}){
            Size=SizeAt(scale);
            var button=SendButton;
            int x=button.Left+button.Width/2;
            int gap=(int)Math.Round(button.Top*ScaleUI)-(int)Math.Round(PanelBottom*ScaleUI);
            Library.Check(ReadButton.Left>18 && ReadButton.Right<button.Left && ReadButton.Top==button.Top &&
                HitBody(ReadButton.Left+5,button.Top)==ReceiveId && HitBody(ReadButton.Right,button.Top)==0,
                "Pobieranie obok wysyłki przy skali "+scale);
            Library.Check(gap>=2 && button.Top-PanelBottom==4 && H-3-button.Bottom==4 &&
                HitBody(x,button.Top-1)==0 && HitBody(x,button.Top)==SendId &&
                HitBody(x,button.Bottom)==0,"Odstęp i pole przycisku wysyłki przy skali "+scale);
            ScrollTo(Last);
            Library.Check(HitBody(75,59+20*Rows-5)==200 && 59+20*Rows<=RowsBottom,
                "Ostatni slot zasłonięty stopką");
            if(preview!=null && scale==.7f){
                using var image=new Bitmap(Width,Height);
                DrawToBitmap(image,ClientRectangle);
                image.Save(Path.ChangeExtension(preview,"send-small.png"));
            }
        }
        Bounds=old;ScrollTo(first);
    }
}

sealed partial class PatternWindow {
    internal void SendFromMenu(bool enabled){
        Library.Check(Enumerable.Range(0,W).All(x=>HitBody(x,H-16)==0),"Aktywny przycisk wysyłki pod patternami");
        RightClickName(66,TopRow+5);
        Library.Check(patternMenu.Visible && sendPatterns.Available && sendPatterns.Enabled==enabled &&
            sendPatterns.Text=="Wyślij zmienione patterny do Volki…","Menu wysyłki zmienionych patternów");
        if(enabled)sendPatterns.PerformClick();
        patternMenu.Close();Application.DoEvents();
    }
}

static partial class Tests {
    sealed class RecordingVolca(Fixture fixture):IWriter {
        readonly PortHost.WriteFilter filter=new();
        readonly Dictionary<int,byte[]> pending=new();
        internal readonly List<(int Cmd,int Slot)> Messages=[];
        internal int RejectAt=-1,CorruptAt=-1;
        internal Action? OnWritten;
        internal int Status=0x25;
        public void Dispose()=>fixture.Dispose();
        public byte[] Query(byte[] request,int timeoutMs,CancellationToken cancel){
            Library.Check(!filter.NeedsData,"Odczyt przed 4F");
            return fixture.Query(request,timeoutMs,cancel);
        }
        public byte[] Write(byte[] data,int timeoutMs){
            Library.Check(!PortHost.Allowed(data) && filter.Accept(data),"Niepoprawna ramka zapisu");
            int cmd=data[6],i=cmd==0x4d?data[7]:data[7]+128*data[8];
            byte[] request=Protocol.Request(3,cmd-48,i);
            Library.Check(request[2]==data[2],"Kanał");
            Messages.Add((cmd,i));
            byte[] ack=[..data[..6],(byte)(Messages.Count==RejectAt?Status:0x23),247];
            filter.Reply(data,ack);
            if(ack[6]!=0x23)return ack;
            if(cmd==0x4d)fixture.source.Patterns[i]=Protocol.Parse(request,data,7936,i);
            if(cmd==0x4e){
                var h=Protocol.Parse(request,data,32,i);
                if(BitConverter.ToUInt32(h,24)==0)fixture.source.Slots[i]=Library.EmptySlot();
                else pending[i]=h;
            }
            if(cmd==0x4f){
                var h=pending[i];
                byte[] audio=Protocol.Parse(request,data,BitConverter.ToInt32(h,24)*2,i);
                if(Messages.Count==CorruptAt)audio[^1]^=1;
                fixture.source.Slots[i]=new(Library.Name(h,0,24),BitConverter.ToUInt16(h,28),BitConverter.ToUInt16(h,30),audio);
                pending.Remove(i);
            }
            OnWritten?.Invoke();
            return ack;
        }
    }

    static void LibrarySendTests(string? preview){
        using var io=Example();
        var wire=new RecordingVolca(io);
        string option="Anuluj",heading="",notice="";
        int prompts=0;
        using var form=new Desk{
            OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
            ShowPrompt=p=>{
                prompts++;heading=p.Heading??"";notice=p.Text??"";
                Library.Check(p.DefaultButton?.Text=="Anuluj","Domyślną opcją wysyłki powinno być anulowanie");
                return p.Buttons.Single(b=>b.Text==option);
            }
        };
        form.Show();Application.DoEvents();
        var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        var ws=form.Workspace;
        var panel=ws.Editor;
        var samples=ws.Samples;
        Library.Check(!samples.SendEnabled,"Wysyłka aktywna tuż po odczycie");
        ws.Patterns.SelectPattern(12);
        panel.DrawSteps(3,3);
        Library.Check(samples.SendEnabled && form.CanSend(true) && !form.CanSend(false),"Przycisk Biblioteki po edycji samego patternu");
        panel.Press(Keys.Control|Keys.Z);
        Library.Check(!samples.SendEnabled && !form.Changes.Any,"Wysyłka aktywna po cofnięciu ostatniej zmiany");
        panel.DrawSteps(3,3);
        if(preview!=null){
            using var image=new Bitmap(samples.Width,samples.Height);
            samples.DrawToBitmap(image,samples.ClientRectangle);
            image.Save(Path.ChangeExtension(preview,"send-pattern-only.png"));
        }
        void ClickSend(string choice){
            option=choice;
            samples.Mouse(-100,-15);
            Until(()=>!form.Sending);
        }
        ClickSend("Anuluj");
        Library.Check(prompts==1 && heading=="Zapisać patterny w Volce?" && notice.Contains("13") &&
            samples.SendEnabled && wire.Messages.Count==0,"Anulowanie wysyłki patternu 13 z Biblioteki");
        ClickSend("Wyślij do Volki");
        Library.Check(wire.Messages.SequenceEqual(new[]{(0x4d,12)}) && !samples.SendEnabled && !form.Changes.Any &&
            io.source.Patterns[12].SequenceEqual(form.PendingBank!.Patterns[12]),"Zapis samego patternu 13 z Biblioteki");
        panel.DrawSteps(4,4,true);
        form.SetName(false,5,"Snare 5");
        ClickSend("Wyślij patterny");
        Library.Check(heading=="Co zapisać w Volce?" && notice.Contains("005") && notice.Contains("13") &&
            wire.Messages.Count==2 && wire.Messages[^1]==(0x4d,12) && form.CanSend(false) && !form.CanSend(true) &&
            samples.SendEnabled,"Po wysłaniu patternów pozostaje zmieniony sampel");
        ClickSend("Wyślij do Volki");
        Library.Check(wire.Messages.Skip(2).SequenceEqual(new[]{(0x4e,5),(0x4f,5)}) && !samples.SendEnabled &&
            !form.Changes.Any && io.source.Slots[5].Name=="Snare 5","Zapis pozostałego sampla z Biblioteki");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK library button after pattern edit, undo, cancel, pattern-only, mixed groups, sample-only and readback");
    }

    static void SendAllTests(){
        using var io=Example();
        var wire=new RecordingVolca(io);
        using var form=new Desk{OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null};
        form.Show();Application.DoEvents();
        void Wait(Task task){Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
        Wait(form.Transfer());
        var samples=form.Workspace.Samples;
        var patterns=form.Workspace.Patterns;
        int questions=0,errors=0;
        const string all="Wyślij wszystko",single="Wyślij do Volki";
        string choice="Anuluj",notice="";
        bool native=false;
        form.ShowPrompt=page=>{
            notice=page.Text??"";
            if(page.Buttons.Count==1){errors++;return page.Buttons[0];}
            questions++;
            Library.Check(page.DefaultButton?.Text=="Anuluj","Domyślnie anuluj wysyłkę");
            if(page.Heading=="Co zapisać w Volce?")
                Library.Check(page.Buttons.Select(b=>b.Text).SequenceEqual(["Wyślij sample","Wyślij patterny",all,"Anuluj"]),
                    "Cztery wybory dla dwóch grup");
            else Library.Check(page.Buttons.All(b=>b.Text!=all),"Dodatkowy wybór tylko przy obu grupach");
            var answer=page.Buttons.Single(b=>b.Text==choice);
            if(!native)return answer;
            return ClickPrompt(form,page,answer);
        };
        void Send(string option){
            choice=option;
            Wait(form.SendChanges());
        }
        form.SetName(false,5,"Snare A");form.SetName(true,8,"Beat A");
        int identities=io.identifications;
        Send("Anuluj");
        Library.Check(io.identifications==identities && wire.Messages.Count==0 && notice.Contains("005") &&
            notice.Contains("09") && notice.Contains(all),"Anulowanie przed MIDI i numery obu grup");
        // Konflikt w ostatniej pozycji nie może dopuścić do nadpisania sampla.
        var original=io.source.Patterns[8];
        io.source.Patterns[8]=original.ToArray();
        io.source.Patterns[8][16]=(byte)'Z';
        Send(all);
        Library.Check(errors==1 && notice.Contains("Pattern 09") && wire.Messages.Count==0 &&
            form.CanSend(false) && form.CanSend(true),"Konflikt patternu wykryty przed wysłaniem sampla");
        io.source.Patterns[8]=original;
        identities=io.identifications;
        int before=questions;
        choice=all;native=true;
        samples.Mouse(-100,-15);Until(()=>!form.Sending);
        native=false;
        Library.Check(questions==before+1 && io.identifications==identities+1 &&
            wire.Messages.SequenceEqual(new[]{(0x4e,5),(0x4f,5),(0x4d,8)}) &&
            form.Status=="WYSŁANO ZMIANY" && form.Detail.Contains("2 z 2") && form.TransferStep==216 &&
            !samples.SendEnabled && !form.Changes.Any && io.source.Slots[5].Name=="Snare A" &&
            io.source.PatternName(8)=="Beat A","Jeden monit, jedna sesja i potwierdzone obie grupy");

        form.SetName(false,1,"Hit");form.SetName(true,1,"Verse A");form.SetName(true,7,"Verse B");
        wire.RejectAt=wire.Messages.Count+4;
        Send(all);
        Library.Check(errors==2 && notice.Contains("Pattern 08") && notice.Contains("mogła już zapisać") && form.Detail.Contains("2 z 3") &&
            !form.CanSend(false) && form.Changes.Indices(true).SequenceEqual([7]) && form.TransferStep==144,
            "Po odmowie drugiego patternu pozostaje tylko jego gwiazdka");
        int written=wire.Messages.Count;
        wire.RejectAt=-1;Send(single);
        Library.Check(!form.Changes.Any && wire.Messages.Count==written+1 && wire.Messages[^1]==(0x4d,7),
            "Ponowienie nie wysyła zatwierdzonej grupy");

        form.SetName(false,4,"Hat A");form.SetName(true,2,"Beat B");
        using var sent=new ManualResetEventSlim();
        using var resume=new ManualResetEventSlim();
        wire.OnWritten=()=>{sent.Set();resume.Wait(4000);};
        choice=all;
        var interrupted=form.SendChanges();
        Until(()=>sent.IsSet);form.Press(Keys.Escape);resume.Set();Wait(interrupted);
        wire.OnWritten=null;
        Library.Check(form.Status=="PRZERWANO" && wire.Messages[^1]==(0x4f,4) && !form.CanSend(false) &&
            form.CanSend(true) && form.TransferStep==108,"Esc dokończył sampel i wstrzymał patterny");
        form.SetName(false,3,"Hat B");
        wire.CorruptAt=wire.Messages.Count+2;
        Send(all);
        Library.Check(errors==3 && form.CanSend(false) && form.CanSend(true) && wire.Messages[^1]==(0x4f,3) &&
            notice.Contains("Slot 003") && notice.Contains("różnią"),"Brak wysyłki patternów po błędnej weryfikacji PCM");
        wire.CorruptAt=-1;
        io.source.Slots[3]=form.PendingBank!.Slots[3];
        written=wire.Messages.Count;
        Send(all);
        Library.Check(!form.Changes.Any && wire.Messages.Count==written+1 && wire.Messages[^1]==(0x4d,2),
            "Zgodny przy ponowieniu sampel nie jest nadpisywany ponownie");
        choice="Usuń z biblioteki";
        form.DeleteSlot(199);patterns.SelectPattern(0);patterns.Press(Keys.Delete);
        Send(all);
        Library.Check(notice.Contains("199") && notice.Contains("01") && notice.Split("do wyczyszczenia").Length==3 &&
            wire.Messages[^2]==(0x4e,199) && wire.Messages[^1]==(0x4d,0) && !form.Changes.Any,
            "Wspólny monit wymienia oba usunięcia");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK Send all, skinned dialog, one session, preflight, samples before patterns, partial failure, Esc, retry, clear");
    }

    static void UploadTests(string? preview){
        LibrarySendTests(preview);
        SendAllTests();
        using var io=Example();
        var wire=new RecordingVolca(io);
        var guard=new PortHost.WriteFilter();
        var item=io.source.Slots[157];
        var header=Protocol.Dump(3,0x4e,157,Protocol.Header(item));
        var sound=Protocol.Dump(3,0x4f,157,item.Pcm);
        var pattern=Protocol.Dump(3,0x4d,15,io.source.Patterns[15]);
        Library.Check(!guard.Accept(sound) && !guard.Accept(header[..^1]) && !guard.Accept([..header[..7],72,1,..header[9..]]) &&
            !guard.Accept([..header[..10],128,..header[11..]]) && !guard.Accept([..pattern[..7],16,..pattern[8..]]) &&
            !guard.Accept([..pattern[..9],0,..pattern[10..]]) && !guard.Accept([..pattern[..6],0x41,..pattern[7..]]) &&
            guard.Accept(pattern) && guard.Accept(header) && guard.NeedsData,"Filtr 4D i 4E");
        Library.Check(!guard.Accept(pattern) && !guard.Accept([..sound[..7],0,..sound[8..]]) &&
            !guard.Accept([..sound[..2],50,..sound[3..]]) && !guard.Accept([..sound[..^2],247]) && guard.Accept(sound),
            "4F musi pasować do długości, slotu i kanału 4E");
        guard.Reply(sound,[..sound[..6],0x23,247]);
        Library.Check(!guard.NeedsData && !guard.Accept(sound),"Powtórne dane bez nagłówka");
        using(var clone=Example()){
            foreach(int status in new[]{0x24,0x26,0x21}){
                var fail=new RecordingVolca(clone){Status=status,RejectAt=1};
                try{Protocol.WriteOne(fail,3,clone.source,false,157);throw new Exception("Niedozwolony status uznany za ACK");}
                catch(Exception e) when(e is IOException or InvalidDataException){}
                Library.Check(fail.Messages.Count==1,"Wysłano PCM mimo braku potwierdzenia nagłówka");
            }
            var empty=Library.Empty();
            var changes=new DeviceChanges();changes.Reset(empty,true);
            var tooBig=empty.Changed(20,new Slot("test",1000,16384,new byte[DiskClip.Limit]));
            var local=new RecordingVolca(clone);
            try{Upload.Run([new(tooBig,false,[20])],local,changes,_=>{},default);throw new Exception("Zignorowano pozostałe sample na Volce");}
            catch(InvalidDataException){}
            Library.Check(local.Messages.Count==0,"Nadpisanie dodatkowych slotów z nowego banku");
            var small=empty.Changed(20,item);
            Upload.Run([new(small,false,[20])],local,changes,_=>{},default);
            Library.Check(local.Messages.SequenceEqual(new[]{(0x4e,20),(0x4f,20)}) && clone.source.Slots[0].Pcm.Length>0,
                "Nowy bank ma zachować pozostałe pozycje");
        }
        string option="Anuluj",last="";
        int errors=0,questions=0;
        using var form=new Desk{
            OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
            ShowPrompt=p=>{
                last=p.Text??"";
                if(p.Buttons.Count==1){errors++;return p.Buttons[0];}
                questions++;
                return p.Buttons.Single(b=>b.Text==option);
            }
        };
        form.Show();Application.DoEvents();
        var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        var ws=form.Workspace;
        var samples=ws.Samples;var patterns=ws.Patterns;
        var bank=form.PendingBank!;
        void Send(bool p){
            var t=form.SendChanges(p);Until(()=>t.IsCompleted);t.GetAwaiter().GetResult();
        }
        Library.Check(!form.CanSend(true) && !form.CanSend(false),"Bank po odczycie nie ma zmian");
        patterns.SendFromMenu(false);
        form.SwapSlots(1,5);
        Library.Check(form.CanSend(true) && form.CanSend(false),"Oba zakresy po zamianie slotów");
        samples.CheckSendMargin(preview);
        if(preview!=null){
            var saved=ws.Theme;
            foreach(var theme in Enum.GetValues<Appearance>()){
                ws.PickTheme(theme);
                using var image=new Bitmap(samples.Width,samples.Height);
                samples.DrawToBitmap(image,samples.ClientRectangle);
                image.Save(Path.ChangeExtension(preview,$"send-{theme}.png"));
            }
            ws.PickTheme(saved);
        }
        samples.Mouse(-100,-15);
        Library.Check(questions==1 && wire.Messages.Count==0 && last.Contains("001") && last.Contains("005") &&
            last.Contains("Patterny") && samples.SendEnabled,"Anulowanie wysyłki sampli i patternów");
        option="Wyślij sample";
        samples.ClickSendEdge();Until(()=>!form.Sending);
        Library.Check(wire.Messages.SequenceEqual(new[]{(0x4e,5),(0x4f,5),(0x4e,1),(0x4f,1)}) &&
            form.CanSend(true) && !form.CanSend(false) && !ws.Wave.IsEdited(1) &&
            io.source.Patterns[0].SequenceEqual(bank.Patterns[0]) && io.source.Slots[5].Pcm.SequenceEqual(bank.Slots[1].Pcm),
            "Wysłanie wyłącznie zmienionych sampli, najpierw zmniejszany slot. "+last);
        int count=form.Changes.Indices(true).Length;
        patterns.Mouse(-167,-16);
        Library.Check(!form.Sending && wire.Messages.Count==4 && form.CanSend(true),"Kliknięcie starej stopki patternów");
        option="Wyślij do Volki";
        patterns.SendFromMenu(true);Until(()=>!form.Sending);
        Library.Check(wire.Messages.Skip(4).All(m=>m.Cmd==0x4d) && wire.Messages.Count==4+count &&
            !form.Changes.Any && form.FileStatus=="BIBLIOTEKA NIEZAPISANA LOKALNIE" && !form.CanSend(true) &&
            io.source.Patterns[0].SequenceEqual(form.PendingBank!.Patterns[0]),"Zapis patternów niezależny od pliku. "+last);
        int written=wire.Messages.Count;
        option="Anuluj";patterns.Press(Keys.Delete);
        Library.Check(!form.Changes.Any,"Anulowanie czyszczenia patternu");
        option="Usuń z biblioteki";
        patterns.Press(Keys.Delete);
        Library.Check(form.CanSend(true) && Library.PatternEmpty(form.PendingBank!.Patterns[0]) &&
            form.PendingBank.Patterns[1].SequenceEqual(io.source.Patterns[1]) && wire.Messages.Count==written,
            "Usuń pattern lokalnie, inne pozycje bez zmian");
        option="Wyślij do Volki";Send(true);
        Library.Check(Library.PatternEmpty(io.source.Patterns[0]) && last.Contains("wyczyszczenia") && wire.Messages.Count==written+1,
            "Wysłanie pustego patternu");
        option="Usuń z biblioteki";form.DeleteSlot(199);
        option="Wyślij do Volki";Send(false);
        Library.Check(wire.Messages[^1]==(0x4e,199) && io.source.Slots[199].Pcm.Length==0 && wire.Messages.Count==written+2,
            "Usunięcie nagrania wymaga tylko 4E");
        void Edit(int slot){
            form.SelectSound(false,slot);
            var range=ws.Wave.Range(slot);
            ws.Wave.Change(slot,range with{Level=31000,Speed=19321,Start=15});
        }
        Edit(127);Edit(128);
        wire.RejectAt=wire.Messages.Count+3;
        Send(false);
        Library.Check(form.Status=="BŁĄD WYSYŁKI" && last.Contains("brak miejsca") && errors==1 && !ws.Wave.IsEdited(127) &&
            ws.Wave.IsEdited(128) && form.PendingBank!.Slots[128].Speed==19321 && io.source.Slots[127].Level==31000,
            "Częściowy zapis z odmową 25. "+last);
        wire.RejectAt=-1;
        Send(false);
        Library.Check(!form.Changes.Any && wire.Messages[^1]==(0x4f,128),"Ponowienie tylko oczekującej pozycji");
        Edit(157);
        wire.CorruptAt=wire.Messages.Count+2;
        Send(false);
        Library.Check(last.Contains("różnią") && errors==2 && ws.Wave.IsEdited(157),"Błędny odczyt po ACK nie potwierdza zapisu");
        var modified=ws.Wave.Range(157);
        ws.Wave.Press(Keys.Control|Keys.Z);
        Library.Check(ws.Wave.IsEdited(157),"Cofnięcie lokalne nie może potwierdzić nieznanego stanu Volki");
        ws.Wave.Change(157,modified);
        written=wire.Messages.Count;
        Send(false);
        Library.Check(wire.Messages.Count==written && last.Contains("zmieniono na Volce") && errors==3,
            "Wykrycie konfliktu przed zapisem");
        io.source.Slots[157]=bank.Slots[157];Send(false);
        Library.Check(!form.Changes.Any,"Potwierdzenie zgodnej wersji po usunięciu konfliktu");
        Edit(3);Edit(4);
        using var sent=new ManualResetEventSlim();
        using var resume=new ManualResetEventSlim();
        wire.OnWritten=()=>{sent.Set();resume.Wait(4000);};
        var part=form.SendChanges(false);
        Until(()=>sent.IsSet);
        form.Press(Keys.Escape);resume.Set();
        Until(()=>part.IsCompleted);part.GetAwaiter().GetResult();
        Library.Check(form.Status=="PRZERWANO" && wire.Messages[^1]==(0x4f,3) && ws.Wave.IsEdited(4) && !ws.Wave.IsEdited(3),
            "Esc nie może przerwać między nagłówkiem a PCM");
        wire.OnWritten=null;
        form.SwapSlots(2,7);
        var slot=form.PendingBank!.Slots[4];
        long remaining=DiskClip.Limit-form.PendingBank.Size+slot.Pcm.Length;
        var tooLong=slot with{Pcm=new byte[remaining+2]};
        form.SelectSound(false,4);
        Library.Check(form.EditSlot(4,tooLong,0) && form.PendingBank.Size==DiskClip.Limit+2,
            "Przygotowanie banku o jedną próbkę ponad limit");
        questions=0;written=wire.Messages.Count;
        samples.ClickSendEdge();patterns.SendFromMenu(false);Send(false);Send(true);
        Library.Check(!form.CanSend(true) && !form.CanSend(false) && questions==0 && wire.Messages.Count==written,"Limit musi blokować obie wysyłki");
        ws.Explorer.Hide();
        ws.Preview(preview,"overflow");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK guarded 4D/4E/4F, two independent uploads, readback, deletions, partial failure, conflicts, cancel, overflow");
    }
}
