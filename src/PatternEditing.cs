namespace VolcaDesk;

sealed partial class Desk {
    // Każdy zapisany stan jest niezmienny. Historia nie kopiuje audio ani pozostałych patternów.
    // Numer slotu może być identyczny z fabrycznym. Pamiętaj taki wybór do końca edycji banku.
    readonly int[] assignedParts=new int[16];
    long patternRevision;
    readonly record struct PatternState(byte[] Data,int Assigned,long Revision,int[] Members,RowSelection? Before);
    readonly record struct PatternPatch(byte[] Data,int Assigned);
    readonly record struct RowSelection(bool Tracks,int[] Rows,int Focus);
    readonly List<PatternState>[] patternHistory=Enumerable.Range(0,16).Select(_=>new List<PatternState>()).ToArray();
    internal void ResetEditHistory(){
        libraryHistory.Clear();
        Array.Clear(assignedParts);
        foreach(var history in patternHistory)history.Clear();
    }
    // Lista cofa także zmianę nazwy innego wiersza z menu kontekstowego.
    // W edytorze skrót jest ograniczony do otwartego patternu.
    internal void UndoRecentPattern(){
        int latest=-1;
        for(int i=0;i<patternHistory.Length;i++)
            if(CanUndoPattern(i) && (latest<0 || patternHistory[i][^1].Revision>patternHistory[latest][^1].Revision))
                latest=i;
        if(latest>=0)UndoPattern(latest);
    }
    internal bool CanUndoPattern(int index){
        if(!CanOrganize || patternHistory[index].Count==0)return false;
        var entry=patternHistory[index][^1];
        return entry.Members.All(i=>patternHistory[i].Count>0 && patternHistory[i][^1].Revision==entry.Revision);
    }
    internal void UndoPattern(int index){
        if(!CanUndoPattern(index))return;
        var entry=patternHistory[index][^1];
        var restore=new Dictionary<int,PatternPatch>();
        foreach(int i in entry.Members){
            var prior=patternHistory[i][^1];
            restore[i]=new(prior.Data,prior.Assigned);
        }
        int current=Workspace.Patterns.Index;
        ApplyPatterns(restore,entry.Members.Contains(current)?current:index,undo:true,selection:entry.Before);
    }
    internal void EditPattern(int index,byte[] data,IReadOnlyDictionary<int,Slot>? additions=null,int assignedPart=-1){
        if(!CanOrganize || pending==null || Audio.Scrubbing)return;
        int assigned=additions!=null?0:assignedParts[index];
        if(assignedPart>=0 && (!pending.Patterns[index].AsSpan().SequenceEqual(data) || pending.DefaultPart(index,assignedPart)))
            assigned|=1<<assignedPart;
        ApplyPatterns(new(){[index]=new(data,assigned)},index,additions:additions);
    }
    internal void EditTracks(int[] indices,int[] parts,Action<byte[],int> edit,bool assign){
        if(!CanOrganize || pending==null || Audio.Scrubbing || indices.Length==0 || parts.Length==0)return;
        var changes=new Dictionary<int,PatternPatch>();
        foreach(int i in indices){
            var copy=pending.Patterns[i].ToArray();
            int assigned=assignedParts[i];
            foreach(int part in parts){
                int pos=Library.PartOffset(part);
                edit(copy,pos);
                if(assign && (pending.Patterns[i][pos]!=copy[pos] || pending.DefaultPart(i,part)))assigned|=1<<part;
            }
            changes[i]=new(copy,assigned);
        }
        int focus=Workspace.Patterns.Index;
        ApplyPatterns(changes,focus,before:indices.Length>1?new(false,indices,focus):
            parts.Length>1?new(true,parts,Workspace.Editor.Part):null);
    }
    // Jedna operacja dla całego zaznaczenia. W historii każdej zmienionej pozycji
    // zapisujemy tę samą rewizję i cofamy ją wyłącznie w całości.
    void ApplyPatterns(Dictionary<int,PatternPatch> edits,int index,bool undo=false,bool clear=false,
        IReadOnlyDictionary<int,Slot>? additions=null,RowSelection? selection=null,RowSelection? before=null){
        if(!CanOrganize || pending==null || Audio.Scrubbing)return;
        var bank=pending;
        var next=bank.CopyForSlots();
        bool imported=additions is {Count:>0},changed=false;
        bool assignedChanged=false;
        foreach(var (i,patch) in edits){
            bool bytes=!bank.Patterns[i].AsSpan().SequenceEqual(patch.Data);
            if(!bytes && patch.Assigned==assignedParts[i] && !undo)continue;
            Library.PatternValid(patch.Data);
            if(bytes){next.Patterns[i]=patch.Data;changed=true;}
            assignedChanged|=patch.Assigned!=assignedParts[i];
        }
        // Uwzględnij także członków grupy już ustawionych na docelową wartość.
        // Ctrl+Z musi objąć gest również z perspektywy takiego aktywnego wiersza.
        var group=changed || assignedChanged || undo?edits.Keys.ToArray():Array.Empty<int>();
        long revision=undo?0:++patternRevision;
        foreach(int i in group){
            var history=patternHistory[i];
            if(undo)history.RemoveAt(history.Count-1);
            else{
                if(history.Count>=64)history.RemoveAt(0);
                history.Add(new(bank.Patterns[i],assignedParts[i],revision,group,before));
            }
            assignedParts[i]=edits[i].Assigned;
        }
        if(selection is {} marks){
            if(!marks.Tracks)index=marks.Focus;
            else Workspace.Patterns.Follow(index);
            Workspace.Patterns.RestoreMarks(marks.Tracks,marks.Rows,marks.Focus);
        }
        if(!changed && !imported){Workspace.Editor.Invalidate();return;}
        if(imported)RememberSlots(additions!.Keys.ToArray());
        if(additions!=null)foreach(var (slot,sample) in additions){
            next.Slots[slot]=sample;
            Workspace.Wave.UpdateSlots(next,slot,-1);
        }
        if(!imported && !clear && selection==null && group.Length==1 && group[0]==index &&
            bank.Patterns[index].AsSpan(0,16).SequenceEqual(next.Patterns[index].AsSpan(0,16)) &&
            bank.Patterns[index].AsSpan(48).SequenceEqual(next.Patterns[index].AsSpan(48))){
            CommitName(next,true,index);
            return;
        }
        UseBank();
        if(!Audio.Head.Pattern && Audio.Head.State!=Transport.Stopped)StopAudio();
        if(imported){
            // Oprócz patternu zmieniła się lista zajętych slotów i kolejka Shuffle.
            Audio.SetBank(next);
            Audio.Select(true,index);
        }else Audio.ReplacePattern(next,index);
        pending=next;currentCopy=null;
        Workspace.Samples.UpdateBank(next);
        Workspace.Patterns.SetBank(next);
        if(Workspace.Editor.Visible)Workspace.Samples.Follow(next.GetTrack(index,Workspace.Editor.Part).Slot);
        preview=!clear;error=false;
        RefreshChanges();RefreshSound();
        UpdateInfo(new(216,"EDYCJA",group.Length>1?$"{T("PATTERNY")} × {group.Length}   •   {T("Ctrl+S zapisuje bibliotekę.")}":
            clear?$"{T("Wyczyszczono pattern")} {index+1:00} {T("w bibliotece.")}":
            $"Pattern {index+1:00}   •   {T("Ctrl+S zapisuje bibliotekę.")}",next.Used,next.Size));
        if(savedBank!=null && next.SameContents(savedBank))_=MatchCopy(next,workingPath);
    }
}

sealed partial class PreviewEngine {
    internal void ReplacePattern(Library next,int selected){
        lock(gate){
            var old=bank;
            bank=next;
            if(!pattern || index!=selected || state==Transport.Stopped){
                Select(true,selected);
                return;
            }
            // W trakcie odsłuchu zachowaj numer kroku i jego fazę, także po skróceniu sekwencji.
            bool atEnd=position>=CycleUnits;
            int current=steps[Math.Min(steps.Length-1,(int)(position/StepUnits))];
            PreparePattern();
            if(steps.Length==0){Stop();return;}
            int nextStep=Array.BinarySearch(steps,current);
            if(nextStep<0)nextStep=(~nextStep)%steps.Length;
            position=atEnd?CycleUnits:nextStep*StepUnits+position%StepUnits;
            if(ordinal>=0)ordinal=steps[nextStep]==current?nextStep:-1;
            for(int part=0;part<voices.Length;part++){
                int pos=Library.PartOffset(part);
                var data=next.Patterns[index];
                if((data[pos+9]&16)==0 || data[pos]!=old!.Patterns[index][pos] ||
                    (next.GetTrack(index,part).Steps&next.ActiveSteps(index))==0)
                    voices[part].Silence();
            }
        }
    }
}
