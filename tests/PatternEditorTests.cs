namespace VolcaDesk;

sealed partial class PatternEditor {
    internal void CheckName(){
        var bank=Bank;
        Player.SetName(true,Index,"Rytm ą");Player.SetName(true,Index,new string('a',33));
        Library.Check(Bank==bank,"Niedozwolona nazwa zmieniła pattern");
        Player.SetName(true,Index,"Groove B");
        Library.Check(Bank.PatternName(Index)=="Groove B","Edycja nazwy");
    }
    internal void WaveFromMenu(int slot,bool enabled=true){
        Mouse(19,16,pump:false);
        var item=actions.Items.Cast<ToolStripItem>().Single(i=>i.Text==$"Otwórz sampel {slot:000} w Waveform");
        Library.Check(actions.Visible && item.Enabled==enabled,"Dostępność sampla w menu edytora");
        Library.Check(!actions.Items.Cast<ToolStripItem>().Any(i=>i.Text?.StartsWith("Cofnij")==true ||
            i.Text?.StartsWith("Zapisz bibliotekę")==true) && HitBody(W-44,H-23)==0 && HitBody(W-220,H-23)==0,
            "Usunięte przyciski i pozycje menu edytora");
        actions.Close();
        if(enabled)item.PerformClick();
        Application.DoEvents();
    }
    internal void PickSlot(int n,int x=89){
        Mouse(x,114);
        Library.Check(slots.Visible,"Nie otwarto listy slotów");
        var group=(ToolStripMenuItem)slots.Items[n/20];
        group.DropDownItems[n%20].PerformClick();
        slots.Close();
        Application.DoEvents();
    }
    internal void DrawSteps(int from,int to,bool global=false){
        var button=global?MouseButtons.Right:MouseButtons.Left;
        MouseEventArgs At(int i){
            var r=RegionFor(Hits+i);
            return new(button,1,(int)Math.Round((r.X+r.Width/2)*ScaleUI),(int)Math.Round((r.Y+r.Height/2)*ScaleUI),0);
        }
        OnMouseDown(At(from));
        if(from!=to)OnMouseMove(At(to));
        OnMouseUp(At(to));
        OnMouseLeave(EventArgs.Empty);Application.DoEvents();
        Library.Check(!Capture && draft==null && down==0,"Pad zachował gest po puszczeniu myszy");
    }
}

