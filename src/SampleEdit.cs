using NAudio.Wave;
namespace VolcaDesk;

// Współrzędne w ramkach pobranego PCM. Koniec jest pierwszą ramką poza wyborem.
readonly record struct SampleEdit(int Start,int End,int Level,int Speed){
    internal SampleEdit(Slot slot):this(0,slot.Pcm.Length/2,slot.Level,slot.Speed){}
    internal Slot Apply(Slot source){
        Library.Check(Start>=0 && Start<End && End<=source.Pcm.Length/2 &&
            Level is >=0 and <=65535 && Speed is >=0 and <=65535,"Nieprawidłowe granice lub parametry sampla.");
        var pcm=Start==0 && End==source.Pcm.Length/2?source.Pcm:source.Pcm[(2*Start)..(2*End)];
        return source with{Level=Level,Speed=Speed,Pcm=pcm};
    }
    internal static void Export(string path,byte[] pcm,int channels,int rate){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool created=false;
        try{
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                created=true;
                using var wav=new WaveFileWriter(file,new WaveFormat(rate,16,channels));
                wav.Write(pcm,0,pcm.Length);
            }
            File.Move(temp,path,false);
            created=false;
        }finally{if(created)File.Delete(temp);}
    }
}

sealed partial class Desk {
    internal bool EditSlot(int index,Slot slot,int shift){
        if(!CanListen || Disk!=null)return false;
        // Trwające porównanie kopii może nadal czytać poprzednią wersję banku.
        var next=new Library();
        next.Patterns.AddRange(pending!.Patterns);
        next.Slots.AddRange(pending.Slots);
        next.Slots[index]=slot;
        if(!Audio.ReplaceSlot(next,index,shift))return false;
        pending=next;currentCopy=null;RefreshChanges();
        Workspace.Samples.UpdateBank(next);
        Workspace.Patterns.SetBank(next);
        UpdateInfo(info with{Operation="EDYCJA",Detail=$"{T("Sampel")} {index:000}   •   {T("Ctrl+S zapisuje bibliotekę.")}",Bytes=next.Size});
        RefreshSound();
        // Cofnięcie edycji może przywrócić wersję pliku. Nie przełączaj celu na inny bank z historii.
        if(savedBank!=null && next.SameContents(savedBank))_=MatchCopy(next,workingPath);
        return true;
    }
}

sealed partial class WaveWindow:DeckWindow {
    Desk Player=>Workspace.Main;
    PreviewEngine Engine=>Player.Audio;
    Library Bank=>Workspace.Samples.Bank!;
    DiskClip? Disk=>Player.Disk;
    Slot Original(int index)=>Disk?.Original??originals[index];
    Slot[] originals=[];
    SampleEdit[] edits=[];
    readonly Dictionary<int,Stack<SampleEdit>> undo=new();
    Library? mixBank;
    int mixTempo,mixIndex;
    byte[] mix=[];
    internal void SetBank(Library bank,bool local=false){
        Player.Changes.Reset(bank,local);
        originals=bank.Slots.ToArray();
        edits=originals.Select(s=>new SampleEdit(s)).ToArray();
        undo.Clear();mixBank=null;mix=[];data=[];draft=null;
        Invalidate();
    }
    internal byte[] Mix(int index,int tempo){
        if(Bank!=mixBank || index!=mixIndex || tempo!=mixTempo){
            mix=PreviewEngine.PatternAudio(Bank,index,tempo);
            mixBank=Bank;mixTempo=tempo;mixIndex=index;
        }
        return mix;
    }
    internal void RenameSlot(int index,string name){
        originals[index]=originals[index] with{Name=name};
    }
    internal void UpdateSlots(Library next,int target,int from){
        if(from>=0){
            (originals[from],originals[target])=(originals[target],originals[from]);
            (edits[from],edits[target])=(edits[target],edits[from]);
            undo.Remove(from,out var a);undo.Remove(target,out var b);
            if(a!=null)undo[target]=a;
            if(b!=null)undo[from]=b;
        }else{
            originals[target]=next.Slots[target];
            edits[target]=new SampleEdit(originals[target]);
            undo.Remove(target);
        }
        mixBank=null;draft=null;
    }
    internal SampleEdit Range(int index)=>Disk?.Edit??edits[index];
    internal bool IsEdited(int index)=>index>=0 && index<edits.Length && Player.Changes.Samples[index];
    internal bool HasEdits=>Player.Changes.Any;
    Stack<SampleEdit>? History(int index)=>Disk?.Undo??undo.GetValueOrDefault(index);
    bool HasUndo(int index)=>History(index)?.Count>0;
    internal void Change(int index,SampleEdit edit,bool backwards=false){
        if(!Player.CanListen || Player.OpeningAudio)return;
        if(Disk is {} clip){
            var prior=clip.Edit;
            if(prior==edit || !Engine.ReplaceSlot(clip.Preview(edit),0,prior.Start-edit.Start))return;
            if(backwards)clip.Undo.Pop();else clip.Undo.Push(prior);
            clip.Edit=edit;
            Workspace.Explorer.Invalidate();Invalidate();Player.Invalidate();return;
        }
        if(index<0 || index>=edits.Length)return;
        var old=edits[index];
        if(edit==old || !Player.EditSlot(index,edit.Apply(originals[index]),old.Start-edit.Start))return;
        if(!undo.TryGetValue(index,out var history))undo[index]=history=new();
        if(backwards)history.Pop();else history.Push(old);
        edits[index]=edit;
        Invalidate();
    }
    void Undo(int index){
        if(HasUndo(index))Change(index,History(index)!.Peek(),true);
    }
    internal void ExportWave(int index,bool pattern){
        // Renderuj wskazany pattern osobno. Podmiana bufora Mix zresetowałaby zoom i przewinięcie fali.
        var slot=pattern?null:Bank.Slots[index];
        var bytes=slot?.Pcm??PreviewEngine.PatternAudio(Bank,index,Engine.Tempo);
        if(bytes.Length==0)return;
        using var dlg=new SaveFileDialog{
            Filter=pattern?"WAV PCM 16 bit|*.wav":T("WAV dla Volki (prędkość i poziom)")+"|*.wav|"+T("WAV źródłowy A–B bez zmian prędkości i poziomu")+"|*.wav",
            DefaultExt="wav",RestoreDirectory=true,
            Title=pattern?T("Zapisz miks patternu"):$"{T("Eksportuj sampel")} {index:000} {T("do WAV")}",
            FileName=pattern?$"Pattern-{index+1:00}":$"{T("Sampel")}-{index:000}",OverwritePrompt=false
        };
        if(Player.PickFile(dlg)!=DialogResult.OK)return;
        try{
            if(slot!=null && dlg.FilterIndex==1)bytes=DiskClip.RenderSlot(slot).Pcm;
            SampleEdit.Export(dlg.FileName,bytes,pattern?2:1,pattern?PreviewEngine.Rate:Slot.SampleRate);
        }catch(Exception e) when(BankCopies.FileError(e)){
            Player.AudioNotice("Nie zapisano WAV",File.Exists(dlg.FileName)?"Plik już istnieje. Wybierz inną nazwę.":e.Message);
        }
    }
}
