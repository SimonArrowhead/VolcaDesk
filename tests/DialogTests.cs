using System.ComponentModel;

namespace VolcaDesk;

sealed partial class PromptDialog {
    internal void KeyTest(Keys key){
        var msg=new Message();
        if(!ProcessCmdKey(ref msg,key))ProcessDialogKey(key);
        if(key is Keys.Enter or Keys.Escape)Library.Check(DialogResult==DialogResult.Cancel,"Nie anulowano klawiszem "+key);
    }
}

sealed partial class Workspace {
    internal void DialogFromMenu(string name,Action<DeskDialog> run){
        Exception? failure=null;
        using var timer=new System.Windows.Forms.Timer{Interval=60};
        timer.Tick+=(_,_)=>{
            var dialog=Application.OpenForms.OfType<DeskDialog>().FirstOrDefault();
            if(dialog==null)return;
            timer.Stop();
            try{run(dialog);}
            catch(Exception e){failure=e;}
            finally{if(dialog.Visible)dialog.Close();}
        };
        Main.Mouse(19,16,pump:false);
        var item=menu.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text!.Replace("&","")==name);
        menu.Close();timer.Start();item.PerformClick();
        if(failure!=null)throw failure;
        Library.Check(!timer.Enabled,"Polecenie nie otworzyło okna "+name);
    }
    internal void CheckLanguage(string caption,string download,string settings,string library){
        Main.Mouse(19,16,pump:false);
        Library.Check(view.Text!.Replace("&","")==caption && menu.Items[0].Text!.Replace("&","")==download &&
            menu.Items.OfType<ToolStripMenuItem>().Any(item=>item.Text!.Replace("&","")==settings) &&
            Samples.Text.StartsWith(library,StringComparison.Ordinal),"Tłumaczenie okien i poleceń");
        menu.Close();
    }
}

