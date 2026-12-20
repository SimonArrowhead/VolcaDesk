using System.IO.Compression;
using System.Xml.Linq;
namespace VolcaDesk;

abstract partial class DeckWindow {
    internal void Fine(bool on)=>FineAdjustment=()=>on;
    internal void Wheel(int x,int y,int direction){
        OnMouseWheel(new(MouseButtons.None,0,(int)(x*ScaleUI),(int)((y<0?H+y:y)*ScaleUI),direction*120));
    }
    internal void ChangePrecision(){
        MouseEventArgs At(int y)=>new(MouseButtons.Left,1,(int)Math.Round((W-40)*ScaleUI),(int)Math.Round(y*ScaleUI),0);
        OnMouseDown(At(180));
        OnMouseMove(At(160));
        Fine(true);OnMouseMove(At(140));
        Fine(false);OnMouseMove(At(130));
        OnMouseUp(At(130));
    }
}

static partial class Tests {
    static void EditorSaveTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-update-");
        string path=Path.Combine(dir.FullName,"bank.vlcspllib");
        string backup=path+".vdesk.bak";
        string other=Path.Combine(dir.FullName,"kopia.vlcspllib");
        try{
            int dialogs=0,errors=0;
            using var io=Music();
            using var form=new Desk{
                OpenPort=_=>io,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                PickFile=d=>{dialogs++;d.FileName=path;return DialogResult.OK;},
                ShowPrompt=page=>{
                    if(page.Buttons.Count==1){errors++;Console.WriteLine("Dialog: "+page.Text);return page.Buttons[0];}
                    return page.Buttons.Single(b=>b.Text=="Nie zapisuj");
                }
            };
            form.Show();Application.DoEvents();
            var load=form.Transfer();Until(()=>load.IsCompleted);load.GetAwaiter().GetResult();
            var original=form.PendingBank!;
            var wave=form.Workspace.Wave;
            form.Press(Keys.F6);Application.DoEvents();
            // Przesunięcie uchwytu o 100 jednostek mierzymy względem wykresu w rozmiarze bazowym.
            wave.Size=wave.Design;Application.DoEvents();
            void Status(bool saved,bool changed){
                Library.Check(form.FileStatus==(saved?"BIBLIOTEKA ZAPISANA LOKALNIE":"BIBLIOTEKA NIEZAPISANA LOKALNIE") &&
                    form.VolcaStatus==(changed?"* NIEWYSŁANE DO VOLKI":"ZGODNE Z VOLKĄ") &&
                    wave.IsEdited(1)==changed,"Stan banku lub gwiazdka po edycji");
                if(preview==null)return;
                using var bmp=new Bitmap(form.Width,form.Height);
                form.DrawToBitmap(bmp,form.ClientRectangle);
                bmp.Save(Path.ChangeExtension(preview,$"status-{saved}-{changed}.png"));
            }
            Status(false,false);
            wave.Mouse(-120,-16);
            Library.Check(dialogs==1 && File.Exists(path) && form.CopyPath==path,"Pierwszy Zapisz w Waveform");
            Status(true,false);
            const string xml="Smpl_001.smpl_info";
            using(var zip=ZipFile.Open(path,ZipArchiveMode.Update)){
                using var info=zip.GetEntry(xml)!.Open();
                var meta=XElement.Load(info);
                meta.SetElementValue("Comment","zachowaj mnie");meta.SetElementValue("Author","autor");
                info.SetLength(0);meta.Save(info);
            }
            byte[] old=File.ReadAllBytes(path);
            int Px(int units)=>(int)Math.Round(units*wave.ScaleUI);
            form.ChangePrecision();
            Library.Check(form.Audio.Tempo==152,"Skok przy zmianie Shift w trakcie przeciągania");
            form.Fine(true);form.Wheel(513,180,1);
            Library.Check(form.Audio.Tempo==153,"Dokładne tempo");
            int volume=form.Audio.Volume;
            form.Mouse(400,187,(int)Math.Round(form.ScaleUI*40));
            Library.Check(form.Audio.Volume-volume is >=4 and <=6,"Dokładna zmiana VOL");
            form.Fine(false);
            wave.Fine(true);
            wave.Mouse(260,-48,0,Px(-20));wave.Mouse(358,-48,0,Px(30));
            var edit=wave.Range(1);
            Library.Check(Math.Abs(edit.Speed-16384-328)<20 && Math.Abs(edit.Level-65535+1965)<80,"Shift dla szybkości i poziomu "+edit);
            wave.Wheel(260,-48,1);wave.Wheel(358,-48,-1);wave.Wheel(40,-48,1);
            Library.Check(wave.Range(1)==(edit with{Speed=edit.Speed+16,Level=edit.Level-66,Start=5}),"Precyzyjne kółko");
            wave.Mouse(26,64,Px(100));wave.Mouse(601,-78,Px(-100));
            var range=wave.Range(1);
            Library.Check(range.Start is >510 and <560 && range.End is >2560 and <2620,"Precyzyjne uchwyty A i B "+range);
            wave.Fine(false);
            Status(false,true);
            wave.Picture(preview,"wave-save");
            wave.Mouse(-120,-16);
            Library.Check(errors==0 && dialogs==1 && form.CopyPath==path && File.ReadAllBytes(backup).SequenceEqual(old),
                "Zapis do biblioteki i kopia poprzedniego pliku");
            Status(true,true);
            var modified=form.PendingBank!;
            using(var copy=new Fixture(path)){
                var bank=Protocol.Download(copy,_=>{},default);
                Library.Check(bank.SameContents(modified) && bank.Slots[1].Speed==range.Speed &&
                    bank.Slots[1].Level==range.Level && bank.Slots[1].Pcm.Length==2*(range.End-range.Start),
                    "Utrata danych przy aktualizacji pliku");
            }
            using(var archive=ZipFile.OpenRead(path)){
                using var info=archive.GetEntry(xml)!.Open();
                var meta=XElement.Load(info);
                Library.Check((string?)meta.Element("Comment")=="zachowaj mnie" &&
                    (string?)meta.Element("Author")=="autor","Utracono metadane Librariana");
            }
            wave.ResetByMouse();
            Status(false,false);
            form.Press(Keys.Control|Keys.S);
            Library.Check(errors==0 && dialogs==1 && original.Difference(path)==null && modified.Difference(backup)==null,
                "Powtórny zapis i obrót kopii zapasowej");
            Status(true,false);
            wave.Change(1,range);
            form.SelectSound(false,5);
            wave.Change(5,wave.Range(5) with{Level=12000});
            form.SelectSound(false,1);
            wave.ResetByMouse();
            Library.Check(!wave.IsEdited(1) && wave.IsEdited(5) && wave.HasEdits,"Reset skasował inne zmiany");
            File.WriteAllText(path,"wersja z innej aplikacji");
            form.Press(Keys.Control|Keys.S);
            Library.Check(errors==1 && File.ReadAllText(path)=="wersja z innej aplikacji" && form.CopyPath==null,
                "Nadpisanie zewnętrznej zmiany");
            form.PickFile=d=>{d.FileName=other;return DialogResult.OK;};
            form.Press(Keys.Control|Keys.Shift|Keys.S);
            Library.Check(form.PendingBank!.Difference(other)==null && form.CopyPath==other,"Zapisz jako");
            form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK four file/device states, stars, precise drag and wheel, verified file update, metadata, previous version, conflict");
        }finally{
            File.Delete(path);File.Delete(backup);File.Delete(other);dir.Delete();
        }
    }
}
