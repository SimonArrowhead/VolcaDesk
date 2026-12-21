namespace VolcaDesk;

sealed partial class SampleWindow {
    internal void ClickFilter(){
        var rect=EmptySlotsButton;
        Library.Check(rect.Right<ReadButton.Left && HitBody(rect.Left+4,rect.Top+8)==EmptySlotsId &&
            HitBody(rect.Right-4,rect.Top+8)==EmptySlotsId,"Pola kliknięcia filtra");
        Mouse(rect.Left+5,rect.Top+9);
    }
    internal void CheckFilteredRows(){
        Library.Check(!ShowEmptySlots && Count==5 && First==0 && HitBody(76,68)==2 &&
            HitBody(76,88)==128 && HitBody(76,148)==200 && HitBody(76,168)==0,"Mapowanie rzadkich slotów");
    }
}

static partial class Tests {
    sealed class RepaintProbe:Control {
        internal void Check(DeckCheck check){
            using var bmp=new Bitmap(check.Width,check.Height);
            using var graphics=Graphics.FromImage(bmp);
            foreach(bool value in new[]{true,false,true}){
                check.Checked=value;
                graphics.Clear(Color.Magenta);
                using var args=new PaintEventArgs(graphics,check.ClientRectangle);
                InvokePaint(check,args);
                Library.Check(bmp.GetPixel(bmp.Width-2,2).ToArgb()==check.BackColor.ToArgb(),
                    "Pozostałość poprzedniego napisu przy polu wyboru");
            }
        }
    }
    static void SlotFilterTests(string? preview){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try{
            using var io=new Fixture();
            using var form=new Desk{LayoutPath=path,ProbeUsb=(_,_)=>null,OpenPort=_=>io,OpenAudio=()=>new OutputStub()};
            form.Show();Application.DoEvents();
            var ws=form.Workspace;
            var samples=ws.Samples;
            var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            Library.Check(samples.ShowEmptySlots,"Domyślny widok slotów");
            samples.ClickFilter();samples.CheckFilteredRows();
            samples.Mouse(76,88);
            Library.Check(samples.Selection==127,"Kliknięcie ukrytych przerw");
            samples.Press(Keys.Shift|Keys.Down);samples.Press(Keys.Shift|Keys.Down);
            Library.Check(samples.SelectedSlots.SequenceEqual([127,128,157]),"Zakres po filtrowaniu");
            samples.Press(Keys.End);
            Library.Check(samples.Selection==199,"Ostatni widoczny slot");
            samples.Press(Keys.Home);
            Library.Check(samples.Selection==1,"Pierwszy widoczny slot");
            samples.Press(Keys.Control|Keys.A);
            Library.Check(samples.SelectedSlots.SequenceEqual([1,127,128,157,199]),"Wybór wszystkich widocznych");
            samples.Mouse(76,68);
            var first=io.source.Slots[1].Pcm;
            samples.DropRow(1,from:1);
            Library.Check(samples.Bank!.Slots[127].Pcm.SequenceEqual(first),"Upuszczenie na slot 127");
            samples.Press(Keys.Control|Keys.Z);
            Library.Check(samples.Bank.Slots[1].Pcm.SequenceEqual(first),"Cofnięcie przesunięcia");
            using var probe=new RepaintProbe();
            void Capture(Form f,string name){
                if(preview==null)return;
                using var bmp=new Bitmap(f.Width,f.Height);
                f.DrawToBitmap(bmp,f.ClientRectangle);
                bmp.Save(Path.ChangeExtension(preview,name+".png"));
            }
            foreach(var theme in Enum.GetValues<Appearance>()){
                foreach(var language in Enum.GetValues<UiLanguage>()){
                    ws.ApplySettings(language,theme,true,true);
                    using var options=new DeskDialog(ws,DialogPage.Options);
                    options.Show(form);Application.DoEvents();
                    var fields=options.Controls.OfType<DeckCheck>().ToArray();
                    Library.Check(fields.Length==2 && !fields[0].Bounds.IntersectsWith(fields[1].Bounds),"Układ pól");
                    foreach(var field in fields)probe.Check(field);
                    if(language==UiLanguage.Polish)Capture(options,"options-"+theme);
                    options.Close();
                    if(theme==Appearance.Winamp){
                        samples.Size=samples.SizeAt(1);
                        Capture(samples,"filter-"+language);
                    }
                }
                samples.ClickFilter();samples.ClickFilter();samples.CheckFilteredRows();
            }
            ws.SaveLayout(path);
            Library.Check(DeckLayout.Read(path) is {ShowEmptySlots:false},"Zapis widoczności pustych slotów");
            samples.ClickFilter();ws.RestoreLayout(path);samples.CheckFilteredRows();
            form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK filter 001/127/128/157/199, selection, drop and undo, layout restore, checkbox repaint in 4 themes and 5 languages");
        }finally{File.Delete(path);}
    }
}
