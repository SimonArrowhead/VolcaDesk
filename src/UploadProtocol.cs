using System.Buffers.Binary;
using System.Text;
namespace VolcaDesk;

// Odczyt i zapis mają odrębne punkty wejścia w module WinMM.
interface IWriter:IReceiver {
    byte[] Write(byte[] data,int timeoutMs);
}

static partial class Protocol {
    // KORG MIDI Implementation, NOTE 1. Siedem bajtów poprzedza maska ich najstarszych bitów.
    internal static byte[] Dump(int channel,int command,int index,byte[] raw){
        var header=Request(channel,command-0x30,index);
        int start=header.Length-1;
        var packet=new byte[header.Length+raw.Length+(raw.Length+6)/7];
        header.AsSpan(0,start).CopyTo(packet);
        packet[6]=(byte)command;
        int offset=start;
        for(int i=0;i<raw.Length;){
            int mask=offset++;
            for(int j=0;j<7 && i<raw.Length;j++){
                byte b=raw[i++];
                packet[mask]|=(byte)((b>>7)<<j);
                packet[offset++]=(byte)(b&127);
            }
        }
        packet[offset]=0xf7;
        return packet;
    }
    internal static byte[] Header(Slot slot){
        byte[] raw=new byte[32];
        Library.Check(slot.Pcm.Length%2==0 && slot.Pcm.Length<=DiskClip.Limit &&
            slot.Level is >=0 and <=65535 && slot.Speed is >=0 and <=65535 &&
            slot.Name.Length<=24 && slot.Name.All(c=>c is >= ' ' and <= '~'),"Nieprawidłowy nagłówek sampla.");
        if(slot.Pcm.Length==0)return raw;
        Encoding.ASCII.GetBytes(slot.Name).CopyTo(raw,0);
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(24),slot.Pcm.Length/2);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(28),(ushort)slot.Level);
        BinaryPrimitives.WriteUInt16LittleEndian(raw.AsSpan(30),(ushort)slot.Speed);
        return raw;
    }
    static void Send(IWriter io,byte[] packet){
        var reply=io.Write(packet,10000+packet.Length/15);
        Library.Check(reply.Length==8 && reply[7]==247 && reply.AsSpan(0,6).SequenceEqual(packet.AsSpan(0,6)),
            "Nieprawidłowe potwierdzenie zapisu.");
        switch(reply[6]){
            case 0x23:return;
            case 0x24:throw new VolcaBusyException();
            case 0x25:throw new IOException("Volca zgłosiła brak miejsca na sampel.");
            case 0x26:throw new InvalidDataException("Volca odrzuciła format danych.");
            default:throw new InvalidDataException($"Nieznany status zapisu 0x{reply[6]:X2}.");
        }
    }
    internal static void WriteOne(IWriter io,int channel,Library target,bool patterns,int index){
        if(patterns){
            var data=target.Patterns[index];
            Library.PatternValid(data);
            Send(io,Dump(channel,0x4d,index,data));
        }else{
            // NOTE 4. Po przyjęciu nagłówka nie przerywaj pary 4E/4F. Dla usunięcia wystarcza sam 4E.
            var slot=target.Slots[index];
            Send(io,Dump(channel,0x4e,index,Header(slot)));
            if(slot.Pcm.Length>0)Send(io,Dump(channel,0x4f,index,slot.Pcm));
        }
    }
    internal static byte[] ReadOne(IReceiver io,int channel,int cmd,int index,int size,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var request=Request(channel,cmd,index);
        var reply=io.Query(request,4500+size/12,ct);
        ct.ThrowIfCancellationRequested();
        return Parse(request,reply,size,index);
    }
    internal static int Bytes(byte[] header){
        uint frames=BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(24));
        Library.Check(frames<=4194304,"Nieprawidłowa długość nagrania na Volce.");
        return (int)frames*2;
    }
    internal static Slot ReadSlot(IReceiver io,int channel,int index,byte[] header,CancellationToken ct){
        int size=Bytes(header);
        if(size==0)return Library.EmptySlot();
        return new(Library.Name(header,0,24),BitConverter.ToUInt16(header,28),BitConverter.ToUInt16(header,30),
            ReadOne(io,channel,0x1f,index,size,ct));
    }
}

