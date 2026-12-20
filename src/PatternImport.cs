using System.Buffers.Binary;
namespace VolcaDesk;

sealed record PatternSound(int Index,Slot Sample,string? File=null){
    public override string ToString()=>File==null?$"{Index:000}   {Sample.Caption}":
        $"+ {Sample.Name}   ·   {DeviceCapacity.Megabytes(Sample.Pcm.Length)} MB";
}
sealed record PatternTake(byte[] Pattern,Dictionary<int,Slot> Added);

// Zmiany powstają poza bankiem. Zamknięcie okna porzuca też nagrania po konwersji.
sealed class PatternDraft {
    readonly Library bank;
    internal readonly int Index;
    internal readonly int[] Free;
    internal readonly PatternSound[] Existing;
    internal readonly PatternSound?[] Sounds=new PatternSound?[10];
    internal readonly MidiLane?[] Rows=new MidiLane?[10];
    internal MidiPage? Page {get;private set;}
    internal PatternDraft(Library bank,int index){
        this.bank=bank;Index=index;
        Existing=bank.Slots.Select((s,i)=>new PatternSound(i,s)).Where(s=>s.Sample.Pcm.Length>0).ToArray();
        // Pusty slot mógł być świadomie użyty w innym rytmie. Nie przywracaj mu dźwięku.
        Free=Enumerable.Range(0,200).Where(i=>bank.Slots[i].Pcm.Length==0 && bank.References(i)=="").ToArray();
        for(int i=0;i<10;i++){
            int assigned=bank.GetTrack(index,i).Slot;
            Sounds[i]=Existing.FirstOrDefault(x=>x.Index==assigned);
        }
    }
    internal void Select(MidiPage page){
        Page=page;
        for(int i=0;i<10;i++)Rows[i]=page.Lanes.ElementAtOrDefault(i);
    }
    internal void Map(int row,MidiLane? lane){
        int previous=lane==null?-1:Array.IndexOf(Rows,lane);
        if(previous>=0)Rows[previous]=Rows[row];
        Rows[row]=lane;
    }
    internal MidiLane[] Selected=>Rows.OfType<MidiLane>().ToArray();
    internal PatternSound[] Files=>Sounds.Where((s,i)=>Rows[i]!=null && s?.File!=null)
        .OfType<PatternSound>().DistinctBy(s=>s.File,StringComparer.OrdinalIgnoreCase).ToArray();
    internal long Size=>bank.Size+Files.Sum(f=>(long)f.Sample.Pcm.Length);
    internal bool Missing=>Rows.Where((r,i)=>r!=null && Sounds[i]==null).Any();
    internal bool Ready=>Page!=null && Selected.Length>0 && !Missing && Files.Length<=Free.Length && Size<=DiskClip.Limit;
    internal PatternTake Build(){
        Library.Check(Ready,"Niekompletne przypisania lub brak miejsca w bibliotece.");
        var pattern=Library.BlankPattern();
        bank.Patterns[Index].AsSpan(16,32).CopyTo(pattern.AsSpan(16));
        var added=new Dictionary<int,Slot>();
        var paths=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<10;i++){
            if(Rows[i] is not {} lane)continue;
            var sound=Sounds[i]!;
            int slot=sound.Index;
            if(sound.File is {} path && !paths.TryGetValue(path,out slot)){
                slot=Free[added.Count];
                added.Add(slot,sound.Sample);
                paths.Add(path,slot);
            }
            int offset=Library.PartOffset(i);
            pattern[offset]=(byte)slot;
            BinaryPrimitives.WriteUInt16LittleEndian(pattern.AsSpan(offset+2),lane.Mask);
        }
        Library.PatternValid(pattern);
        return new(pattern,added);
    }
}

sealed partial class Desk {
    internal void ImportPattern(DeckWindow owner,int index){
        if(!CanOrganize || Audio.Scrubbing || index is <0 or >=16)return;
        var original=pending;
        var bank=original??Library.Empty();
        using var dialog=new PatternImportDialog(Workspace,bank,index);
        if(dialog.ShowDialog(owner)!=DialogResult.OK || dialog.Result is not {} take ||
            !CanOrganize || Audio.Scrubbing || pending!=original)return;
        StopAudio();UseBank();
        if(original==null){
            pending=bank;
            Workspace.SetBank(bank,true);
            Audio.SetBank(bank);
        }
        EditPattern(index,take.Pattern,additions:take.Added);
        Workspace.Patterns.SelectPattern(index);
        Workspace.Patterns.Reveal();
    }
}
