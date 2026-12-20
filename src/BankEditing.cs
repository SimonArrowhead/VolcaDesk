namespace VolcaDesk;

sealed partial class Library {
    internal static Slot EmptySlot()=>new("",0,0,[]);
    // Nagłówek i pola początkowe wg tabel 1 i 2 MIDI Implementation. Wszystkie tracki bez nut.
    internal static Library Empty(){
        var bank=new Library();
        for(int i=0;i<200;i++)bank.Slots.Add(EmptySlot());
        for(int i=0;i<16;i++)bank.Patterns.Add(BlankPattern());
        return bank;
    }
    internal static byte[] BlankPattern(){
        byte[] pattern=new byte[7936];
        "PTST"u8.CopyTo(pattern);
        new byte[]{0xb8,0x33,0xff,0,255,255}.CopyTo(pattern,4);
        "PTED"u8.CopyTo(pattern.AsSpan(7932));
        for(int track=0;track<10;track++){
            int pos=PartOffset(track);
            pattern[pos]=(byte)track;
            new byte[]{127,16,127,64,192,0,127,64,0,0,0,127,0,0}.CopyTo(pattern,pos+8);
        }
        return pattern;
    }
    internal static bool PatternEmpty(byte[] pattern)=>pattern.AsSpan().SequenceEqual(Blank);
    static readonly byte[] Blank=BlankPattern();
    internal bool OverLimit=>Size>DiskClip.Limit;
    internal int FreeSlot=>Slots.FindIndex(s=>s.Pcm.Length==0);
    internal string References(int index)=>References([index]);
    internal string References(IEnumerable<int> indices){
        var selected=indices.ToHashSet();
        var used=Enumerable.Range(0,Patterns.Count).Where(i=>Enumerable.Range(0,10)
            .Any(p=>GetTrack(i,p) is var t && selected.Contains(t.Slot) && t.Steps!=0)).Select(i=>$"{i+1:00}");
        return string.Join(", ",used);
    }
    internal Library CopyForSlots(){
        var next=new Library();
        next.Slots.AddRange(Slots);
        next.Patterns.AddRange(Patterns);
        return next;
    }
    internal Library Changed(int target,Slot replacement){
        Check(target>=0 && target<Slots.Count,"Brak wolnego slotu. Przeciągnij nagranie na wybrany slot.");
        var next=CopyForSlots();
        next.Slots[target]=replacement;
        return next;
    }
    internal static byte[] RemapSlots(byte[] pattern,int[] positions){
        if(PatternEmpty(pattern))return pattern;
        byte[]? copy=null;
        for(int part=0;part<10;part++){
            int pos=PartOffset(part);
            int slot=pattern[pos];
            if(slot>=positions.Length || positions[slot]==slot)continue;
            copy??=pattern.ToArray();
            copy[pos]=(byte)positions[slot];
        }
        return copy??pattern;
    }
}

