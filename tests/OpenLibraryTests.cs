using System.Diagnostics;
using System.IO.Compression;
namespace VolcaDesk;

sealed partial class Workspace {
    internal void ClickOpenLibrary(){
        Main.Mouse(19,16,pump:false);
        var item=menu.Items.OfType<ToolStripMenuItem>().Single(i=>i.ShortcutKeyDisplayString=="Ctrl+O");
        Library.Check(menu.Visible && item.Enabled && item.Text==T("&Otwórz bibliotekę…"),"Menu otwierania");
        item.PerformClick();menu.Close();Application.DoEvents();
    }
}

static partial class Tests {
    static Process RunShellTest(string path){
        var start=new ProcessStartInfo("dotnet"){UseShellExecute=false,CreateNoWindow=true};
        start.ArgumentList.Add(typeof(Tests).Assembly.Location);
        start.ArgumentList.Add("--test-open");
        start.ArgumentList.Add(path);
        return Process.Start(start)!;
    }
    // Dwa rzeczywiste uruchomienia wersji testowej. Żadne nie może dotknąć MIDI ani ustawień użytkownika.
    static void ShellLibraryTest(string path){
        bool first=Path.GetFileName(path)=="A ą.vlcspllib";
        int prompts=0;
        Process? second=null;
        using var limit=new System.Windows.Forms.Timer{Interval=12000};
        var app=new DeskApplication(()=>{
            Library.Check(first,"Dwuklik otworzył drugie okno główne");
            var form=new Desk{ProbeUsb=(_,_)=>null,OpenPort=_=>throw new Exception("MIDI")};
            limit.Tick+=(_,_)=>form.Close();limit.Start();
            form.ShowPrompt=page=>{
                string target=Path.Combine(Path.GetDirectoryName(path)!,"B ż.VLCSPLLIB");
                Library.Check(page.Body.Contains(++prompts==1?path:target) && page.DefaultButton==page.Cancel,"Plik z Windows");
                if(prompts==1)second=RunShellTest(target);
                else form.BeginInvoke(form.Close);
                return page.Cancel;
            };
            return form;
        });
        app.Run([path]);
        if(first){
            using(second)Library.Check(prompts==2 && second!=null && second.WaitForExit(5000) && second.ExitCode==0,
                "Przekazanie biblioteki do działającej aplikacji");
        }
    }