static partial class Tests {
    static void PatternEditorTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-pattern-");
        try{
            string path=Path.Combine(dir.FullName,"pattern.vlcspllib");
            string layout=Path.Combine(dir.FullName,"layout.json");
            using var io=Music();
            io.source.Slots[5]=io.source.Slots[5] with{Name="Snare room"};
            var wire=new RecordingVolca(io);
            using var form=new Desk{
                OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                PickFile=d=>{d.FileName=path;return DialogResult.OK;},
                ShowPrompt=page=>throw new Exception(page.Text)
            };
            form.Show();Application.DoEvents();
            var ws=form.Workspace;
            var panel=ws.Editor;
            var patterns=ws.Patterns;
            Library.Check(!panel.Visible,"Edytor przy pierwszym uruchomieniu");
            form.Press(Keys.F8);
            Library.Check(panel.Visible && !panel.RolledUp,"F8 bez biblioteki");
            ws.Pick("Pattern Editor");
            Library.Check(!panel.Visible,"Zamknięcie edytora przez Widok");
            var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            Library Current()=>form.PendingBank!;
            var original=Current();
            patterns.Size=patterns.Design;
            patterns.Mouse(35,86);
            patterns.Mouse(236,120);
            Library.Check(panel.Visible && panel.Part==1 && patterns.Index==1 && ws.Samples.Selection==1 &&
                !form.Changes.Any,"Otwarcie właściwego tracku");
            panel.Size=panel.Design;
            panel.PickSlot(0,-60);
            panel.WaveFromMenu(0,enabled:false);
            Library.Check(!ws.Wave.Visible,"Pusty slot otworzył Waveform");
            panel.PickSlot(5);
            Library.Check(Current().GetTrack(1,1)==new Track(5,0x1010) && Current().GetTrack(1,0).Slot==1 &&
                form.Changes.Indices(true).SequenceEqual(new[]{1}) && !form.CanSend(false) &&
                form.CanSend(true) && ws.Samples.Selection==5,"Przypisanie zmieniło inny track lub sampel");
            panel.WaveFromMenu(5);
            Library.Check(ws.Wave.Visible && !form.Audio.Head.Pattern && form.Audio.Head.Index==5,"Otwarcie przypisanego sampla w Waveform");
            form.Audio.Seek(.45);
            var position=form.Audio.Head.Position;
            ws.Wave.Mouse(-42,16);
            Library.Check(ws.Wave.RolledUp && position>0,"Przygotowanie powrotu do sampla");
            panel.WaveFromMenu(5);
            Library.Check(!ws.Wave.RolledUp && form.Audio.Head.Position==position && ws.Samples.Selection==5,
                "Otwarcie tego samego sampla cofnęło kursor lub nie rozwinęło Waveform");
            ws.Wave.Close();
            panel.CheckName();
            panel.DrawSteps(7,10);
            Library.Check(Current().GetTrack(1,1).Steps==0x1790,"Malowanie kroków przez granicę bajtów");
            panel.Press(Keys.Control|Keys.Z);
            Library.Check(Current().GetTrack(1,1).Steps==0x1010,"Jeden gest musi cofać się w całości");
            panel.DrawSteps(15,15,true);
            panel.DrawSteps(15,15);
            Library.Check(Current().ActiveSteps(1)==0x7fff && Current().GetTrack(1,1).Steps==0x9010,
                "Krok całego patternu wymazał uderzenie");
            panel.Mouse(-90,-26);
            Library.Check(!File.Exists(path),"Dawne pole przycisku wciąż zapisuje plik");
            panel.Press(Keys.Control|Keys.S);
            panel.Fine(false);panel.Mouse(107,216,-20);
            panel.Fine(true);panel.Mouse(295,217,20);panel.Wheel(550,214,-1);panel.Fine(false);
            panel.Mouse(295,252);
            var expected=original.Patterns[1].ToArray();
            int offset=Library.PartOffset(1);
            expected.AsSpan(16,32).Clear();
            "Groove B"u8.CopyTo(expected.AsSpan(16));
            expected[9]=127;expected[offset]=5;expected[offset+9]=24;
            expected[offset+10]=235;expected[offset+11]=194;expected[offset+12]=191;
            expected[offset+3]=0x90;
            Library.Check(Current().Patterns[1].SequenceEqual(expected) &&
                original.Patterns[1].SequenceEqual(io.source.Patterns[1]) &&
                Current().Slots.SequenceEqual(original.Slots) &&
                Current().Patterns.Where((p,i)=>i!=1 && !p.SequenceEqual(original.Patterns[i])).Count()==0,
                "Niezamierzona zmiana partii, parametrów lub oryginału. "+string.Join(", ",
                    Current().Patterns[1].Select((b,i)=>b==expected[i]?null:$"Bajt {i} ma {b} zamiast {expected[i]}").Where(s=>s!=null).Take(8)));
            panel.Press(Keys.Control|Keys.S);
            Library.Check(Current().Difference(path)==null && File.Exists(path+".vdesk.bak") &&
                ws.Samples.SendEnabled && form.CanSend(true) && wire.Messages.Count==0 && form.FileStatus=="BIBLIOTEKA ZAPISANA LOKALNIE",
                "Zapis zmian lokalnie, bez wysyłania MIDI");
            panel.Press(Keys.Space);
            Render(form.Audio,9300);
            var head=form.Audio.Head;
            patterns.Mouse(230,96);
            panel.DrawSteps(12,12);
            Library.Check(panel.Part==0 && form.Audio.Head.State==Transport.Playing && head.Step>=0 &&
                head.Step==form.Audio.Head.Step && head.Position==form.Audio.Head.Position,"Edycja przerwała odsłuch");
            panel.Press(Keys.Down);
            form.PauseSound();
            form.Audio.Seek(1);
            panel.DrawSteps(5,5,true);
            Library.Check(form.Audio.Head is {State:Transport.Paused,Position:1},"Edycja z pauzą na końcu");
            panel.Press(Keys.Control|Keys.Z);
            panel.Press(Keys.Space);
            Render(form.Audio,100);
            panel.Press(Keys.Control|Keys.Z);
            Library.Check(Current().Patterns[1].SequenceEqual(expected),"Cofnięcie modyfikacji innego tracku");
            panel.DrawSteps(0,15,true);
            Library.Check(form.Audio.Head.State==Transport.Stopped && form.Audio.Head.Duration==0,"Brak aktywnych kroków");
            panel.Press(Keys.Control|Keys.Z);
            panel.Press(Keys.Right);
            panel.DrawSteps(0,0);
            Library.Check(form.Changes.Indices(true).SequenceEqual(new[]{1,2}),"Edycja drugiego patternu");
            panel.Press(Keys.Control|Keys.Z);panel.Press(Keys.Left);
            Library.Check(Current().Patterns[1].SequenceEqual(expected) && !form.Changes.Patterns[2],"Historia wielu patternów");
            panel.PickSlot(199);
            panel.Press(Keys.Control|Keys.Z);
            Library.Check(Current().GetTrack(1,1).Slot==5 && ws.Samples.Selection==5,"Cofnięcie przypisania sampla");
            panel.DrawSteps(8,8);
            foreach(var theme in Enum.GetValues<Appearance>()){
                ws.PickTheme(theme);
                using var bmp=new Bitmap(panel.Width,panel.Height);
                panel.DrawToBitmap(bmp,panel.ClientRectangle);
                if(preview!=null)bmp.Save(Path.ChangeExtension(preview,theme==Appearance.Winamp?"pattern-editor.png":$"editor-{theme}.png"));
            }
            panel.Size=new(651,278);
            var priorDrag=Current();
            panel.DrawSteps(10,6,true);
            Library.Check(Current().ActiveSteps(1)==(priorDrag.ActiveSteps(1)&~0x7c0) &&
                Current().Patterns[1].AsSpan(10).SequenceEqual(priorDrag.Patterns[1].AsSpan(10)),
                "Prawy przycisk zmienił coś poza aktywnością kroków");
            panel.DrawSteps(6,10,true);
            Library.Check(Current().SameContents(priorDrag),"Ponowne włączenie kroków nie przywróciło rytmu");
            panel.Press(Keys.Control|Keys.Z);
            panel.Press(Keys.Control|Keys.Z);
            Library.Check(Current().SameContents(priorDrag),"Cofnięcie dwóch gestów prawego przycisku");
            if(preview!=null){
                using var small=new Bitmap(panel.Width,panel.Height);
                panel.DrawToBitmap(small,panel.ClientRectangle);
                small.Save(Path.ChangeExtension(preview,"editor-compact.png"));
            }
            panel.Mouse(-42,16);
            ws.SaveLayout(layout);
            var state=DeckLayout.Read(layout);
            Library.Check(state is {Part:1,Editor:{Visible:true,Rolled:true}},"Zapamiętanie panelu");
            patterns.Mouse(238,96);
            Library.Check(!panel.RolledUp && panel.Part==0,"Zmiana tracku przy zwiniętym panelu");
            form.SwapSlots(1,5);
            Library.Check(form.CanUndoPattern(1),"Przeniesienie slotów usunęło historię patternu");
            form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
            using var restored=new Desk{LayoutPath=layout,ProbeUsb=(_,_)=>null};
            restored.Show();Application.DoEvents();
            var reopened=restored.Workspace.Editor;
            Library.Check(reopened is {Part:1,Visible:true,RolledUp:true},"Odtworzenie edytora z układu");
            restored.Press(Keys.F8);
            Library.Check(reopened.Size==new Size(651,278),"Przywrócenie rozmiaru panelu");
            restored.Close();Until(()=>restored.IsDisposed);
            Console.WriteLine("OK Pattern Editor: track, sample, pads, drag, Shift, playback, undo, local save, F8, layout, four skins");
        }finally{dir.Delete(true);}
    }
}
