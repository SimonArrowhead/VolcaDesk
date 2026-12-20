using System.IO.Compression;
namespace VolcaDesk;

static partial class Tests {
    static void BankConflictTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-conflict-");
        string FileAt(string name)=>Path.Combine(dir.FullName,name);
        string file=FileAt("Moje nagrania.vlcspllib"),copy=FileAt("Pobrane.vlcspllib"),backup=file+".vdesk.bak";
        try{
            using var fixture=new Fixture();
            var incoming=Protocol.Download(fixture,_=>{},default);
            var local=incoming.Changed(187,new Slot("Synth Bass",65535,16384,new byte[269900]));
            local.Slots[157]=local.Slots[157] with{Name="Loop",Speed=8192,Level=32768};
            local.Slots[128]=Library.EmptySlot();
            var pcm=local.Slots[127].Pcm.ToArray();pcm[42]^=1;
            local.Slots[127]=local.Slots[127] with{Pcm=pcm};
            local.Patterns[15]=local.Patterns[15].ToArray();
            local.Patterns[15][Library.PartOffset(9)+2]^=1;
            local.Save(file);
            var original=File.ReadAllBytes(file);
            var history=new BankCopies{Folder=dir.FullName};
            var conflict=incoming.CompareFile(file)!;
            var rows=conflict.Items;
            Library.Check(rows.Count==5 && rows[0].Description.Contains("Inny dźwięk") &&
                rows[1].Description.Contains("Tylko na Volce") && rows[2].Description.Contains("Nazwa") &&
                rows[2].Description.Contains("Prędkość") && rows[2].Description.Contains("Poziom") &&
                rows[3].Position=="Sampel 187" && rows[3].Description.Contains("Tylko w pliku") &&
                rows[4].Position=="Pattern 16" && rows[4].Description.Contains("10"),"Lista różnic obu wersji");
            var all=Library.Empty();
            for(int i=0;i<200;i++)if(incoming.Slots[i].Pcm.Length==0)all.Slots[i]=local.Slots[187];
            var many=BankConflict.Differences(all,incoming);
            using(var longList=new BankConflictDialog(conflict with{Items=many})){
                longList.Show();Application.DoEvents();
                var grid=longList.Differences;
                grid.FirstDisplayedScrollingRowIndex=215;
                Library.Check(grid.Rows.Count==216 && grid.Rows[215].Displayed && longList.Keep.Visible,"Przewijanie pełnej listy zmian");
                longList.Close();
            }
            foreach(string choice in new[]{"nic","anuluj","kopia","podmiana","uszkodzony","nadpisz","zgodny"}){
                if(choice!="zgodny")File.WriteAllBytes(file,original);
                if(choice=="uszkodzony"){
                    using var archive=ZipFile.Open(file,ZipArchiveMode.Update);
                    using var binary=archive.GetEntry("Prog_015.prog_bin")!.Open();
                    binary.Position=120;binary.WriteByte(42);
                }
                Library.Check(history.Remember(incoming,file),"Zapamiętanie lokalizacji przed zmianą pliku");
                using var io=new Fixture();
                using var form=new Desk{ProbeUsb=(_,_)=>null,OpenPort=_=>io};
                form.History.Folder=dir.FullName;
                int prompts=0,pickers=0,errors=0;
                bool safe=false;
                form.ShowPrompt=page=>{
                    if(page.Buttons.Count==1){errors++;return page.Buttons[0];}
                    return page.Buttons.Single(b=>b.Text=="Nie zapisuj");
                };
                form.PickFile=dialog=>{
                    pickers++;dialog.FileName=copy;
                    return choice=="kopia"?DialogResult.OK:DialogResult.Cancel;
                };
                form.ShowConflict=dialog=>{
                    prompts++;
                    Library.Check(dialog.Differences.Rows.Count==5 && dialog.AcceptButton==dialog.Keep &&
                        dialog.CancelButton==dialog.Keep,"Niebezpieczny domyślny wybór");
                    if(choice=="podmiana"){
                        using var archive=ZipFile.Open(file,ZipArchiveMode.Update);
                        archive.Comment="Zmieniono podczas porównania";
                    }
                    var action=choice switch{
                        "kopia" or "anuluj"=>dialog.Copy,
                        "podmiana" or "nadpisz"=>dialog.Replace,
                        _=>dialog.Keep
                    };
                    dialog.Shown+=(_,_)=>dialog.BeginInvoke(()=>{
                        safe=dialog.Keep.Focused && dialog.Copy.Visible && dialog.Replace.Visible;
                        if(preview!=null && choice=="nic"){
                            var path=dialog.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<TextBox>().Single();
                            path.Text=@"D:\Muzyka\Moje nagrania.vlcspllib";
                            using var bmp=new Bitmap(dialog.Width,dialog.Height);
                            dialog.DrawToBitmap(bmp,new Rectangle(Point.Empty,dialog.Size));
                            bmp.Save(Path.ChangeExtension(preview,"conflict.png"));
                        }
                        action.PerformClick();
                    });
                    return dialog.ShowDialog(form);
                };
                form.Show();Application.DoEvents();
                var read=form.Transfer();Until(()=>read.IsCompleted);read.GetAwaiter().GetResult();
                bool ask=choice is not ("zgodny" or "uszkodzony");
                Library.Check(prompts==(ask?1:0) && (!ask || safe) && form.CanSave && form.CanRelease &&
                    form.PendingBank!.SameContents(incoming) && !form.Changes.Any,"Monit lub bank po decyzji "+choice);
                Library.Check(pickers==(choice is "kopia" or "anuluj"?1:0) && errors==(choice=="podmiana"?1:0),
                    "Niewłaściwe pytania "+choice);
                string? expected=choice switch{"kopia"=>copy,"nadpisz" or "zgodny"=>file,_=>null};
                Library.Check(form.CopyPath==expected && form.FileStatus.Contains("NIEZAPISANA")==(expected==null),
                    "Stan lokalny po decyzji "+choice);
                if(choice is "nic" or "anuluj" or "kopia")
                    Library.Check(File.ReadAllBytes(file).SequenceEqual(original) && !File.Exists(backup),"Zmieniono oryginał "+choice);
                if(choice=="kopia")Library.Check(incoming.Difference(copy)==null,"Błędna nowa kopia");
                if(choice=="podmiana"){
                    using var archive=ZipFile.OpenRead(file);
                    Library.Check(archive.Comment=="Zmieniono podczas porównania" && !File.Exists(backup),"Nadpisano późniejszą zmianę");
                }
                if(choice is "nadpisz" or "zgodny")Library.Check(incoming.Difference(file)==null &&
                    File.ReadAllBytes(backup).SequenceEqual(original),"Nadpisanie z zachowaniem oryginału");
                form.Close();Until(()=>form.IsDisposed);
            }
            Console.WriteLine("OK conflict dialog, all differences, no action, cancel, save copy, stale file, invalid checksum, replace, backup and matched redownload");
        }finally{dir.Delete(true);}
    }
}
