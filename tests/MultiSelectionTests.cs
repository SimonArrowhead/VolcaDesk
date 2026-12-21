namespace VolcaDesk;

sealed partial class ExplorerWindow {
    internal void ClickFile(int index,Keys keys=Keys.None){
        var prior=SelectionKeys;SelectionKeys=()=>keys;
        try{Mouse(RightPane+24,TopRow+FileLine*(index-fileFirst)+6);}
        finally{SelectionKeys=prior;}
    }
    internal void DropSelectionOn(int slot){
        DraggingFile=true;
        try{Workspace.Samples.DropFiles(slot,SelectedPaths);}
        finally{DraggingFile=false;}
    }
    internal void DropOnFolder(string? path){
        int i=Array.FindIndex(nodes,n=>n.Path==path);
        if(path!=null)Library.Check(i>=treeFirst && i<treeFirst+Rows,"Widoczny folder docelowy");
        var pt=PointToScreen(new Point((int)((path==null?RightPane+30:30)*ScaleUI),
            (int)((TopRow+(path==null?0:i-treeFirst)*Line+8)*ScaleUI)));
        var e=new DragEventArgs(new DataObject(),0,pt.X,pt.Y,DragDropEffects.Copy|DragDropEffects.Move,DragDropEffects.None);
        OnDragEnter(e);
        Library.Check(e.Effect==DragDropEffects.Copy && dropFolder==(path??Folder),"Cel eksportu");
        OnDragDrop(e);
    }
}

sealed partial class SampleWindow {
    internal void ClickSlot(int index,Keys keys=Keys.None){
        var prior=SelectionKeys;SelectionKeys=()=>keys;
        try{Mouse(76,68+20*(index-First));}
        finally{SelectionKeys=prior;}
    }
    internal void DropFiles(int slot,string[] paths){
        if(slot<First || slot>=First+Rows)ScrollTo(slot-Rows/2);
        var pt=PointToScreen(new Point((int)(76*ScaleUI),(int)((68+20*(slot-First))*ScaleUI)));
        var data=new DataObject();data.SetData(DataFormats.FileDrop,paths);
        var e=new DragEventArgs(data,0,pt.X,pt.Y,DragDropEffects.Copy,DragDropEffects.None);
        OnDragEnter(e);
        Library.Check(e.Effect==DragDropEffects.Copy && dropSlot==slot,"Początek importu");
        OnDragDrop(e);
    }
    internal void DropOnExplorer(string? path=null){
        dragSlots=SelectedSlots;dragSlot=dragSlots[^1];
        try{Workspace.Explorer.DropOnFolder(path);}
        finally{dragSlots=[];dragSlot=-1;}
    }
}