static partial class Tests {
    static void PromptTests(string? preview){
        using var io=Example();
        var wire=new RecordingVolca(io);
        using var form=new Desk{OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null};
        form.Show();Application.DoEvents();
        var read=form.Transfer();Until(()=>read.IsCompleted);read.GetAwaiter().GetResult();
        form.SetName(false,5,"Snare A");form.SetName(true,0,"Beat A");form.SetName(true,1,"Beat B");
        var ws=form.Workspace;
        void Capture(Form f,string name){
            if(preview==null)return;
            using var bmp=new Bitmap(f.Width,f.Height);
            f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));
            bmp.Save(Path.ChangeExtension(preview,name+".png"));
        }
        foreach(var theme in Enum.GetValues<Appearance>()){
            foreach(var language in Enum.GetValues<UiLanguage>()){
                ws.ApplySettings(language,theme,true,true);
                form.ShowPrompt=page=>ClickPrompt(form,page,page.Cancel,d=>{
                    var keys=d.Controls.OfType<Button>().Where(b=>b.Tag!=null).OrderBy(b=>b.Left).ToArray();
                    Library.Check(keys.Length==4 && keys[0].Tag==page.Cancel && keys[3].Tag==page.Primary &&
                        d.ActiveControl==keys[0] && d.AcceptButton==keys[0] && d.CancelButton==keys[0],"Położenie i fokus anulowania "+language);
                    foreach(var b in keys)Library.Check(b.Visible && d.ClientRectangle.Contains(b.Bounds) &&
                        TextRenderer.MeasureText(b.Text,b.Font).Width<=b.Width && !keys.Any(k=>k!=b && k.Bounds.IntersectsWith(b.Bounds)),
                        "Układ przycisków "+b.Text);
                    Library.Check(page.Rows.Count==2 && page.Rows[0].Value=="005" && page.Rows[1].Value=="01–02","Wiersze sampli i patternów");
                    if(language==UiLanguage.Polish || theme==Appearance.Winamp)Capture(d,"send-"+theme+"-"+language);
                    if(language==UiLanguage.Polish)d.KeyTest(Keys.Enter);
                    if(language==UiLanguage.English){keys[3].Focus();d.KeyTest(Keys.Escape);}
                });
                var send=form.SendChanges();Until(()=>send.IsCompleted);send.GetAwaiter().GetResult();
                Library.Check(!form.Sending && wire.Messages.Count==0 && form.CanSend(true) && form.CanSend(false),"Anulowanie wysyłki "+language);
            }
        }
        ws.ApplySettings(UiLanguage.Polish,Appearance.Classic,true,true);
        var longPage=new PromptPage{Heading="Zajęte sloty",Text=string.Join("\n",Enumerable.Repeat(new string('W',126),75)),Buttons={PromptButton.OK}};
        ClickPrompt(form,longPage,PromptButton.OK,d=>{
            var panel=d.Controls.OfType<Panel>().Single();
            d.KeyTest(Keys.End);
            Library.Check(panel.VerticalScroll.Visible && panel.AutoScrollPosition.Y<0 && !panel.HorizontalScroll.Visible &&
                ((Button)d.AcceptButton!).Top>panel.Bottom,"Przewijanie okna z długą listą");
        });
        form.ShowPrompt=p=>p.Cancel;
        var again=form.Transfer();Until(()=>again.IsCompleted);again.GetAwaiter().GetResult();
        Library.Check(form.CanSend(true) && form.CanSend(false),"Ochrona przed ponownym pobraniem");
        var release=form.ReleaseMidi();Until(()=>release.IsCompleted);release.GetAwaiter().GetResult();
        foreach(bool multiple in new[]{false,true}){
            int errors=0;
            form.OpenPort=_=>{Desk.CheckUploadDevice(new(null,null,multiple));throw new Exception("Brak blokady wysyłki");};
            form.ShowPrompt=page=>{
                if(page.Buttons.Count>1)return page.Primary!;
                errors++;
                Library.Check(page.Text==(multiple?"Wykryto kilka urządzeń Volca. Odłącz pozostałe.":"Podłącz Volkę."),
                    "Nieprawidłowy opis przed próbą zapisu "+page.Text);
                return ClickPrompt(form,page,PromptButton.OK,d=>Capture(d,multiple?"too-many":"not-connected"));
            };
            var send=form.SendChanges();Until(()=>send.IsCompleted);send.GetAwaiter().GetResult();
            Library.Check(errors==1 && form.CanSend(true) && form.CanSend(false) && wire.Messages.Count==0,
                "Bez instrumentu nie wysyłaj danych, zachowaj obie zmiany");
        }
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK themed prompts, 4 themes, 5 languages, Enter, Esc, cancel, scrolling and unsaved redownload");
    }
    static PromptButton ClickPrompt(Desk owner,PromptPage page,PromptButton? button,Action<PromptDialog>? check=null){
        Exception? failure=null;
        using var timer=new System.Windows.Forms.Timer{Interval=45};
        timer.Tick+=(_,_)=>{
            var dialog=Application.OpenForms.OfType<PromptDialog>().SingleOrDefault();
            if(dialog==null)return;
            timer.Stop();
            try{
                check?.Invoke(dialog);
                if(dialog.DialogResult!=DialogResult.None)return;
                var key=dialog.Controls.OfType<Button>().Single(b=>b.Tag==button);
                key.PerformClick();
            }catch(Exception e){failure=e;dialog.Close();}
        };
        timer.Start();
        var result=PromptDialog.Ask(owner,owner.Workspace,page);
        if(failure!=null)throw failure;
        Library.Check(!timer.Enabled,"Nie otwarto monitu");
        return result;
    }
    static void DialogTests(string? preview){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try{
            using var io=Music();
            using var form=new Desk{LayoutPath=path,OpenPort=_=>io,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null};
            form.Show();Application.DoEvents();
            var ws=form.Workspace;
            void Capture(Form f,string name){
                if(preview==null)return;
                using var bmp=new Bitmap(f.Width,f.Height);
                f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));
                bmp.Save(Path.ChangeExtension(preview,name+".png"));
            }
            Button Key(Form f,string name)=>f.Controls.OfType<Button>().Single(b=>b.Text==name);
            ws.DialogFromMenu("O programie…",dialog=>{
                var labels=dialog.Controls.OfType<Label>().Select(l=>l.Text);
                Library.Check(labels.Contains(DeskDialog.Release) && labels.Any(s=>s.Contains("vibe coding")) &&
                    dialog.Controls.OfType<LinkLabel>().Single().Text==DeskDialog.Email,"Wersja, metoda i kontakt");
                Capture(dialog,"about");
            });
            ws.DialogFromMenu("Zgłoś błąd…",dialog=>{
                string? address=null,copied=null;
                dialog.OpenMail=value=>address=value;
                dialog.CopyText=value=>copied=value;
                const string body="Błąd & znak ? # + %\r\nDruga linia";
                var input=dialog.Controls.OfType<TextBox>().Single();
                Capture(dialog,"report");
                input.Text=body;
                Key(dialog,"Kopiuj adres").PerformClick();
                Library.Check(copied==DeskDialog.Email && address==null,"Kopiowanie adresu bez poczty");
                Key(dialog,"Otwórz pocztę").PerformClick();
                var pieces=address!.Split('&');
                Library.Check(pieces.Length==2 && pieces[0].StartsWith("mailto:szymon.groth@gmail.com?subject=") &&
                    Uri.UnescapeDataString(pieces[0]).Contains(DeskDialog.Release) &&
                    Uri.UnescapeDataString(pieces[1])=="body="+DeskDialog.Release+"\r\n\r\n"+body,"Treść i kodowanie szkicu");
                input.Text=new string('ą',1100);
                Key(dialog,"Otwórz pocztę").PerformClick();
                Library.Check(address==pieces[0],"Brak ochrony długiej treści lub tematu");
                dialog.OpenMail=_=>throw new Win32Exception(1155);
                Key(dialog,"Otwórz pocztę").PerformClick();
                Library.Check(dialog.Controls.OfType<Label>().Any(l=>l.Text.Contains("Nie udało się otworzyć")),"Brak klienta poczty");
                Key(dialog,"Kopiuj opis").PerformClick();
                Library.Check(copied!.EndsWith(input.Text),"Utrata długiego opisu");
            });
            void Select(DeskDialog dialog,int language,bool save){
                var lists=dialog.Controls.OfType<ComboBox>().OrderBy(c=>c.Top).ToArray();
                lists[0].SelectedIndex=language;
                lists[1].SelectedIndex=(int)Appearance.Winamp;
                foreach(var option in dialog.Controls.OfType<CheckBox>())option.Checked=false;
                (save?dialog.AcceptButton:dialog.CancelButton)!.PerformClick();
            }
            ws.DialogFromMenu("Ustawienia…",dialog=>{
                Capture(dialog,"settings");
                Select(dialog,1,false);
            });
            Library.Check(ws.Language==UiLanguage.Polish && ws.AutoEditor && form.Audio.LoopPattern &&
                ws.Theme==Appearance.Classic && !File.Exists(path),"Anulowanie zmieniło ustawienia");
            ws.DialogFromMenu("Ustawienia…",dialog=>Select(dialog,1,true));
            ws.CheckLanguage("View","Download library","Settings…","LIBRARY");
            Library.Check(DeckLayout.Read(path) is {Language:UiLanguage.English,AutoEditor:false,LoopPattern:false,Theme:Appearance.Winamp},
                "Ustawienia po zastosowaniu");
            var saved=File.ReadAllText(path);
            var prior=System.Text.Json.Nodes.JsonNode.Parse(saved)!.AsObject();
            prior.Remove("Language");prior.Remove("LoopPattern");prior.Remove("AutoEditor");
            File.WriteAllText(path,prior.ToJsonString());
            Library.Check(DeckLayout.Read(path) is {Language:UiLanguage.English,AutoEditor:true,LoopPattern:true},
                "Ustawienia domyślne wcześniejszej wersji");
            File.WriteAllText(path,saved);
            var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            var bank=form.PendingBank!;
            ws.Patterns.Mouse(237,102);
            Library.Check(!ws.Editor.Visible && ws.Samples.Selection==1,"Wyłączone otwieranie edytora");
            form.Press(Keys.F8);
            Capture(ws.Editor,"editor-en");
            ws.DialogFromMenu("Settings…",dialog=>Select(dialog,2,true));
            ws.CheckLanguage("Ansicht","Bibliothek herunterladen","Einstellungen…","BIBLIOTHEK");
            ws.DialogFromMenu("Fehler melden…",dialog=>Capture(dialog,"report-de"));
            Capture(ws.Editor,"editor-de");
            Capture(ws.Patterns,"patterns-de");
            var changed=bank.Changed(1,bank.Slots[1] with{Name="Zapisz"});
            var differences=BankConflict.Differences(bank,changed,ws.Language);
            Library.Check(differences.Count==1 && differences[0].Position=="Sample 001" &&
                differences[0].Description.Contains("Name") && differences[0].Description.Contains("Zapisz"),
                "Tłumaczenie różnicy zmieniło nazwę sampla");
            Library.Check(form.PendingBank==bank && io.closed==0 && !form.Changes.Any,"Zmiana języka wpłynęła na bank lub MIDI");
            form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
            using var restored=new Desk{LayoutPath=path,ProbeUsb=(_,_)=>null};
            restored.Show();Application.DoEvents();
            Library.Check(restored.Workspace.Language==UiLanguage.German && !restored.Workspace.AutoEditor &&
                !restored.Audio.LoopPattern && restored.Workspace.Editor.Visible,"Przywrócenie ustawień");
            restored.Close();Until(()=>restored.IsDisposed);
            Console.WriteLine("OK Settings, PL/EN/DE, beta, encoded email draft, long text and no mail app (simulated), unchanged MIDI");
        }finally{if(File.Exists(path))File.Delete(path);}
    }
}
