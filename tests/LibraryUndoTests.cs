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
        samples.SelectSlots([4,5,8,10],8);
        samples.Press(Keys.Control|Keys.Down);
        Library.Check(samples.SelectedSlots.SequenceEqual([5,6,9,11]) && samples.Selection==9 &&
            Current().Slots[5]==edited.Slots[4] && Current().Slots[6]==edited.Slots[5] &&
            Current().Slots[4]==edited.Slots[6] && Current().Slots[9]==edited.Slots[8] &&
            Current().GetTrack(0,5).Slot==6 && Current().GetTrack(0,6).Slot==4 && wave.Range(6).Start==8,
            "Ctrl+↓ zachowuje grupę, przerwy, cięcia i przypisania");
        samples.Press(back);
        Library.Check(Current().SameContents(edited) && samples.SelectedSlots.SequenceEqual([4,5,8,10]) &&
            samples.Selection==8 && wave.Range(5).Start==8,"Cofnięcie przesunięcia grupy slotów");
        samples.Press(Keys.Control|Keys.Up);
        Library.Check(samples.SelectedSlots.SequenceEqual([3,4,7,9]) && Current().GetTrack(0,5).Slot==4 &&
            samples.Selection==7 && wave.Range(4).Start==8,"Ctrl+↑ przenosi grupę o jeden wiersz");
        samples.Press(back);
        samples.Press(Keys.Control|Keys.A);
        var edge=Current();
        samples.Press(Keys.Control|Keys.Up);samples.Press(Keys.Control|Keys.Down);
        Library.Check(Current()==edge && samples.SelectedSlots.Length==edge.Used,"Na krawędzi cała grupa pozostaje na miejscu");
        samples.SelectSlots([5,8,10],8);
        samples.Press(Keys.Delete);
        Library.Check(Current().Used==original.Used-3,"Usunięcie grupy");
        samples.Press(back);
        Library.Check(Current().SameContents(edited) && samples.SelectedSlots.SequenceEqual([5,8,10]) &&
            wave.Range(5).Start==8 && samples.Selection==8,"Przywrócenie grupy, kursora i cięcia");
        samples.Press(back);
        Library.Check(Current().Slots[5].Name==original.Slots[5].Name && wave.Range(5).Start==8,
            "Cofnięcie nazwy usunęło też edycję fali");
        Library.Check(form.Audio.Head.Index==8,"Po cofnięciu grupy odsłuch ma wrócić do aktywnego slotu");
        wave.Press(back);
        Library.Check(wave.Range(5).Start==8,"Waveform nie może cofnąć edycji innego sampla");
        form.SelectSound(false,5);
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
