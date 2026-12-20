namespace VolcaDesk;

static partial class Tests {
    static void LibraryUndoTests(){
        using var io=Example();
        var wire=new RecordingVolca(io);
        int saves=0;
        using var form=new Desk{
            OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
            PickFile=dlg=>{saves++;return DialogResult.Cancel;},
            ShowPrompt=p=>p.Buttons.Single(b=>b.Text=="Usuń z biblioteki")
        };
        form.Show();Application.DoEvents();
        var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        var ws=form.Workspace;
        var samples=ws.Samples;
        var patterns=ws.Patterns;
        var wave=ws.Wave;
        var editor=ws.Editor;
        Library Current()=>form.PendingBank!;
        var original=Current();
        const Keys back=Keys.Control|Keys.Z;
        const Keys save=Keys.Control|Keys.S;
        foreach(var window in new DeckWindow[]{form,ws.Log,ws.Explorer,samples,patterns,wave,editor}){
            window.Press(save);
            window.Press(save|Keys.Shift);
        }
        Library.Check(saves==14,"Oba skróty zapisu we wszystkich siedmiu oknach");
        form.SelectSound(false,5);
        var range=wave.Range(5);
        wave.Change(5,range with{Start=8});
        form.SetName(false,5,"Kit A");
        var edited=Current();
        samples.SelectSlots([5,8,10],5);
        samples.Press(Keys.Delete);
        Library.Check(Current().Used==original.Used-3,"Usunięcie grupy");
        samples.Press(back);
        Library.Check(Current().SameContents(edited) && samples.SelectedSlots.SequenceEqual([5,8,10]) &&
            wave.Range(5).Start==8,"Przywrócenie grupy i cięcia");
        samples.Press(back);
        Library.Check(Current().Slots[5].Name==original.Slots[5].Name && wave.Range(5).Start==8,
            "Cofnięcie nazwy usunęło też edycję fali");
        wave.Press(back);
        Library.Check(!form.Changes.Any && Current().SameContents(original),"Historia Waveform po przywróceniu");
        patterns.SelectPattern(0);
        editor.DrawSteps(3,3);
        form.MoveSlots([0,1,2],199);
        Library.Check(Current().GetTrack(0,0).Slot==199 && Current().Slots[199]==original.Slots[0],"Przeniesienie grupy przez 199");
        editor.Press(back);
        Library.Check(Current().GetTrack(0,0).Slot==199 && Current().GetTrack(0,0).Steps==original.GetTrack(0,0).Steps,
            "Historia edytora przywróciła zły slot");
        editor.DrawSteps(2,2);
        form.SetName(true,4,"Break 4");
        samples.Press(back);
        Library.Check(Current().Slots.SequenceEqual(original.Slots) && Current().GetTrack(0,0).Slot==0 &&
            Current().GetTrack(0,0).Steps!=original.GetTrack(0,0).Steps && Current().PatternName(4)=="Break 4",
            "Cofnięcie przeniesienia powinno zachować późniejszy rytm i nazwę");
        patterns.Press(back);
        Library.Check(Current().PatternName(4)==original.PatternName(4) && form.CanUndoPattern(0),"Cofanie z listy patternów");
        editor.Press(back);
        Library.Check(!form.Changes.Any && Current().SameContents(original),"Przywrócenie rytmu po cofnięciu zamiany");
        patterns.Press(Keys.Delete);
        Library.Check(Library.PatternEmpty(Current().Patterns[0]),"Usunięcie patternu");
        patterns.Press(back);
        Library.Check(!form.Changes.Any && Current().SameContents(original),"Cofnięcie usunięcia patternu");
        form.SetName(false,2,"Reset");
        form.SetName(true,5,"Reset");
        form.MarkSaved();
        task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        var fresh=Current();
        samples.Press(back);patterns.Press(back);
        Library.Check(Current()==fresh && !form.Changes.Any && wire.Messages.Count==0 && saves==14,
            "Historia przetrwała pobranie albo cofnięcie zapisało plik lub wysłało MIDI");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK Ctrl+Z group delete, Waveform restore, rename, cross-slot moves, pattern history, fresh read and save shortcuts");
    }
}