// Kopia porównawcza nie jest plikiem na dysku. Wysłanie jednego zakresu nie zatwierdza drugiego.
sealed class DeviceChanges {
    internal readonly Library Last=new();
    internal readonly bool[] Samples=new bool[200],Patterns=new bool[16];
    readonly bool[] uncertainSample=new bool[200],uncertainPattern=new bool[16];
    internal bool Local {get;private set;}
    internal bool VerifiedChanges {get;private set;}
    internal bool Any=>Samples.Contains(true) || Patterns.Contains(true);
    internal void Reset(Library bank,bool local){
        Local=local;VerifiedChanges=false;
        Last.Slots.Clear();Last.Slots.AddRange(bank.Slots);
        Last.Patterns.Clear();Last.Patterns.AddRange(bank.Patterns);
        Array.Clear(Samples);Array.Clear(Patterns);Array.Clear(uncertainSample);Array.Clear(uncertainPattern);
    }
    internal static bool Equal(Slot a,Slot b)=>a==b || (a.Pcm.Length==0 && b.Pcm.Length==0) ||
        (a.Name==b.Name && a.Level==b.Level && a.Speed==b.Speed && a.Pcm.AsSpan().SequenceEqual(b.Pcm));
    internal void Compare(Library bank){
        for(int i=0;i<200;i++)Samples[i]=uncertainSample[i] || !Equal(Last.Slots[i],bank.Slots[i]);
        for(int i=0;i<16;i++)Patterns[i]=uncertainPattern[i] || !Last.Patterns[i].AsSpan().SequenceEqual(bank.Patterns[i]);
    }
    internal int[] Indices(bool patterns){
        var flags=patterns?Patterns:Samples;
        return Enumerable.Range(0,flags.Length).Where(i=>flags[i]).ToArray();
    }
    internal void Accept(Upload job){
        if(job.Verified.Count>0)VerifiedChanges=true;
        var uncertain=job.Patterns?uncertainPattern:uncertainSample;
        if(job.Unconfirmed is int position)uncertain[position]=true;
        foreach(int i in job.Verified){
            uncertain[i]=false;
            if(job.Patterns)Last.Patterns[i]=job.Target.Patterns[i];
            else Last.Slots[i]=job.Target.Slots[i];
        }
        Compare(job.Target);
    }
}

sealed class Upload(Library target,bool patterns,int[] indices) {
    internal readonly Library Target=target;
    internal readonly bool Patterns=patterns;
    internal readonly List<int> Verified=[];
    internal int? Unconfirmed;
    internal bool WriteStarted {get;private set;}
    internal DeviceCapacity? Memory;
    internal string Item(int i)=>Patterns?$"Pattern {i+1:00}":$"Slot {i:000}";
    internal static string Positions(int[] list,bool patterns){
        string Number(int i)=>patterns?$"{i+1:00}":$"{i:000}";
        var names=new List<string>();
        for(int i=0;i<list.Length;i++){
            int first=list[i];
            while(i+1<list.Length && list[i+1]==list[i]+1)i++;
            names.Add(first==list[i]?Number(first):Number(first)+"–"+Number(list[i]));
        }
        return string.Join(", ",names);
    }
    internal string Selection=>Positions(indices,Patterns);
    bool Removing(int i)=>Patterns?Library.PatternEmpty(Target.Patterns[i]):Target.Slots[i].Pcm.Length==0;
    internal int Removals=>indices.Count(Removing);
    internal string Removed=>Positions(indices.Where(Removing).ToArray(),Patterns);
    internal int Count=>indices.Length;

    int[] Prepare(IWriter io,int channel,DeviceChanges changes,Action<Report> report,int start,CancellationToken ct){
        var previous=changes.Last;
        var toWrite=new List<(int Index,int Delta)>();
        void Progress(int step,string title,string detail)=>report(new(step,title,detail,Target.Used,Target.Size));
        void CheckCurrent(int i,bool valid)=>Library.Check(valid,$"{Item(i)} zmieniono na Volce. Zapisz lokalną kopię i pobierz bibliotekę ponownie.");
        // Najpierw sprawdź wszystkie cele. Konflikt w ostatniej pozycji nie może skutkować zapisem pierwszej.
        if(Patterns){
            foreach(int i in indices){
                Progress(start,"SPRAWDZAM",Item(i));
                Library.PatternValid(Target.Patterns[i]);
                var actual=Protocol.ReadOne(io,channel,0x1d,i,7936,ct);
                if(actual.AsSpan().SequenceEqual(Target.Patterns[i]))Verified.Add(i);
                else{
                    CheckCurrent(i,actual.AsSpan().SequenceEqual(previous.Patterns[i]));
                    toWrite.Add((i,0));
                }
            }
        }else{
            long projected=0;
            int used=0;
            for(int i=0;i<200;i++){
                if(i%10==0)Progress(i/5,"SPRAWDZAM","Sprawdzam pojemność i zmienione sloty…");
                var header=Protocol.ReadOne(io,channel,0x1e,i,32,ct);
                int bytes=Protocol.Bytes(header);
                if(indices.Contains(i)){
                    var desired=Target.Slots[i];
                    Protocol.Header(desired);
                    var actual=Protocol.ReadSlot(io,channel,i,header,ct);
                    if(DeviceChanges.Equal(actual,desired))Verified.Add(i);
                    else{
                        CheckCurrent(i,(changes.Local && previous.Slots[i].Pcm.Length==0) ||
                            DeviceChanges.Equal(actual,previous.Slots[i]));
                        toWrite.Add((i,desired.Pcm.Length-bytes));
                    }
                    bytes=desired.Pcm.Length;
                }
                projected+=bytes;
                if(bytes!=0)used++;
            }
            Library.Check(projected<=DiskClip.Limit,"Po uwzględnieniu pozostałych sampli na Volce "+DeviceCapacity.Excess(projected));
            Memory=new(used,projected,null);
        }
        // Najpierw operacje zwalniające miejsce. Nigdy nie kasuj dodatkowego slotu na zapas.
        return toWrite.OrderBy(x=>x.Delta).Select(x=>x.Index).ToArray();
    }

