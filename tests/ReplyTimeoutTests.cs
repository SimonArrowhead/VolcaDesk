namespace VolcaDesk;

static partial class Tests {
    static void CheckReplyPipe(){
        byte[] identify=[240,66,80,0,45,247];
        foreach(var mode in new[]{"ok","silent","truncated","write","header"}){
            using var input=new MemoryStream();
            using var output=new MemoryStream();
            using var send=new BinaryWriter(input);
            using var read=new BinaryReader(output);
            void Send(byte[] packet,bool write=false){
                send.Write(write?-packet.Length:packet.Length);
                send.Write(2200);send.Write(packet);
            }
            Send(identify);
            if(mode=="write")Send(Protocol.Dump(2,0x4e,9,new byte[32]),true);
            else if(mode=="header")Send(Protocol.Request(2,0x1e,5));
            else Send(identify);
            send.Write(0);send.Flush();input.Position=0;
            int queries=0;
            bool rejected=false;
            try{
                PortHost.Serve(new BinaryReader(input),new BinaryWriter(output),(packet,ms,writing)=>{
                    queries++;
                    Library.Check(!writing && packet.SequenceEqual(identify),"Złe ponowienie zapytania");
                    if(mode=="ok" && queries==2)return [1,2,3];
                    throw new PortHost.ReplyTimeout(mode=="truncated"?7:0);
                });
            }catch(InvalidDataException){rejected=true;}
            output.Position=0;
            for(int i=1;i<=queries;i++){
                try{
                    byte[] data=Receiver.ReadReply(read,identify);
                    Library.Check(mode=="ok" && i==2 && data.SequenceEqual(new byte[]{1,2,3}),"Brak kodu timeout");
                }catch(MidiReplyTimeoutException e){
                    Library.Check(e.Identity && e.Received==(mode=="truncated"?7:0),"Utracony rozmiar odpowiedzi");
                }
            }
            Library.Check(queries==(mode is "ok" or "silent"?2:1) && rejected==(mode is "header" or "write") &&
                output.Position==output.Length,"Filtr ponowienia modelu: "+mode);
        }
    }

    sealed class TimeoutWire(RecordingVolca wire,string mode):IWriter {
        internal int Identities;
        byte previousEcho;
        public void Dispose()=>wire.Dispose();
        public byte[] Query(byte[] request,int timeoutMs,CancellationToken cancel){
            if(request.Length==6){
                Identities++;
                if(mode=="stale"){
                    if(Identities==1){
                        previousEcho=request[4];
                        throw new MidiReplyTimeoutException(request,0);
                    }
                    var late=wire.Query(request,timeoutMs,cancel);
                    late[5]=previousEcho;
                    return late;
                }
                if(mode=="partial")throw new MidiReplyTimeoutException(request,7);
                if(mode=="silent" || mode=="retry" && Identities==1 || mode=="manual" && Identities<=2)
                    throw new MidiReplyTimeoutException(request,0);
            }else if(mode=="header" && request[6]==0x1e && request[7]==29 && request[8]==1)
                throw new MidiReplyTimeoutException(request,12);
            return wire.Query(request,timeoutMs,cancel);
        }
        public byte[] Write(byte[] data,int timeoutMs){
            byte[] answer=wire.Write(data,timeoutMs);
            if(mode=="ack")throw new MidiReplyTimeoutException(data,0);
            return answer;
        }
    }

    static void ReplyTimeoutTests(string path,UsbNode device){
        CheckReplyPipe();
        foreach(var mode in new[]{"retry","silent","partial","stale","cancel"}){
            using var fixture=new Fixture();
            using var session=new MidiSession();
            using var cancel=new CancellationTokenSource();
            var wire=new TimeoutWire(new RecordingVolca(fixture),mode=="cancel"?"retry":mode);
            int opens=0,retries=0;
            bool done=false;
            try{
                var bank=session.Receive(()=>{opens++;return wire;},r=>{
                    if(r.Operation!="PONOWIENIE 2/2")return;
                    retries++;
                    if(mode=="cancel")cancel.Cancel();
                },cancel.Token,delay:1);
                done=bank.Used==5 && bank.Patterns.Count==16;
            }catch(MidiReplyTimeoutException) when(mode is "silent" or "partial"){}
            catch(InvalidDataException) when(mode=="stale"){}
            catch(OperationCanceledException) when(mode=="cancel"){}
            Library.Check(done==(mode=="retry") && opens==1 && retries==(mode=="partial"?0:1) &&
                wire.Identities==(mode is "partial" or "cancel"?1:2) && fixture.headers.Sum()==(done?200:0),
                "Ponowienie pierwszego odczytu: "+mode);
        }
        Console.WriteLine("OK download on same MIDI pair, fresh echo, reject stale or partial response, stop on Esc");
        void Wait(Task task){Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
        foreach(var mode in new[]{"retry","silent","partial","header","ack","manual"}){
            using var fixture=new Fixture();
            var sent=new RecordingVolca(fixture);
            var wire=new TimeoutWire(sent,mode);
            int prompts=0,opens=0,errors=0;
            using var form=new Desk{
                ProbeUsb=(_,_)=>new(device,null),OpenPort=_=>{opens++;return wire;},
                RestartDevice=_=>throw new Exception("Nie restartuj USB po ciszy"),
                ShowPrompt=p=>{
                    if(p.Heading=="Otworzyć bibliotekę?")return p.Buttons.Single(b=>b.Text=="Otwórz");
                    if(p.Heading=="Nie rozpoczęto wysyłki" || p.Heading=="Nie zakończono wysyłki"){
                        errors++;
                        Library.Check(p.Text.Contains(mode switch{
                            "ack"=>"4E","header"=>"1E","partial"=>"7 B",_=>"Odebrano 0 B"
                        }) && (mode is not ("header" or "ack") || p.Text.Contains("157")) &&
                            (mode=="ack"?p.Buttons.Count==1:p.Text.Contains("nie rozpoczął")),"Brak opisu etapu: "+mode);
                        return mode=="manual"?p.Buttons.Single(b=>b.Text=="Spróbuj ponownie"):p.Cancel;
                    }
                    prompts++;
                    Library.Check(sent.Messages.Count==0 && p.DefaultButton==p.Cancel,"Zapis bez potwierdzenia");
                    return p.Buttons.Single(b=>b.Text=="Wyślij do Volki");
                }
            };
            form.Show();Application.DoEvents();
            form.Observe(new(device,null));
            Wait(form.OpenBank(path));
            var original=form.PendingBank;
            Wait(form.SendChanges(false));
            bool ok=mode is "retry" or "manual";
            Library.Check(wire.Identities==(mode switch{"manual"=>3,"retry" or "silent"=>2,_=>1}) &&
                prompts==(mode=="manual"?2:1) && opens==prompts && errors==(mode=="retry"?0:1) &&
                form.PendingBank==original && form.CopyPath==path && form.CanSend(false)!=ok && form.CanSend(true) &&
                form.ConnectionStatus==(ok?"VOLCA PODŁĄCZONA":"USB OK • BŁĄD MIDI") &&
                sent.Messages.Count==(ok?2:mode=="ack"?1:0) && fixture.patterns==0,"Stan po timeout: "+mode);
            form.Close();Until(()=>form.IsDisposed);
        }
        Console.WriteLine("OK MIDI pipe, zero-byte identity retry, partial response, manual retry, header and ACK timeouts, no automatic rewrite");
    }
}
