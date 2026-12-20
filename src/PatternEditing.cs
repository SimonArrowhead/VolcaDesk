namespace VolcaDesk;

sealed partial class Desk {
    // Każdy zapisany stan jest niezmienny. Historia nie kopiuje audio ani pozostałych patternów.
    // Numer slotu może być identyczny z fabrycznym. Pamiętaj taki wybór do końca edycji banku.
    readonly int[] assignedParts=new int[16];
    long patternRevision;
    readonly record struct PatternState(byte[] Data,int Assigned,long Revision);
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
    internal bool CanUndoPattern(int index)=>CanOrganize && patternHistory[index].Count!=0;
    internal void UndoPattern(int index){
        if(CanUndoPattern(index))EditPattern(index,patternHistory[index][^1].Data,undo:true);
    }
    internal void EditPattern(int index,byte[] data,bool undo=false,bool clear=false,IReadOnlyDictionary<int,Slot>? additions=null,int assignedPart=-1){
        if(!CanOrganize || pending==null || Audio.Scrubbing)return;
        var previous=pending.Patterns[index];
        bool changed=!previous.AsSpan().SequenceEqual(data);
        bool imported=additions is {Count:>0};
        var history=patternHistory[index];
        int prior=assignedParts[index];
        int assigned=undo?history[^1].Assigned:clear || additions!=null?0:prior;
        if(assignedPart>=0 && (changed || pending.DefaultPart(index,assignedPart)))assigned|=1<<assignedPart;
        if(!changed && !imported && assigned==prior)return;
        Library.PatternValid(data);
        if(undo)history.RemoveAt(history.Count-1);
        else if(changed || assigned!=prior){
            if(history.Count>=64)history.RemoveAt(0);
            history.Add(new(previous,prior,++patternRevision));
        }
        assignedParts[index]=assigned;
        // Rezerwacja domyślnego slotu nie zmienia danych wysyłanych do urządzenia.
        if(!changed && !imported){Workspace.Editor.Invalidate();return;}
        var next=new Library();
        next.Patterns.AddRange(pending.Patterns);
        next.Slots.AddRange(pending.Slots);
        next.Patterns[index]=data;
        if(imported)RememberSlots(additions!.Keys.ToArray());
        if(additions!=null)foreach(var (slot,sample) in additions){
            next.Slots[slot]=sample;
            Workspace.Wave.UpdateSlots(next,slot,-1);
        }
        // Samo przemianowanie i jego cofnięcie nie powinno przełączać odsłuchu.
        if(!imported && !clear && previous.AsSpan(0,16).SequenceEqual(data.AsSpan(0,16)) &&
            previous.AsSpan(48).SequenceEqual(data.AsSpan(48))){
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
        UpdateInfo(new(216,"EDYCJA",clear?$"{T("Wyczyszczono pattern")} {index+1:00} {T("w bibliotece.")}":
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