static partial class Tests {
    static void MultiSelectionTests(string? preview){
        const Keys up=Keys.Control|Keys.Up,down=Keys.Control|Keys.Down,undo=Keys.Control|Keys.Z;
        var bank=Library.Empty();
        var busy=new Slot("Snare",65535,16384,[0,1]);
        bank.Slots[0]=bank.Slots[198]=busy;
        Library.Check(Placement.Plan(bank,3,198,SlotConflict.FirstFree).SequenceEqual(
            [new Placement(0,199),new(1,1),new(2,2)]),"Szukanie wolnych slotów po 199");
        Library.Check(Placement.Plan(bank,3,198,SlotConflict.Overwrite).SequenceEqual(
            [new Placement(0,198),new(1,199),new(2,1)]),"Nadpisywanie tylko do 199");
        Library.Check(Placement.Plan(bank,3,198,SlotConflict.Skip).SequenceEqual(
            [new Placement(1,199),new(2,1)]),"Pominięcie pliku i powrót na początek");
        Library.Check(Placement.Plan(bank,210,198,SlotConflict.FirstFree).Select(p=>p.Slot).Distinct().Count()==198,
            "Brak wolnych miejsc");
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-selection-");
        try{
            string FileAt(string name)=>Path.Combine(dir.FullName,name);
            var trash=dir.CreateSubdirectory("Kosz");
            var target=dir.CreateSubdirectory("WAV");
            string[] paths=["Bass","Clap","Hat","Kick","Snare"];
            paths=paths.Select(name=>FileAt(name+".wav")).ToArray();
            for(int i=0;i<paths.Length;i++)SampleEdit.Export(paths[i],new byte[6250+100*i],1,31250);
            string answer="Anuluj",notice="";
            int prompts=0;
            using var form=new Desk{
                OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                RecycleFile=path=>{
                    Library.Check(paths.Contains(path),"Spoza katalogu testu");
                    var destination=Path.Combine(trash.FullName,Path.GetFileName(path));
                    File.Move(path,destination);
                    return ()=>File.Move(destination,path);
                },
                PickFile=d=>{d.FileName=FileAt("Test.vlcspllib");return DialogResult.OK;},
                ShowPrompt=page=>{
                    prompts++;notice=(page.Heading??"")+" "+page.Text;
                    if(page.Buttons.Count==1)return page.Buttons[0];
                    Library.Check(page.DefaultButton?.Text=="Anuluj","Domyślne anulowanie");
                    return page.Buttons.Single(b=>b.Text==answer);
                }
            };
            form.Show();Application.DoEvents();
            var ws=form.Workspace;var files=ws.Explorer;var samples=ws.Samples;
            ws.Arrange(new Rectangle(0,0,1920,1020),1,false);
            files.Browse(dir.FullName);Until(()=>files.Files.Count==5);
            files.ClickFile(0);files.ClickFile(3,Keys.Control);files.ClickFile(2,Keys.Control);
            Until(()=>!form.OpeningAudio);
            Library.Check(files.SelectedPaths.SequenceEqual([paths[0],paths[2],paths[3]]),"Ctrl i kolejność plików");
            string[] Order()=>files.Files.Select(e=>e.Path).ToArray();
            files.Press(down);
            Library.Check(Order().SequenceEqual([paths[1],paths[0],paths[4],paths[2],paths[3]]) &&
                files.SelectedPaths.SequenceEqual([paths[0],paths[2],paths[3]]) && files.ActiveNumber==2 && paths.All(File.Exists),
                "Przesunięcie grupy w plikach zachowuje aktywny odsłuch, odstępy i ścieżki");
            files.Press(down);files.Press(undo);
            Library.Check(Order().SequenceEqual(paths) && files.ActiveNumber==1,"Blokada na końcu listy nie dodaje operacji");
            files.ClickFile(2,Keys.Control);
            Library.Check(files.SelectedPaths.SequenceEqual([paths[0],paths[3]]),"Ctrl wyłącza pozycję");
            files.ClickFile(0);files.ClickFile(3,Keys.Control);files.Press(Keys.Control|Keys.Shift|Keys.End);
            Until(()=>!form.OpeningAudio);
            Library.Check(files.SelectedPaths.SequenceEqual([paths[0],paths[3],paths[4]]),"Ctrl+Shift+End w plikach");
            files.Press(Keys.Control|Keys.A);
            Library.Check(files.SelectedPaths.SequenceEqual(paths),"Ctrl+A w plikach");
            files.ClickFile(2);files.ClickFile(0,Keys.Shift);Until(()=>!form.OpeningAudio);
            Library.Check(files.SelectedPaths.SequenceEqual(paths[..3]),"Shift wstecz w plikach");
            files.Illustrate(preview,"files-multi");
            void Drop(int index){
                files.DropSelectionOn(index);Until(()=>!form.Importing);
            }
            Drop(0);
            Library Current()=>form.PendingBank!;
            samples.Press(Keys.Control|Keys.Z);
            Library.Check(Current().Used==0 && !form.Changes.Any,"Cofnięcie pierwszego importu");
            Drop(0);
            Library.Check(Current().Used==3 && samples.SelectedSlots.SequenceEqual([0,1,2]),"Nowy bank z kilkoma samplami");
            files.ClickFile(2);files.ClickFile(3,Keys.Shift);Until(()=>!form.OpeningAudio);
            files.Press(up);
            Library.Check(Order().SequenceEqual([paths[0],paths[2],paths[3],paths[1],paths[4]]),"Pliki w górę");
            files.Browse(target.FullName);Until(()=>files.Folder==target.FullName);
            files.Press(undo);
            files.Browse(dir.FullName);Until(()=>files.Folder==dir.FullName);
            Library.Check(Order()[1]==paths[2],"Zmiana folderu zgubiła kolejność plików");
            files.Press(Keys.Control|Keys.A);Drop(12);
            Library.Check(Current().Slots[13].Name=="Hat" && Current().Slots[15].Name=="Clap","Kolejność importu z listy");
            files.Press(undo);
            Library.Check(Current().Used==8 && Order().SequenceEqual(paths) &&
                files.SelectedPaths.SequenceEqual([paths[2],paths[3]]),"Ctrl+Z osobno w Eksploratorze");
            samples.Press(undo);
            Library.Check(Current().Used==3,"Ctrl+Z osobno w Bibliotece");
            files.ClickFile(2);files.ClickFile(0,Keys.Shift);Until(()=>!form.OpeningAudio);
            samples.DropFiles(5,[paths[4]]);Until(()=>!form.Importing);
            var before=Current();
            Drop(4);
            Library.Check(Current()==before && notice.Contains("005") && prompts==1,"Anulowanie całej paczki");
            answer="Pomiń";Drop(4);
            Library.Check(Current().Slots[4].Name=="Bass" && Current().Slots[5].Name=="Snare" &&
                Current().Slots[6].Name=="Hat" && Current().Used==6,"Pomiń tylko plik kolidujący");
            answer="Pierwszy wolny slot";Drop(4);
            Library.Check(samples.SelectedSlots.SequenceEqual([7,8,9]) && Current().Slots[8].Name=="Clap",
                "Wolne miejsca od upuszczenia");
            var beforeOverwrite=Current();
            answer="Nadpisz sloty";Drop(4);
            Library.Check(Current().Used==9 && Current().Slots[5].Name=="Clap" && prompts==4,"Nadpisanie po jednej decyzji");
            samples.Press(Keys.Control|Keys.Z);
            Library.Check(Current().SameContents(beforeOverwrite),"Cofnięcie nadpisania całej grupy");
            Drop(4);
            before=Current();
            samples.DropFiles(10,[paths[0],FileAt("Brak.wav")]);Until(()=>!form.Importing);
            Library.Check(Current()==before && notice.Contains("Brak.wav"),"Niepełna paczka po błędzie");
            answer="Anuluj";
            samples.DropFiles(10,Enumerable.Repeat(paths[1],200).ToArray());
            Library.Check(Current()==before && notice.Contains("191 / 200") && !form.Importing,
                "Brak 9 miejsc i anulowanie częściowego importu");
            samples.DropFiles(10,Enumerable.Repeat(paths[1],100).ToArray());
            form.Press(Keys.Escape);Until(()=>!form.Importing);
            Library.Check(Current()==before,"Esc w głównym oknie podczas importu");
            Drop(199);
            Library.Check(samples.Selection==199 && samples.SelectedSlots.SequenceEqual([3,10,199]) &&
                Current().Slots[199].Name=="Bass" && Current().Slots[3].Name=="Clap" &&
                Current().Slots[10].Name=="Hat","Upuszczenie na 199 i wyszukiwanie od 000");
            answer="Usuń z biblioteki";samples.Press(Keys.Delete);
            Library.Check(Current().Used==9,"Usuwanie grupy z obu końców listy");
            before=Current();samples.Press(Keys.Home);
            samples.ClickSlot(4);samples.ClickSlot(6,Keys.Shift);samples.Press(Keys.Shift|Keys.Up);
            Library.Check(samples.SelectedSlots.SequenceEqual([4,5]),"Shift i cofnięcie końca zakresu");
            samples.ClickSlot(1,Keys.Control);samples.ClickSlot(5,Keys.Control);
            Library.Check(samples.SelectedSlots.SequenceEqual([1,4]),"Ctrl w Bibliotece");
            samples.ClickSlot(0);samples.ClickSlot(4,Keys.Control);samples.Press(Keys.Control|Keys.Shift|Keys.Down);
            Library.Check(samples.SelectedSlots.SequenceEqual([0,4,5]),"Ctrl+Shift+Down w Bibliotece");
            samples.Press(Keys.Control|Keys.A);
            Library.Check(samples.SelectedSlots.Length==9 && !samples.SelectedSlots.Contains(3),"Wszystkie zajęte sloty");
            samples.ClickSlot(0);samples.ClickSlot(2,Keys.Shift);
            samples.DropOnExplorer(target.FullName);Until(()=>!form.WritingAudio);
            Library.Check(target.GetFiles("*.wav").Length==3,"WAV w wybranym folderze");
            string name=FileAt("000 - Bass.wav");
            File.WriteAllBytes(name,[1,2,3]);
            samples.DropOnExplorer();Until(()=>!form.WritingAudio && files.Files.Count==9);
            Library.Check(File.ReadAllBytes(name).SequenceEqual(new byte[]{1,2,3}) &&
                DiskClip.Read(FileAt("000 - Bass (2).wav")).Compatible &&
                DiskClip.Read(FileAt("002 - Hat.wav")).Original.Pcm.Length==6450,"Eksport bez nadpisania pliku");
            answer="Anuluj";samples.Press(Keys.Delete);
            Library.Check(Current()==before && samples.SelectedSlots.Length==3,"Anulowanie usunięcia grupy");
            answer="Usuń z biblioteki";samples.Press(Keys.Delete);
            Library.Check(Current().Used==6 && paths.All(File.Exists) && form.SaveBank() &&
                Current().Difference(FileAt("Test.vlcspllib"))==null,"Usuwanie w banku i zapis bez zmian na dysku źródłowym");
            Until(()=>files.Files.Count==10 && files.Files.Count(f=>f.IsLibrary)==1);
            before=Current();
            files.ClickFile(4);files.ClickFile(6,Keys.Control);Until(()=>!form.OpeningAudio);
            Library.Check(files.SelectedPaths.SequenceEqual([paths[0],paths[2]]),"Wybór konkretnych ścieżek do usunięcia");
            answer="Anuluj";files.Press(Keys.Delete);
            Library.Check(paths.All(File.Exists) && notice.Contains("Bass.wav") && notice.Contains("Hat.wav"),"Anulowanie usunięcia plików");
            answer="Przenieś do Kosza";files.Press(Keys.Delete);
            Until(()=>files.Files.Count==8);
            Library.Check(Current()==before && trash.GetFiles().Length==2 && !File.Exists(paths[0]) &&
                File.Exists(paths[1]) && !File.Exists(paths[2]) && form.Clip==null,"Usunięcie tylko zaznaczonych plików");
            File.WriteAllBytes(paths[2],[1,2,3]);
            files.Press(undo);
            Library.Check(notice.Contains("zajęta") && !File.Exists(paths[0]) && File.ReadAllBytes(paths[2]).Length==3 &&
                trash.GetFiles().Length==2,"Konflikt przy przywracaniu nie nadpisuje ani nie rozdziela grupy");
            File.Delete(paths[2]);
            files.Press(undo);Until(()=>files.Files.Count==10);
            Library.Check(files.SelectedPaths.SequenceEqual([paths[0],paths[2]]) && trash.GetFiles().Length==0 &&
                paths.All(File.Exists) && Current()==before,"Cofnięcie całej grupy usuniętych plików");
            files.Press(Keys.Delete);Until(()=>files.Files.Count==8);
            files.ClickFile(4);Until(()=>!form.OpeningAudio);
            File.AppendAllText(paths[1],"zmiana");
            files.Press(Keys.Delete);
            Library.Check(trash.GetFiles().Length==2 && File.Exists(paths[1]) && notice.Contains("zmienił się"),
                "Ochrona pliku podmienionego na dysku");
            Until(()=>files.Files[4].Bytes==new FileInfo(paths[1]).Length);
            files.Press(undo);Until(()=>files.Files.Count==10);
            Library.Check(files.SelectedPaths.SequenceEqual([paths[0],paths[2]]) && paths.All(File.Exists),
                "Nieudana próba nie zasłania historii poprzedniego usunięcia");
            form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK Ctrl/Shift, Ctrl+A, Ctrl+arrows, Ctrl+Z, folder order, drag/drop, conflicts, wrap, import, WAV copies and Delete on both lists");
        }finally{dir.Delete(true);}
    }
}
