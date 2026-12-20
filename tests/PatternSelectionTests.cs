namespace VolcaDesk;

sealed partial class PatternWindow {
    internal void ClickPatternRow(int i,Keys keys=Keys.None,bool track=false){
        var old=SelectionKeys;
        SelectionKeys=()=>keys;
        var r=track?TrackArea(i):PatternArea(i);
        try{Mouse(r.Left+20,r.Top+r.Height/2);}
        finally{SelectionKeys=old;}
    }
}

sealed partial class PatternEditor {
    internal void ChoosePart(int i,Keys keys=Keys.None){
        var old=SelectionKeys;
        SelectionKeys=()=>keys;
        var r=RegionFor(Parts+i);
        try{Mouse(r.Left+r.Width/2,r.Top+r.Height/2);}
        finally{SelectionKeys=old;}
    }
}

static partial class Tests {
    static void PatternSelectionTests(string? preview){
        using var io=Music();
        for(int p=0;p<10;p++){
            int at=Library.PartOffset(p);
            var data=io.source.Patterns[0];
            data[at]=(byte)p;
            data[at+10]=(byte)(42+p);
            data[at+300]=(byte)(111-p);
        }
        var wire=new RecordingVolca(io);
        bool accept=false;int prompts=0;
        using var form=new Desk{
            OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
            ShowPrompt=page=>{prompts++;return page.Buttons[accept?0:1];}
        };
        form.Show();Application.DoEvents();
        var ws=form.Workspace;
        var list=ws.Patterns;
        var editor=ws.Editor;
        var read=form.Transfer();Until(()=>read.IsCompleted);read.GetAwaiter().GetResult();
        Library Bank()=>form.PendingBank!;
        var start=Bank();
        const Keys ctrl=Keys.Control,shift=Keys.Shift,undo=ctrl|Keys.Z;
        list.ClickPatternRow(1);list.ClickPatternRow(3,shift);list.ClickPatternRow(2,ctrl);
        Library.Check(list.SelectedPatterns.SequenceEqual([1,3]),"Ctrl usuwa pozycję z zakresu");
        list.ClickPatternRow(5,ctrl);list.ClickPatternRow(7,ctrl|shift);
        Library.Check(list.SelectedPatterns.SequenceEqual([1,3,5,6,7]),"Dodawanie zakresu patternów");
        list.Press(Keys.Delete);
        Library.Check(prompts==1 && Bank()==start,"Anulowanie usunięcia grupy");
        accept=true;list.Press(Keys.Delete);
        Library.Check(prompts==2 && form.Changes.Indices(true).SequenceEqual([1,3,5,6,7]) &&
            list.SelectedPatterns.All(i=>Library.PatternEmpty(Bank().Patterns[i])) &&
            Bank().Slots.SequenceEqual(start.Slots),"Kasowanie tylko wybranych patternów");
        list.Press(undo);
        Library.Check(Bank().SameContents(start) && !form.Changes.Any,"Cofnięcie całej grupy");
        list.Press(ctrl|Keys.Down);
        Library.Check(list.SelectedPatterns.SequenceEqual([2,4,6,7,8]) &&
            Bank().PatternName(6)==start.PatternName(5) && Bank().PatternName(5)==start.PatternName(8),
            "Kolejność patternów po przesunięciu");
        list.Press(undo);Library.Check(Bank().SameContents(start) && list.Index==7,"Cofnięcie przesunięcia patternów");
        list.Press(ctrl|Keys.A);
        Library.Check(list.SelectedPatterns.Length==16,"Wszystkie patterny");
        editor.DrawSteps(3,3);
        Library.Check(form.Changes.Indices(true).Length==16,"Uderzenie we wszystkich patternach");
        editor.Press(undo);Library.Check(Bank().SameContents(start),"Wspólne cofnięcie w edytorze");
        list.Press(Keys.Home);
        list.Press(shift|Keys.Down);
        Library.Check(list.SelectedPatterns.SequenceEqual([0,1]),"Shift+strzałka na patternach");
        list.ClickPatternRow(0);
        list.ClickPatternRow(1,track:true);
        list.ClickPatternRow(4,shift,true);list.ClickPatternRow(2,ctrl,true);
        Library.Check(list.SelectedParts.SequenceEqual([1,3,4]) && editor.Part==4 && list.Index==0,"Zaznaczanie tracków");
        list.Press(ctrl|Keys.Up);
        Library.Check(list.SelectedParts.SequenceEqual([0,2,3]) && Bank().GetTrack(0,0)==start.GetTrack(0,1) &&
            Bank().Patterns[0][Library.PartOffset(0)+300]==110,"Przeniesienie automatyki tracku");
        editor.Press(undo);
        Library.Check(Bank().SameContents(start) && list.SelectedParts.SequenceEqual([1,3,4]),"Cofnięcie tracków");
        editor.Wheel(80,215,1);
        for(int i=0;i<10;i++)Library.Check(Bank().Patterns[0][Library.PartOffset(i)+10]==42+i+(i is 1 or 3 or 4?5:0),"Relatywne wartości");
        editor.Press(undo);
        editor.PickSlot(5);
        Library.Check(Bank().GetTrack(0,1).Slot==5 && Bank().GetTrack(0,3).Slot==5 &&
            Bank().GetTrack(0,4).Slot==5 && Bank().GetTrack(0,2).Slot==2,"Grupowe przypisanie sampla");
        list.Press(undo);
        editor.ChoosePart(2);editor.ChoosePart(4,shift);editor.ChoosePart(8,ctrl);
        Library.Check(list.SelectedParts.SequenceEqual([2,3,4,8]),"Zaznaczenie w edytorze");
        editor.DrawSteps(5,7);
        foreach(int i in list.SelectedParts)Library.Check((Bank().GetTrack(0,i).Steps&0xe0)==0xe0,"Malowanie grupowe");
        editor.Press(undo);
        editor.DrawSteps(4,6,true);
        Library.Check(Bank().ActiveSteps(0)==0xff8f && Bank().GetTrack(0,4)==start.GetTrack(0,4),"Jeden wspólny krok aktywny");
        editor.Press(undo);
        editor.Mouse(48,249);
        Library.Check(list.SelectedParts.All(p=>(Bank().Patterns[0][Library.PartOffset(p)+9]&16)==0),"Wspólne wyciszenie");
        editor.Press(undo);
        if(preview!=null){
            foreach(var w in new DeckWindow[]{list,editor}){
                using var bmp=new Bitmap(w.Width,w.Height);
                w.DrawToBitmap(bmp,w.ClientRectangle);
                bmp.Save(Path.ChangeExtension(preview,w==list?"group-list.png":"group-editor.png"));
            }
        }
        list.Press(Keys.Delete);
        Library.Check(prompts==3 && list.SelectedParts.All(p=>Bank().DefaultPart(0,p)) &&
            Bank().GetTrack(0,1)==start.GetTrack(0,1) && Bank().PatternName(0)==start.PatternName(0) &&
            Bank().Slots.SequenceEqual(start.Slots),"Delete tracków nie usuwa patternu ani sampli");
        list.Press(undo);editor.Press(ctrl|Keys.A);
        Library.Check(list.SelectedParts.Length==10 && list.SelectedPatterns.SequenceEqual([0]),"Ctrl+A w edytorze");
        editor.Press(Keys.Home);editor.Press(shift|Keys.End);editor.Press(shift|Keys.Up);
        Library.Check(list.SelectedParts.Length==9,"Zmiana zakresu klawiaturą");
        editor.ChoosePart(1);editor.ChoosePart(1,ctrl);editor.Press(Keys.Delete);
        Library.Check(list.SelectedParts.Length==0 && prompts==3 && Bank().SameContents(start) && !form.Changes.Any &&
            wire.Messages.Count==0,"Puste zaznaczenie, cofanie grupowe lub niezamierzona wysyłka");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK pattern and track groups, shortcuts, moving, undo, delete, flags, slots, sliders and pads");
    }
}
