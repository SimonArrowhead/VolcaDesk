namespace VolcaDesk;

sealed partial class SampleWindow {
    internal void DragSample(int slot,Action drop){
        dragSlot=slot;dragSlots=SelectedSlots;
        try{drop();}
        finally{dragSlots=[];dragSlot=-1;}
    }
}

abstract partial class DeckWindow {
    internal void TestPatternTarget(Rectangle area,int slot,int part,string? snapshot=null,bool cancel=false){
        var point=PointToScreen(new((int)((area.Left+area.Width/2)*ScaleUI),(int)((area.Top+area.Height/2)*ScaleUI)));
        var data=new DataObject();data.SetData("VolcaDesk.Slots",false,slot.ToString());
        var e=new DragEventArgs(data,0,point.X,point.Y,DragDropEffects.Copy|DragDropEffects.Move,DragDropEffects.None);
        OnDragEnter(e);
        Library.Check(e.Effect==DragDropEffects.None,"Obca operacja przeciągania");
        Workspace.Samples.DragSample(slot,()=>{
            OnDragEnter(e);OnDragOver(e);
            Library.Check(AllowDrop && e.Effect==DragDropEffects.Copy && sampleTarget?.Part==part &&
                sampleTarget?.Area==area && DropHint!=null,"Zły cel upuszczenia "+DropHint);
            if(snapshot!=null){
                using var image=new Bitmap(Width,Height);
                DrawToBitmap(image,ClientRectangle);
                image.Save(snapshot);
            }
            if(cancel)OnDragLeave(EventArgs.Empty);else OnDragDrop(e);
            Library.Check(DropHint==null,"Pozostało zaznaczenie celu");
        });
        Application.DoEvents();
    }
}

sealed partial class PatternWindow {
    internal void DropAtName(int index,int slot,int expected,string? snapshot=null,bool cancel=false)=>
        TestPatternTarget(PatternArea(index),slot,expected,snapshot,cancel);
    internal void DropAtTrack(int part,int slot,string? snapshot=null)=>
        TestPatternTarget(TrackArea(part),slot,part,snapshot);
}

sealed partial class PatternEditor {
    internal void DropAtSlot(int slot)=>TestPatternTarget(RegionFor(Choose),slot,Part);
    internal void DropAtPart(int part,int slot)=>TestPatternTarget(RegionFor(Parts+part),slot,part);
    internal void DropAtTitle(int slot,int expected)=>TestPatternTarget(NameArea,slot,expected);
}

static partial class Tests {
    static void PatternDropTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-drop-");
        try{
            string path=Path.Combine(dir.FullName,"drop.vlcspllib");
            using var io=Example();
            var data=io.source.Patterns;
            int Pos(int part)=>Library.PartOffset(part);
            data[1][Pos(2)]=70;data[1][Pos(5)]=71;
            data[2]=Library.BlankPattern();
            data[3]=Library.BlankPattern();
            data[3][Pos(0)+11]=25;data[3][Pos(1)]=6;data[3][Pos(2)+2]=1;
            data[0][Pos(9)+9]=31;data[0][Pos(9)+11]=23;data[0][Pos(9)+72]=34;
            var wire=new RecordingVolca(io);
            string notice="";
            using var form=new Desk{
                OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                PickFile=d=>{d.FileName=path;return DialogResult.OK;},
                ShowPrompt=page=>{notice=page.Heading??"";return page.Buttons.Single();}
            };
            form.Show();Application.DoEvents();
            var ws=form.Workspace;var list=ws.Patterns;var edit=ws.Editor;
            var read=form.Transfer();Until(()=>read.IsCompleted);read.GetAwaiter().GetResult();
            Library Current()=>form.PendingBank!;
            var original=Current();
            list.Size=list.Design;
            list.DropAtName(1,8,2,cancel:true);
            Library.Check(Current()==original && !edit.Visible && !form.Changes.Any,"Anulowanie gestu nad nazwą");
            ws.Samples.SelectSlots([5,8],5);
            list.DropAtTrack(9,8,Path.ChangeExtension(preview,"drop-track.png"));
            var expected=original.Patterns[0].ToArray();expected[Pos(9)]=8;
            Library.Check(Current().Patterns[0].SequenceEqual(expected) && Current().Slots.SequenceEqual(original.Slots) &&
                edit.Visible && edit.Part==9 && ws.Samples.Selection==8 && form.CanSend(true) && !form.CanSend(false) &&
                form.Changes.Indices(true).SequenceEqual([0]),"Przypisanie zmieniło parametry tracku, inny track lub sampel");
            list.Press(Keys.Control|Keys.Z);
            Library.Check(Current().SameContents(original) && !form.Changes.Any,"Cofnięcie z listy");
            list.Size=new(740,575);
            list.DropAtName(1,199,2,Path.ChangeExtension(preview,"drop-name.png"));
            Library.Check(list.Index==1 && edit.Part==2 && Current().GetTrack(1,2)==new Track(199,0x9090) &&
                Current().GetTrack(1,5).Slot==71 && Current().Slots[70].Pcm.Length==0,"Pierwszy brakujący sampel w innym patternie");
            edit.DropAtTitle(15,5);
            edit.DropAtPart(3,14);edit.DropAtSlot(12);
            Library.Check(Current().GetTrack(1,5).Slot==15 && Current().GetTrack(1,3).Slot==12 && edit.Part==3,
                "Cele w edytorze");
            edit.Press(Keys.Control|Keys.Z);
            Library.Check(Current().GetTrack(1,3).Slot==14,"Cofnięcie zmiany slotu");
            edit.Press(Keys.Space);Render(form.Audio,5000);
            var position=form.Audio.Head;
            list.DropAtTrack(2,8);
            Library.Check(position.State==Transport.Playing && position==form.Audio.Head && Current().GetTrack(1,2).Slot==8,
                "Przypisanie w czasie odsłuchu cofnęło pozycję");
            var before=Current();
            list.DropAtName(15,5,-1);
            Library.Check(notice=="Brak wolnych miejsc w patternie" && Current()==before && position==form.Audio.Head &&
                list.Index==1 && edit.Part==2 && !form.CanUndoPattern(15),"Pełny pattern zmienił bank lub odsłuch");
            form.StopAudio();
            edit.Close();ws.ApplySettings(UiLanguage.Polish,ws.Theme,true,false);
            list.DropAtName(2,0,0);
            Library.Check(!edit.Visible && Current()==before && form.FirstFreePart(2)==1 && !form.Changes.Patterns[2],
                "Powtórne użycie dopiero co wybranego domyślnego slotu");
            list.DropAtName(2,8,1);
            Library.Check(Current().GetTrack(2,1)==new Track(8,0) && form.FirstFreePart(2)==2,"Kolejne wolne miejsce bez uderzeń");
            list.Press(Keys.Control|Keys.Z);list.Press(Keys.Control|Keys.Z);
            Library.Check(form.FirstFreePart(2)==0,"Cofnięcie przypisania domyślnego slotu");
            list.DropAtName(3,11,3);
            Library.Check(Current().GetTrack(3,3)==new Track(11,0) && form.FirstFreePart(3)==4 && !edit.Visible &&
                form.SaveBank() && Current().Difference(path)==null && wire.Messages.Count==0,
                "Ochrona istniejących ustawień, zapis i brak wysyłki");
            form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK pattern drops, name, track, editor, empty sample, default part, full pattern, playback, undo and save");
        }finally{dir.Delete(true);}
    }
}
