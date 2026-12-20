namespace VolcaDesk;

sealed partial class SampleWindow {
    internal int FirstVisibleSlot=>First;
}

sealed partial class PatternWindow {
    internal void ClickGrid(int part,int step,bool right=false,int end=-1,bool abandon=false){
        var button=right?MouseButtons.Right:MouseButtons.Left;
        MouseEventArgs At(int i){
            var r=GridRect(TrackArea(part),i);
            return new(button,1,(int)Math.Round((r.X+r.Width/2)*ScaleUI),(int)Math.Round((r.Y+r.Height/2)*ScaleUI),0);
        }
        OnMouseDown(At(step));
        if(end>=0)OnMouseMove(At(end));
        if(abandon)Capture=false;
        OnMouseUp(At(end<0?step:end));
        OnMouseLeave(EventArgs.Empty);Application.DoEvents();
        Library.Check(!Capture && gridDraft==null && down==0 && !patternMenu.Visible,"Gest na siatce nie został zakończony");
    }
    internal void CheckGridLayout(){
        var initial=Bounds;
        foreach(float scale in new[]{.7f,1f,1.3f}){
            Size=SizeAt(scale);
            for(int part=0;part<10;part++)for(int s=0;s<16;s++){
                var cell=GridRect(TrackArea(part),s);
                int x=(int)(Math.Round((cell.X+cell.Width/2)*ScaleUI)/ScaleUI);
                int y=(int)(Math.Round((cell.Y+cell.Height/2)*ScaleUI)/ScaleUI);
                Library.Check(HitBody(x,y)==GridBase+16*part+s && GridPad(cell.Right,y)==null,
                    $"Pozycja pada {scale}, {part}, {s}");
            }
        }
        Bounds=initial;
    }
    internal void CheckPlayheadPad(){
        int line=HeadX();
        Library.Check(line>=Grid && line<Step(1) && HitBody(line,TrackTop-6)==Timeline &&
            HitBody(line,GridRect(TrackArea(0),0).Top+7)==GridBase,"Kreska odtwarzania zasłoniła pad lub oś czasu");
    }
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
    static void QuickGridTests(){
        using var io=new Fixture();
        io.source.Patterns[0]=Library.BlankPattern();
        io.source.Patterns[1]=Library.BlankPattern();
        var wire=new RecordingVolca(io);
        using var form=new Desk{ProbeUsb=(_,_)=>null,OpenPort=_=>wire,OpenAudio=()=>new OutputStub()};
        form.Show();Application.DoEvents();
        var read=form.Transfer();Until(()=>read.IsCompleted);read.GetAwaiter().GetResult();
        var ws=form.Workspace;
        var list=ws.Patterns;
        var editor=ws.Editor;
        Library Bank()=>form.PendingBank!;
        var start=Bank();
        const Keys undo=Keys.Control|Keys.Z;
        list.CheckGridLayout();
        list.ClickGrid(9,15);
        Library.Check(!editor.Visible && editor.Part==9 && Bank().GetTrack(0,9).Steps==0x8000 &&
            Bank().ActiveSteps(0)==65535 && form.CanSend(true) && !form.CanSend(false),"Pad 16 w tracku 10 bez otwierania edytora");
        list.ClickGrid(3,15,true);
        Library.Check(Bank().ActiveSteps(0)==0x7fff && Bank().GetTrack(0,9).Steps==0x8000,"Wyłączenie kroku zachowuje uderzenie");
        list.ClickGrid(0,15,true);
        list.ClickGrid(9,15);
        Library.Check(Bank().SameContents(start) && !form.Changes.Any,"Powrót do oryginału");
        list.ClickGrid(0,0,false,15,abandon:true);
        Library.Check(Bank().SameContents(start),"Przerwane malowanie");
        list.ClickGrid(1,10,false,6);
        Library.Check(Bank().GetTrack(0,1).Steps==0x7c0 && !editor.Visible,"Malowanie kroków wstecz");
        list.Press(undo);
        Library.Check(Bank().SameContents(start),"Jedno Ctrl+Z cofa gest");
        form.SelectSound(true,0);form.PlaySound();
        list.CheckPlayheadPad();
        list.ClickGrid(0,0);
        Library.Check(form.Audio.Head.State==Transport.Playing && !form.Audio.Scrubbing &&
            Bank().GetTrack(0,0).Steps==1 && !editor.Visible,"Kliknięcie pada podczas odtwarzania");
        list.Press(undo);
        form.StopAudio();
        list.ClickPatternRow(0,track:true);
        list.ClickPatternRow(2,Keys.Control,true);
        list.ClickGrid(0,0,false,3);
        Library.Check(editor.Visible && editor.Part==0 && Bank().GetTrack(0,0).Steps==15 && Bank().GetTrack(0,2).Steps==15 &&
            Bank().GetTrack(0,1).Steps==0,"Edycja grupy tracków w siatce");
        editor.Press(undo);
        list.ClickPatternRow(0);list.ClickPatternRow(1,Keys.Shift);
        list.ClickGrid(5,7,false,8);
        Library.Check(Bank().GetTrack(0,5).Steps==384 && Bank().GetTrack(1,5).Steps==384 &&
            form.Changes.Indices(true).SequenceEqual([0,1]),"Edycja grupy patternów");
        list.ClickGrid(2,7,true,8);
        Library.Check(Bank().ActiveSteps(0)==0xfe7f && Bank().ActiveSteps(1)==0xfe7f,"Aktywne kroki w grupie");
        list.Press(undo);list.Press(undo);
        Library.Check(Bank().SameContents(start) && wire.Messages.Count==0 && !form.Changes.Any,"Lista i edytor współdzielą historię");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK quick hits in list, 160 cells at three sizes, playback, right-click active steps, drag both ways, groups, cancel, undo");
    }
    static void EmptyPatternNavigationTests(){
        using var io=Example();
        io.source.Patterns[1]=Library.BlankPattern();
        io.source.Patterns[2][Library.PartOffset(0)]=70; // Rytm jest, ale slot nie zawiera nagrania.
        io.source.Patterns[2][Library.PartOffset(1)]=0;
        var wire=new RecordingVolca(io);
        using var form=new Desk{
            OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
            ShowPrompt=p=>p.Buttons.Single(b=>b.Text=="Usuń z biblioteki")
        };
        form.Show();Application.DoEvents();
        var read=form.Transfer();Until(()=>read.IsCompleted);read.GetAwaiter().GetResult();
        var ws=form.Workspace;
        var list=ws.Patterns;
        var samples=ws.Samples;
        var editor=ws.Editor;
        list.ClickPatternRow(0);
        samples.SelectSlots([157,199],199);
        int first=samples.FirstVisibleSlot;
        void Stayed(string why)=>Library.Check(first>0 && samples.FirstVisibleSlot==first &&
            samples.Selection==199 && samples.SelectedSlots.SequenceEqual([157,199]),why);
        list.ClickPatternRow(1);
        Stayed("Pusty pattern przeniósł Bibliotekę na 000");
        Library.Check(list.Index==1 && form.Audio.Head.Pattern && editor.Visible,"Wybór pustego patternu");
        list.Press(Keys.Control|Keys.Up);
        Stayed("Przesunięcie pustego patternu zmieniło pozycję Biblioteki");
        list.Press(Keys.Control|Keys.Z);
        Stayed("Cofnięcie przesunięcia pustego patternu zmieniło pozycję Biblioteki");
        list.ClickPatternRow(1,track:true);
        Stayed("Nieużywany track 02 wybrał nagranie 001");
        Library.Check(editor.Part==1,"Wybór tracku w edytorze");
        editor.ChoosePart(0);
        editor.Press(Keys.Right);
        Stayed("Strzałka do patternu z brakującym nagraniem zmieniła zaznaczenie");
        list.ClickPatternRow(0,track:true);
        list.Press(Keys.Enter);
        Stayed("Track bez nagrania przesunął listę");
        Library.Check(form.Audio.Head.Pattern && form.Audio.Head.State==Transport.Stopped,"Odtwarzanie pustego tracku");
        editor.ChoosePart(1);
        Library.Check(samples.FirstVisibleSlot==0 && samples.Selection==0,"Track z nagraniem w slocie 000");
        list.ClickPatternRow(1);
        editor.ChoosePart(0);
        samples.SelectSlots([157,199],199);
        editor.Press(Keys.Space);
        editor.ChoosePart(1);
        Stayed("Pusty track w czasie odtwarzania");
        form.StopAudio();
        list.Press(Keys.Left);
        samples.SelectSlots([157,199],199);
        list.Press(Keys.Delete);
        Stayed("Wyczyszczenie patternu zmieniło pozycję Biblioteki");
        editor.Close();ws.ApplySettings(UiLanguage.Polish,ws.Theme,true,false);
        list.ClickPatternRow(0,track:true);
        Stayed("Pusty track z wyłączonym otwieraniem edytora");
        form.DropOnPattern(0,0,0);
        samples.SelectSlots([157,199],199);
        list.ClickPatternRow(0,track:true);
        Library.Check(samples.Selection==0 && samples.FirstVisibleSlot==0 && wire.Messages.Count==0,
            "Ręcznie przypisany sampel 000 bez uderzeń");
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK empty pattern and missing sample preserve library scroll and selection, valid slot 000 still follows");
    }

    static void PatternSelectionTests(string? preview){
        QuickGridTests();
        EmptyPatternNavigationTests();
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
