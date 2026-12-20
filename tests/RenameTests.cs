using System.IO.Compression;
using System.Xml.Linq;
namespace VolcaDesk;

sealed partial class PatternWindow {
    internal void RightClickPattern(bool track=false,bool import=false){
        int x=(int)Math.Round((track?220:55)*ScaleUI),y=(int)Math.Round((track?110:86)*ScaleUI);
        OnMouseDown(new(MouseButtons.Right,1,x,y,0));
        OnMouseUp(new(MouseButtons.Right,1,x,y,0));
        if(track){Library.Check(!patternMenu.Visible,"Menu patternu na tracku");return;}
        Library.Check(patternMenu.Visible && menuPattern==1 && patternMenu.Items[0].Text=="Zmień nazwę…",
            "Brak zmiany nazwy drugiego patternu");
        Library.Check(patternMenu.Items[1].Text=="Importuj pattern… (beta)","Brak importu pod prawym przyciskiem");
        patternMenu.Items[import?1:0].PerformClick();
        patternMenu.Close();Application.DoEvents();
    }
}

static partial class Tests {
    static void RenameTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-rename-");
        try{
            string path=Path.Combine(dir.FullName,"test.vlcspllib");
            using var io=Music();
            var wire=new RecordingVolca(io);
            using var form=new Desk{
                OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                PickFile=d=>{d.FileName=path;return DialogResult.OK;},
                ShowPrompt=page=>throw new Exception(page.Text)
            };
            form.Show();Application.DoEvents();
            var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            var ws=form.Workspace;
            var samples=ws.Samples;var patterns=ws.Patterns;
            samples.Size=samples.Design;patterns.Size=patterns.Design;
            Library Current()=>form.PendingBank!;
            var original=Current();
            Library.Check(form.SaveBank(),"Tworzenie biblioteki do zmiany nazwy");
            const string entry="Smpl_005.smpl_info";
            using(var zip=ZipFile.Open(path,ZipArchiveMode.Update)){
                using var stream=zip.GetEntry(entry)!.Open();
                var xml=XElement.Load(stream);
                xml.SetElementValue("Author","autor");
                xml.SetElementValue("Comment","opis");
                stream.SetLength(0);stream.Position=0;xml.Save(stream);
            }
            void Rename(bool pattern,string value,bool cancel=false){
                Exception? failure=null;
                using var timer=new System.Windows.Forms.Timer{Interval=60};
                timer.Tick+=(_,_)=>{
                    var dialog=Application.OpenForms.OfType<RenameDialog>().FirstOrDefault();
                    if(dialog==null)return;
                    timer.Stop();
                    try{
                        var input=dialog.Input;
                        var ok=(Button)dialog.AcceptButton!;
                        int limit=pattern?32:24;
                        Library.Check(!ok.Enabled && input.Text==(pattern?"Groove A":"Slot 5"),"Nazwa wiersza w oknie edycji");
                        input.Text="Rytm ą";Library.Check(!ok.Enabled,"Przyjęto znak spoza ASCII");
                        input.Text=new string('x',limit+1);Library.Check(!ok.Enabled,"Ciche skrócenie nazwy");
                        input.Text=new string('x',limit);Library.Check(ok.Enabled,"Odrzucono poprawną nazwę");
                        input.Text=" ";Library.Check(ok.Enabled==pattern,"Pusta nazwa sampla lub usunięcie nazwy patternu");
                        input.Text=value;Library.Check(ok.Enabled,"Nie można zatwierdzić nazwy");
                        if(preview!=null && !pattern && !cancel){
                            using var bmp=new Bitmap(dialog.Width,dialog.Height);
                            dialog.DrawToBitmap(bmp,new Rectangle(Point.Empty,dialog.Size));
                            bmp.Save(Path.ChangeExtension(preview,"rename.png"));
                        }
                        if(cancel)dialog.CancelButton!.PerformClick();else ok.PerformClick();
                    }catch(Exception e){failure=e;}
                    finally{if(dialog.Visible)dialog.Close();}
                };
                timer.Start();
                if(pattern)patterns.RightClickPattern();else samples.RightClick(5,rename:true);
                if(failure!=null)throw failure;
                Library.Check(!timer.Enabled,"Nie otwarto okna zmiany nazwy");
            }
            samples.RightClick(0,export:false);
            patterns.RightClickPattern(track:true);
            form.SelectSound(false,1);form.PlaySound();Render(form.Audio,340);
            var head=form.Audio.Head;
            Rename(false,"Anuluj",true);Rename(true,"Anuluj",true);
            Library.Check(Current()==original && !form.Changes.Any,"Anulowanie zmieniło bank");
            const string name="Snare & Clap";
            Rename(false,name);
            Library.Check(Current().Slots[5]==(original.Slots[5] with{Name=name}) && original.Slots[5].Name=="Slot 5" &&
                form.Changes.Indices(false).SequenceEqual(new[]{5}) && !form.CanSend(true),"Zmiana nazwy lub danych sampla");
            Rename(true,"Fill");
            var expected=original.Patterns[1].ToArray();
            expected.AsSpan(16,32).Clear();"Fill"u8.CopyTo(expected.AsSpan(16));
            Library.Check(Current().Patterns[1].SequenceEqual(expected) && original.PatternName(1)=="Groove A" &&
                form.Changes.Indices(true).SequenceEqual(new[]{1}) && patterns.Index==0 && samples.Selection==1 &&
                form.Audio.Head==head,"Zmiana niewłaściwego wiersza, sekwencji lub odsłuchu");
            patterns.Press(Keys.Control|Keys.Z);
            Library.Check(Current().PatternName(1)=="Groove A" && !form.CanSend(true) && form.Audio.Head==head,"Cofnięcie nazwy");
            Rename(true,"Fill");
            form.SelectSound(false,5);
            var range=ws.Wave.Range(5);
            ws.Wave.Change(5,range with{Start=12});
            Library.Check(Current().Slots[5].Name==name && ws.Wave.Range(5).Start==12,"Przycięcie przywróciło starą nazwę");
            ws.Wave.Change(5,range,true);
            Library.Check(Current().Slots[5].Name==name && Current().Slots[5].Pcm==original.Slots[5].Pcm,"Cofnięcie przycięcia");
            samples.Press(Keys.Control|Keys.S);
            Library.Check(Current().Difference(path)==null && File.Exists(path+".vdesk.bak") &&
                form.CanSend(true) && form.CanSend(false) && wire.Messages.Count==0,"Zapis nazw w banku bez wysłania");
            using(var zip=ZipFile.OpenRead(path)){
                using var stream=zip.GetEntry(entry)!.Open();
                var xml=XElement.Load(stream);
                using var prog=zip.GetEntry("Prog_001.prog_info")!.Open();
                Library.Check((string?)xml.Element("Name")==name && (string?)xml.Element("Author")=="autor" &&
                    (string?)xml.Element("Comment")=="opis" && (string?)XElement.Load(prog).Element("Name")=="Fill",
                    "Metadane po zmianie nazw");
            }
            form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK rename menus, cancel, validation, playback, undo, Ctrl+S, metadata, no MIDI writes");
        }finally{dir.Delete(true);}
    }
}