    void WriteVerified(IWriter io,int channel,int i){
        WriteStarted=true;
        Unconfirmed=i;
        Protocol.WriteOne(io,channel,Target,Patterns,i);
        bool same=Patterns
            ?Protocol.ReadOne(io,channel,0x1d,i,7936,default).AsSpan().SequenceEqual(Target.Patterns[i])
            :DeviceChanges.Equal(Target.Slots[i],Protocol.ReadSlot(io,channel,i,
                Protocol.ReadOne(io,channel,0x1e,i,32,default),default));
        Library.Check(same,"Dane odczytane po zapisie różnią się od wysłanych.");
        Verified.Add(i);
        Unconfirmed=null;
    }

    internal static int Run(Upload[] jobs,IWriter io,DeviceChanges changes,Action<Report> report,CancellationToken ct){
        Library.Check(jobs.Length is 1 or 2 && jobs.All(j=>j.Target==jobs[0].Target && j.Count>0) &&
            (jobs.Length==1 || (!jobs[0].Patterns && jobs[1].Patterns)) && !jobs[0].Target.OverLimit,
            "Nie można wysłać tej biblioteki.");
        ct.ThrowIfCancellationRequested();
        var target=jobs[0].Target;
        int channel=Protocol.Channel(io,ct,()=>report(new(0,"PONOWIENIE 2/2","Ponawiam identyfikację Volki…",target.Used,target.Size)));
        var writes=new List<(Upload Job,int Index)>();
        int start=0;
        // Sprawdź również ostatni pattern, zanim pierwszy sampel trafi do instrumentu.
        foreach(var job in jobs){
            var indices=job.Prepare(io,channel,changes,report,start,ct);
            foreach(int i in indices)writes.Add((job,i));
            if(!job.Patterns)start=40;
        }
        int total=jobs.Sum(job=>job.Count),done=total-writes.Count;
        foreach(var (job,i) in writes){
            ct.ThrowIfCancellationRequested();
            report(new(start+(215-start)*done/total,"WYSYŁAM",job.Item(i)+"   •   Esc zatrzyma po tej pozycji",target.Used,target.Size));
            job.WriteVerified(io,channel,i);
            done++;
        }
        return channel;
    }
}

sealed partial class MidiSession {
    internal void Send(Upload[] jobs,DeviceChanges changes,Func<IReceiver> open,Action<Report> report,CancellationToken ct){
        try{
            ct.ThrowIfCancellationRequested();
            port??=open();
            if(port is not IWriter io)throw new IOException("Moduł MIDI nie obsługuje zapisu.");
            int channel=Upload.Run(jobs,io,changes,report,ct);
            if(jobs[0].Memory is {} memory && !ct.IsCancellationRequested){
                try{jobs[0].Memory=memory with{Sectors=Protocol.ReadSpace(io,channel,ct)};}
                catch(Exception e) when(e is IOException or InvalidDataException or TimeoutException or OperationCanceledException){Disconnect();}
            }
        }catch(MidiReplyTimeoutException e){
            // midiOutClose potrafi czekać kilka sekund. Od razu pokaż przyczynę.
            var bank=jobs[0].Target;
            report(new(216*jobs.Sum(j=>j.Verified.Count)/jobs.Sum(j=>j.Count),"TIMEOUT MIDI",e.Message,bank.Used,bank.Size));
            Disconnect();
            throw;
        }catch{
            Disconnect();
            throw;
        }
    }
}
