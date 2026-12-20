using System.Diagnostics;
using System.IO.Compression;
using System.Xml.Linq;
namespace VolcaDesk;

sealed partial class ExplorerWindow {
    // Prywatne nazwy katalogów komputera testowego nie powinny trafić na podgląd.
    internal void Illustrate(string? preview,string name="explorer"){
        if(preview==null)return;
        var prior=(Folder,nodes,treeFirst);
        Folder=@"D:\Audio\Sample Packs\One Shots";
        nodes=[new(@"D:\",0,@"D:\"),new(@"D:\Audio",1,"Audio"),new(@"D:\Audio\Sample Packs",2,"Sample Packs"),
            new(Folder,3,"One Shots"),new("Bębny",4,"Bębny"),new("Synth",4,"Syntezatory")];
        treeFirst=0;
        if(name.StartsWith("files-")){
            using var image=new Bitmap(Width,Height);
            DrawToBitmap(image,ClientRectangle);
            image.Save(Path.ChangeExtension(preview,name+".png"));
        }else Workspace.Preview(preview,name);
        (Folder,nodes,treeFirst)=prior;
    }
    internal void CheckFileSizes(string? preview){
        var prior=(Bounds,TreeHidden,fileFirst);
        Library.Check(files.All(f=>new FileInfo(f.Path).Length==f.Bytes),"Rozmiar pliku na dysku");
        Size=new(608,565);TreeHidden=true;
        Library.Check(!CompactFiles && HitBody(W-70,TopRow+Line+5)==FileBase+1,"Kolumna rozmiaru nie wskazuje drugiego pliku");
        Illustrate(preview,"files-wide");
        Size=new(405,420);TreeHidden=false;
        Library.Check(CompactFiles && HitBody(RightPane+24,TopRow+FileLine+25)==FileBase+1,"Rozmiar pod nazwą wskazuje zły plik");
        Illustrate(preview,"files-narrow");
        ScrollList(false,int.MaxValue);
        Library.Check(HitBody(RightPane+24,TopRow+FileHeight-2)==FileBase+files.Length-1,"Ostatni wiersz po przewinięciu");
        (Bounds,TreeHidden,fileFirst)=prior;
    }
}

sealed partial class SampleWindow {
    internal void DropRow(int row,string? file=null,int from=-1){
        var pt=PointToScreen(new Point((int)(76*ScaleUI),(int)((68+20*row)*ScaleUI)));
        var data=new DataObject();
        if(file!=null)data.SetData(DataFormats.FileDrop,new[]{file});
        var effects=from<0?DragDropEffects.Copy:DragDropEffects.Move;
        var e=new DragEventArgs(data,0,pt.X,pt.Y,effects,DragDropEffects.None);
        dragSlot=from;
        OnDragEnter(e);
        Library.Check(e.Effect==effects,"Odrzucono przeciąganie do listy");
        OnDragDrop(e);dragSlot=-1;
    }
}

static partial class Tests {
    static void ExplorerTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-audio-");
        try{
            string FileAt(string name)=>Path.Combine(dir.FullName,name);
            string source=FileAt("01 Łagodny bas.wav");
            string converted=FileAt("Volca.wav");
            string bankPath=FileAt("Zestaw.vlcspllib");
            var signal=new short[88200];
            for(int i=0;i<44100;i++){
                double gain=Math.Exp(-(i%11025)/3000d);
                signal[i*2]=(short)(gain*29000*Math.Sin(i*.085));
                signal[i*2+1]=(short)(gain*24000*Math.Sin(i*.083));
            }
            var bytes=new byte[signal.Length*2];Buffer.BlockCopy(signal,0,bytes,0,bytes.Length);
            SampleEdit.Export(source,bytes,2,44100);
            var original=File.ReadAllBytes(source);
            var imported=DiskClip.Read(source);
            Library.Check(!imported.Compatible && imported.Rate==44100 && imported.Channels==2 &&
                imported.Original is {Name:"01 Lagodny bas",Pcm.Length:62500},"Konwersja WAV stereo do 31 250 Hz");
            foreach(string name in new[]{"02 Kick.flac","03 Snare.mp3","04 Clap.aiff","05 Rim.ogg","06 Pad.m4a","07 Vox.opus","08 Hat.aac","09 Bass.wma"}){
                string target=FileAt(name);
                using var process=Process.Start(new ProcessStartInfo("ffmpeg.exe"){
                    UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-loglevel","error","-nostdin","-n","-i",source,target}
                })!;
                process.WaitForExit();
                var clip=DiskClip.Read(target);
                Library.Check(process.ExitCode==0 && !clip.Compatible && Math.Abs(clip.Original.Pcm.Length-62500)<6500,"Odczyt "+name);
                clip.Edit=clip.Edit with{End=20000,Level=32768,Speed=24576};
                var overwritten=clip.Save(target,true);
                Library.Check(overwritten.Original.Pcm.Length is >20000 and <36000 && overwritten.Channels==2,"Nadpisanie "+name);
            }
            Console.WriteLine("OK stereo WAV, FLAC, MP3, AIFF, OGG, M4A, Opus, AAC, WMA with speed, level and overwrite");
            string large=FileAt("10 Długi.wav");
            SampleEdit.Export(large,new byte[DiskClip.Limit+2],1,31250);
            Directory.CreateDirectory(FileAt("Bębny"));
            Directory.CreateDirectory(FileAt("Syntezatory"));
            string option="Anuluj",notice="";
            string pick=converted;
            using var form=new Desk{
                OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                PickFile=d=>{d.FileName=pick;return DialogResult.OK;},
                ShowPrompt=page=>{
                    notice=page.Text??"";
                    if(page.Buttons.Count==1){Console.WriteLine("Dialog: "+notice);return page.Buttons[0];}
                    return page.Buttons.Single(b=>b.Text==option);
                }
            };
            form.Show();Application.DoEvents();
            var ws=form.Workspace;var panel=ws.Explorer;var wave=ws.Wave;var samples=ws.Samples;
            ws.Arrange(new Rectangle(0,0,1920,1020),1,false);
            Library.Check(panel.Visible && panel.Right==form.Left && panel.Top==form.Top && panel.Bottom==samples.Bottom,"Lewy panel plików");
            ws.Pick("Eksplorator");Library.Check(!panel.Visible,"Zamknięcie Eksploratora");
            form.Press(Keys.F7);Library.Check(panel.Visible,"F7");
            panel.Browse(dir.FullName);Until(()=>panel.Files.Count==10);
            panel.CheckFileSizes(preview);
            Library.Check(panel.Files[0].Bytes==original.Length && panel.Files[0].Bytes!=imported.Original.Pcm.Length,
                "Rozmiar oryginalnego WAV przed konwersją");
            panel.Mouse(panel.TreeWidth+8,220);Library.Check(panel.TreeHidden,"Zwijanie drzewa w bok");
            panel.Mouse(21,220);Library.Check(!panel.TreeHidden,"Przywrócenie drzewa");
            panel.Mouse(260,90);Until(()=>!form.OpeningAudio);
            Library.Check(form.Disk!=null && wave.Visible && !form.CanSave && form.Audio.Head.Duration==1,"Kliknięcie pliku bez banku");
            form.PlaySound();Library.Check(form.Audio.Head.State==Transport.Playing,"Odsłuch pliku");form.StopAudio();
            var edit=wave.Range(0) with{Start=3125,End=28125,Speed=32768,Level=32768};
            wave.Change(0,edit);
            wave.Press(Keys.Control|Keys.Z);
            Library.Check(!form.Disk!.Dirty,"Cofnięcie pliku");
            wave.Change(0,edit);
            ws.Arrange(new Rectangle(0,0,1920,1020),1,false);
            ws.PickTheme(Appearance.Volca);
            panel.Illustrate(preview);
            wave.Mouse(-120,-16);
            Library.Check(notice.Contains(source) && File.ReadAllBytes(source).SequenceEqual(original),"Anulowanie nadpisania pliku");
            wave.Mouse(-57,-46);Until(()=>!form.WritingAudio);
            Until(()=>panel.Files.Any(f=>f.Path==converted && f.Bytes==new FileInfo(converted).Length));
            imported.Edit=edit;
            Library.Check(form.Disk!.Compatible && form.Disk.FilePath==converted && File.ReadAllBytes(source).SequenceEqual(original) &&
                form.Disk.Original.Pcm.Length==25000 && form.Disk.Original.Pcm.SequenceEqual(imported.Render().Pcm),
                "WAV dla Volki z edycją");
            samples.DropRow(0,source);Until(()=>!form.Importing);
            Library.Check(form.PendingBank is {Used:1,Size:62500} && form.Disk==null && form.VolcaStatus.Contains("NIEWYSŁANE"),"Import do nowego banku");
            pick=bankPath;samples.Press(Keys.Control|Keys.S);
            Library.Check(form.PendingBank!.Difference(bankPath)==null,"Zapis lokalnego banku");
            samples.DropRow(1,large);Until(()=>!form.Importing);
            Library.Check(form.PendingBank is {OverLimit:true,Used:2} && !form.CanSend(true) && !form.CanSend(false),
                "Plik ponad limitem musi trafić do banku i wyłączyć wysyłkę");
            option="Usuń z biblioteki";samples.Press(Keys.Delete);option="Anuluj";
            Library.Check(form.PendingBank is {OverLimit:false,Used:1},"Usunięcie za dużego pliku");
            var load=form.OpenAudioFile(large);Until(()=>load.IsCompleted);
            wave.Change(0,wave.Range(0) with{End=31250});
            panel.Press(Keys.Insert);Until(()=>!form.Importing);
            Library.Check(form.PendingBank is {Used:2,Size:125000} && form.Disk==null && form.Clip!.Dirty,"Import z edytora po skróceniu");
            samples.Press(Keys.Control|Keys.S);
            Library.Check(form.PendingBank!.Difference(bankPath)==null,"Dodanie do istniejącego archiwum");
            samples.DropRow(4,from:1);
            Library.Check(samples.Selection==4 && form.PendingBank!.Slots[4].Pcm.Length==62500,"Przeciąganie slotu z zachowaniem tracku");
            samples.Press(Keys.Control|Keys.Up);
            Library.Check(samples.Selection==3 && form.PendingBank!.Slots[3].Pcm.Length==62500,"Zamiana strzałką");
            samples.Press(Keys.Control|Keys.S);
            Library.Check(form.PendingBank!.Difference(bankPath)==null,"Zapis przełożonych slotów i patternów");
            samples.Press(Keys.Delete);Library.Check(form.PendingBank.Used==2,"Anulowanie usunięcia");
            option="Usuń z biblioteki";samples.Press(Keys.Delete);samples.Press(Keys.Control|Keys.S);
            Library.Check(form.PendingBank.Used==1 && File.Exists(large) && form.PendingBank.Difference(bankPath)==null,"Usunięcie tylko z biblioteki");
            option="Nie zapisuj";
            load=form.OpenAudioFile(source);Until(()=>load.IsCompleted);
            wave.Change(0,edit);option="Nadpisz oryginał";
            wave.Press(Keys.Control|Keys.S);Until(()=>!form.WritingAudio);
            Until(()=>panel.Files[0].Bytes==new FileInfo(source).Length && panel.Files[0].Bytes!=original.Length);
            var written=DiskClip.Read(source);
            Library.Check(written.Channels==2 && written.Rate==44100 && Math.Abs(written.Original.Pcm.Length-25000)<=2 &&
                form.PendingBank.Difference(bankPath)==null && !form.Disk!.Dirty,"Nadpisanie źródła z zachowaniem stereo");
            File.WriteAllBytes(source,original);
            wave.Change(0,wave.Range(0) with{Start=20});
            wave.Press(Keys.Control|Keys.S);Until(()=>!form.WritingAudio);
            Library.Check(File.ReadAllBytes(source).SequenceEqual(original) && notice.Contains("zmienił się na dysku"),"Zewnętrzna zmiana oryginału");
            option="Nie zapisuj";
            form.LayoutPath=FileAt("ui.json");
            panel.Mouse(panel.TreeWidth+8,220,-32);
            int treeWidth=panel.TreeWidth;
            Library.Check(treeWidth<ExplorerWindow.DefaultTreeWidth && !panel.TreeHidden,"Ustawienie drzewa przed zapisem");
            panel.TreeHidden=true;
            form.Close();Until(()=>form.IsDisposed);
            using var io=Example();
            using var second=new Desk{
                LayoutPath=form.LayoutPath,OpenPort=_=>io,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                PickFile=d=>{d.FileName=pick;return DialogResult.OK;},
                ShowPrompt=page=>{notice=page.Text??"";return page.Buttons.Single(b=>b.Text==option);}
            };
            second.Show();Application.DoEvents();
            ws=second.Workspace;panel=ws.Explorer;samples=ws.Samples;wave=ws.Wave;
            Until(()=>panel.Files.Count>0);
            Library.Check(panel.TreeHidden && panel.TreeWidth==treeWidth && panel.Folder==dir.FullName && panel.Visible,
                "Położenie, szerokość drzewa i katalog po restarcie");
            panel.TreeHidden=false;
            var receive=second.Transfer();Until(()=>receive.IsCompleted);
            pick=FileAt("Kopia.vlcspllib");
            var init=second.PendingBank!;
            Library.Check(second.SaveBank(),"Kopia pobranego banku");
            using(var zip=ZipFile.Open(pick,ZipArchiveMode.Update)){
                using var xml=zip.GetEntry("Smpl_001.smpl_info")!.Open();
                var meta=XElement.Load(xml);
                meta.SetElementValue("Author","autor");meta.SetElementValue("Comment","opis");
                xml.SetLength(0);meta.Save(xml);
            }
            second.SelectSound(false,1);
            var prior=wave.Range(1);
            wave.Change(1,prior with{Start=55,Level=32768});
            samples.DropRow(5,from:1);
            var swapped=second.PendingBank!;
            for(int i=0;i<16;i++)for(int t=0;t<10;t++)
                Library.Check(init.Slots[init.GetTrack(i,t).Slot].Name==swapped.Slots[swapped.GetTrack(i,t).Slot].Name,
                    "Pattern stracił powiązanie z dźwiękiem");
            Library.Check(wave.Range(5).Start==55 && second.SaveBank() && swapped.Difference(pick)==null,"Aktualizacja powiązanego archiwum");
            using(var zip=ZipFile.OpenRead(pick)){
                using var xml=zip.GetEntry("Smpl_005.smpl_info")!.Open();
                var meta=XElement.Load(xml);
                Library.Check((string?)meta.Element("Author")=="autor" && (string?)meta.Element("Comment")=="opis","Opis nie podąża za dźwiękiem");
            }
            var bankOutput=pick;
            pick=FileAt("Z banku.wav");
            second.SelectSound(false,2);
            wave.Hide();
            samples.RightClick(5);
            Library.Check(DiskClip.Read(pick).Original.Pcm.SequenceEqual(DiskClip.RenderSlot(swapped.Slots[5]).Pcm) &&
                !wave.Visible && samples.Selection==2 && second.Audio.Head.Index==2 && second.CopyPath==bankOutput,
                "Eksport innego sampla z menu Biblioteki przy zamkniętym Waveform");
            wave.Show();second.SelectSound(false,5);
            pick=bankOutput;
            wave.Press(Keys.Control|Keys.Z);
            Library.Check(wave.Range(5)==prior,"Cofanie po zamianie miejsc");
            option="Anuluj";samples.Press(Keys.Delete);
            Library.Check(notice.Contains("patterny") && second.PendingBank!.Used==init.Used,"Ostrzeżenie o trackach");
            samples.DropRow(5,converted);Until(()=>!second.Importing);
            Library.Check(second.PendingBank!.Slots[5].Name==init.Slots[1].Name,"Anulowanie zastąpienia");
            option="Nadpisz sloty";samples.DropRow(5,converted);Until(()=>!second.Importing);
            Library.Check(second.PendingBank!.Slots[5].Name=="Volca" && second.SaveBank() && second.PendingBank.Difference(pick)==null,
                "Zastąpienie zajętego slotu");
            var almost=Library.Empty();
            almost.Slots[0]=new Slot("pełny",65535,16384,new byte[DiskClip.Limit]);
            Library.Check(!almost.OverLimit && almost.Changed(1,imported.Render()).OverLimit &&
                !almost.Changed(0,imported.Render()).OverLimit,"Limit po zastąpieniu dźwięku");
            load=second.OpenAudioFile(source);Until(()=>load.IsCompleted);
            wave.Change(0,edit);
            ws.Arrange(new Rectangle(0,0,1920,1020),1.1f,false);
            panel.Mouse(-2,140,38);
            ws.Patterns.Mouse(2,90,25);
            panel.Illustrate(preview);
            if(preview!=null){
                WideWaveLayout(ws);
                ws.PickTheme(Appearance.Winamp);
                samples.Mouse(150,2,0,-24);
                wave.Mouse(150,2,0,-60);
                panel.Illustrate(preview,"shared");
            }
            option="Anuluj";second.Close();Application.DoEvents();
            Library.Check(!second.IsDisposed && second.Disk!.Dirty,"Anulowanie zamknięcia z niezapisanym nagraniem");
            option="Nie zapisuj";second.Close();Until(()=>second.IsDisposed);
            Console.WriteLine("OK restored folder, disk close guard, metadata, edits and undo move with samples, 160 pattern links, conflict, remaining space");
            Console.WriteLine("OK explorer, local preview, edit, cancel, save, export, size limit, drag/drop, add, swap, delete, archive");
        }finally{dir.Delete(true);}
    }
}
