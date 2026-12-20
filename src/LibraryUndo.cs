namespace VolcaDesk;

sealed partial class Desk {
    abstract record LibraryStep(long Bytes=0);
    sealed record RenameStep(int Index,string Name):LibraryStep;
    sealed record MoveStep(int[] Sources,(int From,int To)[] Swaps,int Focus):LibraryStep;
    sealed record ReplaceStep(WaveWindow.SlotState[] Slots,int Focus):LibraryStep(Slots.Sum(s=>s.Bytes));
    readonly List<LibraryStep> libraryHistory=[];

    void RememberLibrary(LibraryStep step){
        libraryHistory.Add(step);
        // Duży import może przekraczać pojemność Volki. Zostaw przynajmniej ostatnią operację.
        long bytes=libraryHistory.Sum(s=>s.Bytes);
        while(libraryHistory.Count>1 && (libraryHistory.Count>64 || bytes>64L*1024*1024)){
            bytes-=libraryHistory[0].Bytes;
            libraryHistory.RemoveAt(0);
        }
    }
    void RememberSlots(int[] targets)=>RememberLibrary(new ReplaceStep(targets.Select(Workspace.Wave.CaptureSlot).ToArray(),Workspace.Samples.Selection));

    internal void UndoLibrary(){
        if(!CanOrganize || Audio.Scrubbing || pending is not {} bank || libraryHistory.Count==0)return;
        var step=libraryHistory[^1];
        libraryHistory.RemoveAt(libraryHistory.Count-1);
        switch(step){
            case RenameStep rename:
                RenameSample(rename.Index,rename.Name);
                break;
            case MoveStep move:
                // Odwróć samą kolejność. Zachowaj późniejszą edycję fali i rytmu.
                ReorderSlots(bank,move.Sources,move.Swaps.Reverse(),move.Focus);
                break;
            case ReplaceStep replace:
                var next=bank.CopyForSlots();
                foreach(var s in replace.Slots){
                    next.Slots[s.Index]=s.Sample;
                    Workspace.Wave.RestoreSlot(s);
                }
                ApplySlots(next,replace.Slots.Select(s=>s.Index).ToArray(),replace.Focus);
                break;
        }
    }
}

sealed partial class WaveWindow {
    // Po zastąpieniu slotu jego oryginał i stos zostają odłączone, bez kopiowania PCM.
    internal sealed record SlotState(int Index,Slot Sample,Slot Original,SampleEdit Edit,Stack<SampleEdit>? History){
        internal long Bytes=>Original.Pcm.LongLength+(Sample.Pcm==Original.Pcm?0:Sample.Pcm.LongLength);
    }
    internal SlotState CaptureSlot(int i)=>new(i,Bank.Slots[i],originals[i],edits[i],undo.GetValueOrDefault(i));
    internal void RestoreSlot(SlotState state){
        int i=state.Index;
        originals[i]=state.Original;
        edits[i]=state.Edit;
        if(state.History==null)undo.Remove(i);
        else undo[i]=state.History;
        mixBank=null;draft=null;
    }
}