    static void OpenLibraryTests(){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-open-");
        try{
            string FileAt(string name)=>Path.Combine(dir.FullName,name);
            string a=FileAt("A ą.vlcspllib"),b=FileAt("B ż.VLCSPLLIB"),bad=FileAt("Z.vlcspllib");
            var bank=Library.Empty();
            bank.Slots[0]=new("Kick",65535,16384,new byte[3500]);
            bank.Patterns[0][Library.PartOffset(0)+2]=1;
            bank.Save(a);
            var other=bank.Changed(0,bank.Slots[0] with{Name="Snare",Level=21000,Speed=8000});
            other.Save(b);
            File.Copy(a,bad);
            using(var zip=ZipFile.Open(bad,ZipArchiveMode.Update)){
                using var last=zip.GetEntry("Prog_015.prog_bin")!.Open();
                last.Position=50;last.WriteByte(1);
            }
            SampleEdit.Export(FileAt("1.wav"),new byte[3500],1,31250);
            SampleEdit.Export(FileAt("Y.wav"),new byte[4300],1,31250);
            using(var first=RunShellTest(a))
                Library.Check(first.WaitForExit(23000) && first.ExitCode==0,"Start z plikiem i dwuklik w drugiej instancji");
            Console.WriteLine("OK Windows library startup and second process handoff with Unicode and spaces");
            string choose="Anuluj",pick=a,notice="";
            int prompts=0,opens=0;
            using var form=new Desk{
                OpenPort=_=>{opens++;throw new Exception("MIDI");},ProbeUsb=(_,_)=>null,OpenAudio=()=>new OutputStub(),
                PickLibrary=d=>{d.FileName=pick;return DialogResult.OK;},
                PickFile=d=>DialogResult.Cancel,
                ShowPrompt=page=>{
                    prompts++;notice=page.Heading+"\n"+page.Text;
                    if(page.Buttons.Count==1)return page.Cancel;
                    Library.Check(page.DefaultButton==page.Cancel && page.Heading=="Otworzyć bibliotekę?","Potwierdzenie otwarcia");
                    return page.Buttons.Single(q=>q.Text==choose);
                }
            };
            form.Show();Application.DoEvents();
            var ws=form.Workspace;var files=ws.Explorer;
            ws.Arrange(new Rectangle(0,0,1920,1020),1,false);
            files.Browse(dir.FullName);Until(()=>files.Files.Count==5);
            int Row(string path)=>files.Files.ToList().FindIndex(f=>f.Path==path);
            files.ClickFile(Row(a));
            Library.Check(prompts==1 && notice.Contains(a) && form.PendingBank==null,"Anulowanie z Eksploratora");
            files.Press(Keys.Delete);files.Press(Keys.Down);
            Library.Check(prompts==1 && File.Exists(a) && files.SelectedPaths.Single()==b,"Strzałka i Delete na bibliotece");
            files.Press(Keys.Control|Keys.A);
            Library.Check(files.SelectedPaths.SequenceEqual([FileAt("1.wav"),FileAt("Y.wav")]),"Ctrl+A obejmuje tylko dźwięki");
            files.ClickFile(0);Until(()=>!form.OpeningAudio);
            files.ClickFile(Row(FileAt("Y.wav")),Keys.Shift);
            Library.Check(files.SelectedPaths.Length==2,"Zakres przez pliki bibliotek");
            form.Navigate(1);Until(()=>!form.OpeningAudio);
            Library.Check(form.Disk?.FilePath==FileAt("Y.wav") && prompts==1,"Odsłuch omija biblioteki");
            choose="Otwórz";
            ws.ClickOpenLibrary();Until(()=>!form.Importing);
            Library Current()=>form.PendingBank!;
            Library.Check(Current().SameContents(bank) && form.CopyPath==a && form.Status=="OTWARTO" && form.Disk==null &&
                form.Changes.Local && form.CanSend(false) && form.CanSend(true) && form.Changes.Samples.Count(v=>v)==1 &&
                ws.Patterns.Bank==Current() && ws.Samples.Bank==Current(),"Otwórz bibliotekę z menu bez Volki");
            form.SetName(false,0,"Drum");
            var dirty=Current();
            choose="Anuluj";files.ClickFile(Row(b));
            Library.Check(notice.Contains("niezapisane") && Current()==dirty && form.CopyPath==null,"Anulowanie przy zmianach");
            choose="Otwórz bez zapisu";files.ClickFile(Row(bad));Until(()=>!form.Importing);
            Library.Check(notice.Contains("Nie otwarto biblioteki") && Current()==dirty && form.CopyPath==null &&
                Library.OpenFile(a).SameContents(bank),"Błędna suma ostatniego patternu musi zachować zmiany");
            choose="Zapisz i otwórz";files.ClickFile(Row(b));Until(()=>!form.Importing);
            Library.Check(Current().SameContents(other) && form.CopyPath==b && Library.OpenFile(a).SameContents(dirty),
                "Zapis poprzedniego pliku i odczyt drugiej biblioteki");
            form.UndoLibrary();
            Library.Check(Current().SameContents(other),"Historia cofania poprzedniej biblioteki");
            form.SetName(false,0,"Clap");form.Press(Keys.Control|Keys.S);
            Library.Check(Library.OpenFile(b).Slots[0].Name=="Clap" && form.CopyPath==b,"Ctrl+S po otwarciu z dysku");
            form.SetName(false,0,"Tom");
            choose="Otwórz bez zapisu";form.Press(Keys.Control|Keys.O);Until(()=>!form.Importing);
            Library.Check(Current().SameContents(dirty) && Library.OpenFile(b).Slots[0].Name=="Clap","Ctrl+O bez zapisu");
            string blank=FileAt("Empty.vlcspllib");
            Library.Empty().Save(blank);
            choose="Otwórz";pick=blank;form.Press(Keys.Control|Keys.O);Until(()=>!form.Importing);
            Library.Check(form.VolcaStatus=="BIBLIOTEKA LOKALNA" && !form.CanSend() && Current().Used==0,
                "Pusta biblioteka z dysku nie jest potwierdzeniem wysyłki");
            form.Changes.Reset(dirty,false);
            choose="Otwórz";files.ClickFile(Row(b));Until(()=>!form.Importing);
            Library.Check(!form.Changes.Local && form.Changes.Indices(false).SequenceEqual([0]) &&
                !form.Changes.Patterns.Contains(true) && opens==0,"Otwarcie zachowuje ostatni odczyt i nie używa MIDI");
            form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK library menu, Explorer, cancel, save, discard, invalid checksum, Ctrl+O/S, audio-only selection and device baseline");
        }finally{dir.Delete(true);}
    }
}
