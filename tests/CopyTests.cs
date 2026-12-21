namespace VolcaDesk;

sealed partial class Desk {
    internal BankCopies History=>Copies;
    internal string? CopyPath=>currentCopy;
    internal bool Comparing=>comparing;
}
sealed partial class Workspace {
    internal void CheckCopyMenu(){
        Main.Mouse(19,16,pump:false);
        Library.Check(menu.Visible && !menu.Items.Cast<ToolStripItem>().Any(i=>i.Text?.Replace("&","").Contains("Porównaj")==true),
            "W menu pozostało ręczne porównanie kopii");
        Library.Check(menu.Items[1].Text==T("&Otwórz bibliotekę…") && menu.Items[2].Text==T("Ostatnio otwierane") &&
            menu.Items[4].Text==T("Zapisz &jako…") && menu.Items[5] is ToolStripSeparator &&
            menu.Items[3].ToolTipText==Main.CopyPath,"Polecenia zapisu lub ścieżka rozpoznanej kopii");
        menu.Close();Application.DoEvents();
    }
}

static partial class Tests {
    static void CopyTests(){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-copies-");
        string folder=Path.Combine(dir.FullName,"katalog");
        string first=Path.Combine(dir.FullName,"kopia banku.vlcspllib");
        string latest=Path.Combine(dir.FullName,"druga kopia.vlcspllib");
        string moved=Path.Combine(dir.FullName,"sesja – Łódź.vlcspllib");
        string other=Path.Combine(dir.FullName,"inny bank.vlcspllib");
        int asks=0,restarts=0,conflicts=0;
        Desk Start(string root){
            var form=new Desk{
                OpenPort=_=>new Fixture(),ProbeUsb=(_,_)=>null,
                RestartDevice=_=>{restarts++;return Task.FromResult(5);}
            };
            form.History.Folder=root;
            form.ShowConflict=dialog=>{conflicts++;return DialogResult.Cancel;};
            form.ShowPrompt=page=>{asks++;return page.Buttons.Single(b=>b.Text=="Nie zapisuj");};
            form.Show();Application.DoEvents();
            return form;
        }
        void Read(Desk form,string? expected){
            var read=form.Transfer(true);
            Until(()=>read.IsCompleted);
            read.GetAwaiter().GetResult();
            Library.Check(form.Status=="POBRANO" && form.CanSave && form.CopyPath==expected &&
                form.CanRelease && restarts==0,"Sprawdzanie ścieżki po pobraniu. "+form.Detail);
        }
        void Save(Desk form,string path){
            form.PickFile=dialog=>{dialog.FileName=path;return DialogResult.OK;};
            form.Press(Keys.Control|Keys.Shift|Keys.S);
            Library.Check(form.Status=="ZAPISANO" && form.CopyPath==path,"Zapis i zapamiętanie kopii");
        }
        void Close(Desk form,bool prompt){
            int before=asks;
            form.Close();Until(()=>form.IsDisposed);
            Library.Check(asks-before==(prompt?1:0),"Niewłaściwe pytanie przy zamknięciu");
        }
        try{
            Library bank;
            using(var form=Start(folder)){
                Read(form,null);
                bank=form.PendingBank!;
                Save(form,first);Save(form,latest);
                var ws=form.Workspace;
                foreach(var language in Enum.GetValues<UiLanguage>()){
                    ws.ApplySettings(language,ws.Theme,form.Audio.LoopPattern,ws.AutoEditor);
                    ws.CheckCopyMenu();
                }
                Close(form,false);
            }
            var key=bank.CopyKey();
            Library.Check(File.ReadAllText(Path.Combine(folder,key+".txt"))==latest,"Ostatnia z dwóch kopii");
            foreach(string field in new[]{"slot000","nazwa","poziom","szybkość","PCM","pattern"}){
                using var io=new Fixture();
                var changed=Protocol.Download(io,_=>{},default);
                var sample=changed.Slots[157];
                switch(field){
                    case "slot000":changed.Slots[0]=sample;break;
                    case "nazwa":changed.Slots[157]=sample with{Name="druga"};break;
                    case "poziom":changed.Slots[157]=sample with{Level=1};break;
                    case "szybkość":changed.Slots[157]=sample with{Speed=2};break;
                    case "PCM":sample.Pcm[^1]^=1;break;
                    case "pattern":changed.Patterns[15][7900]^=1;break;
                }
                Library.Check(changed.CopyKey()!=key && changed.Difference(first)!=null,"Pominięta zmiana "+field);
                if(field=="PCM"){
                    changed.Save(other);
                    var history=new BankCopies{Folder=folder};
                    Library.Check(history.Remember(changed,other),"Zapis ścieżki drugiego banku");
                    var lookup=new BankCopies{Folder=folder}.Compare(changed);
                    Until(()=>lookup.IsCompleted);
                    Library.Check(lookup.GetAwaiter().GetResult().Path==other,"Kopia drugiego banku");
                }
            }

            using(var locked=File.Open(latest,FileMode.Open,FileAccess.Read,FileShare.None))
            using(var form=Start(folder)){Read(form,null);Close(form,true);}
            using(var form=Start(folder)){
                Read(form,latest);
                Library.Check(form.Detail=="" && form.FileStatus=="BIBLIOTEKA ZAPISANA LOKALNIE","Ekranik powiela stan kopii");
                form.Workspace.CheckCopyMenu();
                Close(form,false);
            }
            using(var form=Start(folder)){
                Read(form,latest);
                File.Move(latest,moved);
                Read(form,null);
                Library.Check(form.PendingBank!.SameContents(bank) && form.CopyPath==null,"Przeniesiono kopię, zachowaj pobrany bank");
                Close(form,true);
                new BankCopies{Folder=folder}.Remember(bank,moved);
            }
            using(var form=Start(folder)){
                Read(form,moved);
                File.Copy(other,moved,true);
                Read(form,null);
                Close(form,true);
            }
            File.WriteAllText(moved,"uszkodzone archiwum");
            using(var form=Start(folder)){Read(form,null);Close(form,true);}
            File.Delete(moved);
            using(var form=Start(folder)){Read(form,null);Close(form,true);}
            File.WriteAllText(Path.Combine(folder,key+".txt"),"niewłaściwa ścieżka");
            using(var form=Start(folder)){Read(form,null);Close(form,true);}
            using(var form=Start(first)){
                Read(form,null);Save(form,moved);
                Library.Check(bank.Difference(moved)==null,"Błąd pamięci ścieżki utracił kopię");
                Close(form,false);
            }
            Library.Check(conflicts==1,"Monit tylko przy dostępnej poprawnej kopii o innej zawartości");
            Console.WriteLine("OK verified copies across restarts, two banks, latest path, locked and moved files, wrong data, broken links, missing archive, offline history");
        }finally{
            foreach(var path in new[]{first,latest,moved,other})File.Delete(path);
            if(Directory.Exists(folder)){
                foreach(string link in Directory.EnumerateFiles(folder,"*.txt"))File.Delete(link);
                File.Delete(Path.Combine(folder,"recent.json"));
                Directory.Delete(folder);
            }
            dir.Delete();
        }
    }
}