sealed partial class Desk {
    internal bool Importing=>importCancel!=null;
    internal bool CanOrganize=>!InProgress && !WritingAudio && !Importing;
    bool ConfirmSlots(Library bank,int[] indices,bool delete){
        string patterns=bank.References(indices);
        if(!delete && patterns=="")return true;
        var ok=new TaskDialogButton(T(delete?"Usuń z biblioteki":"Dodaj"));
        var cancel=new TaskDialogButton(T("Anuluj"));
        string scope=indices.Length==1?$"slot {indices[0]:000}  •  {SampleCaption(bank.Slots[indices[0]])}":
            $"{T("SLOT")} × {indices.Length}";
        return ShowPrompt(new TaskDialogPage{
            Caption="VolcaDesk",Heading=$"{T(delete?"Usunąć":"Wypełnić")} {scope}?",
            Text=(indices.Length>1?SlotNumbers(indices)+"\n\n":"")+
                (patterns==""?"":$"{T("Z tych slotów korzystają patterny")} {patterns}. "+
                (delete?T("Ich tracki pozostaną bez dźwięku aż do uzupełnienia slotu."):T("Ich tracki zagrają nowym dźwiękiem."))+"\n\n")+
                T("Zmiana dotyczy biblioteki w pamięci. Plik audio na dysku i Volka pozostaną bez zmian."),
            Icon=TaskDialogIcon.Warning,Buttons={ok,cancel},DefaultButton=cancel,AllowCancel=true
        })==ok;
    }
    internal void DeleteSlot(int index)=>DeleteSlots([index]);
    internal void DeleteSlots(int[] indices){
        if(!CanOrganize || pending is not {} bank)return;
        var targets=indices.Where(i=>i>=0 && i<bank.Slots.Count && bank.Slots[i].Pcm.Length>0).Distinct().ToArray();
        if(targets.Length==0 || !ConfirmSlots(bank,targets,true) || bank!=pending)return;
        var next=bank.CopyForSlots();
        foreach(int i in targets)next.Slots[i]=Library.EmptySlot();
        ReplaceSlots(next,targets);
    }
    internal void SwapSlots(int from,int to)=>MoveSlots([from],to);
    internal void ShiftSlots(int[] sources,int focus,int direction){
        if(!CanOrganize || Audio.Scrubbing || pending is not {} bank)return;
        var swaps=ListSelection.ShiftPairs(sources,direction,bank.Slots.Count);
        if(swaps.Length==0)return;
        if(!sources.Contains(focus))focus=direction>0?sources[^1]:sources[0];
        RememberLibrary(new MoveStep(sources,swaps,focus));
        ReorderSlots(bank,sources.Select(i=>i+direction).ToArray(),swaps,focus+direction);
    }
    internal void MoveSlots(int[] sources,int start){
        if(!CanOrganize || pending is not {} bank || start is <0 or >=200 || sources.Length==0 ||
            sources.Any(i=>i is <0 or >=200 || bank.Slots[i].Pcm.Length==0))return;
        int[] order=Enumerable.Range(0,200).ToArray();
        var swaps=new List<(int From,int To)>();
        int[] targets=new int[sources.Length];
        for(int i=0;i<sources.Length;i++){
            int to=targets[i]=(start+i)%200;
            int from=Array.IndexOf(order,sources[i]);
            if(from==to)continue;
            swaps.Add((from,to));
            (order[from],order[to])=(order[to],order[from]);
        }
        if(swaps.Count==0)return;
        RememberLibrary(new MoveStep(sources.ToArray(),swaps.ToArray(),Workspace.Samples.Selection));
        ReorderSlots(bank,targets,swaps);
    }
    void ReorderSlots(Library bank,int[] targets,IEnumerable<(int From,int To)> swaps,int focus=-1){
        var next=bank.CopyForSlots();
        int[] order=Enumerable.Range(0,200).ToArray();
        foreach(var (from,to) in swaps){
            (next.Slots[from],next.Slots[to])=(next.Slots[to],next.Slots[from]);
            (order[from],order[to])=(order[to],order[from]);
            Workspace.Wave.UpdateSlots(next,to,from);
        }
        var positions=new int[order.Length];
        for(int i=0;i<order.Length;i++)positions[order[i]]=i;
        for(int i=0;i<next.Patterns.Count;i++){
            next.Patterns[i]=Library.RemapSlots(next.Patterns[i],positions);
            // Poprzednie wersje patternu również mają wskazywać te same nagrania.
            var history=patternHistory[i];
            for(int j=0;j<history.Count;j++)
                history[j]=history[j] with{Data=Library.RemapSlots(history[j].Data,positions)};
        }
        ApplySlots(next,targets,focus);
    }
    void ReplaceSlots(Library next,int[] targets){
        RememberSlots(targets);
        foreach(int i in targets)Workspace.Wave.UpdateSlots(next,i,-1);
        ApplySlots(next,targets);
    }
    void ApplySlots(Library next,int[] targets,int focus=-1){
        int target=targets.Contains(focus) && next.Slots[focus].Pcm.Length>0?focus:targets[0];
        StopAudio();UseBank();
        pending=next;currentCopy=null;RefreshChanges();
        Workspace.Samples.UpdateBank(next);
        Workspace.Patterns.SetBank(next);
        Audio.SetBank(next);Audio.Select(false,target);
        preview=next.Slots[target].Pcm.Length!=0;error=false;
        string scope=targets.Length==1?$"Slot {target:000}":$"{T("SLOT")} × {targets.Length}";
        UpdateInfo(new(216,"EDYCJA",$"{scope}   •   {T("Ctrl+S zapisuje bibliotekę.")}",next.Used,next.Size));
        Workspace.Samples.SelectSlots(preview?targets:[target],target);
        RefreshSound();
        if(savedBank!=null && next.SameContents(savedBank))_=MatchCopy(next,workingPath);
    }
}
