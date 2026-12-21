namespace VolcaDesk;

static partial class Tests {
    static void LanguageTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-lang-");
        try{
            string ini=Path.Combine(dir.FullName,"VolcaDesk.install.ini");
            string path=Path.Combine(dir.FullName,"layout.json");
            UiLanguage Read()=>UiText.InstalledLanguage(dir.FullName);
            Library.Check(Read()==UiLanguage.English,"Domyślny język przenośnej wersji");
            foreach(var (id,lang) in new[]{("en",UiLanguage.English),("pl",UiLanguage.Polish),("de",UiLanguage.German),
                ("es",UiLanguage.Spanish),("zh",UiLanguage.ChineseSimplified),("unknown",UiLanguage.English)}){
                File.WriteAllText(ini,$"[Setup]\r\nLanguage={id}\r\n");
                Library.Check(Read()==lang,"Język instalacji "+id);
                using var start=new Desk(Read()){ProbeUsb=(_,_)=>null};
                start.Show();Application.DoEvents();
                Library.Check(start.Workspace.Language==lang,"Język przy pierwszym starcie "+id);
                start.Close();
            }
            File.WriteAllText(ini,"[Setup]\r\nLanguage=es\r\n");
            using var form=new Desk(Read()){LayoutPath=path,ProbeUsb=(_,_)=>null,OpenPort=_=>Music(),OpenAudio=()=>new OutputStub()};
            form.Show();Application.DoEvents();
            var ws=form.Workspace;
            ws.CheckLanguage("Ver","Descargar biblioteca","Ajustes…","BIBLIOTECA");
            void Capture(Form window,string name){
                if(preview==null)return;
                using var bmp=new Bitmap(window.Width,window.Height);
                window.DrawToBitmap(bmp,new(Point.Empty,window.Size));
                bmp.Save(Path.ChangeExtension(preview,name+".png"));
            }
            var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            ws.Patterns.Mouse(62,68);ws.Samples.Mouse(73,89);
            ws.Explorer.Browse(dir.FullName);Until(()=>ws.Explorer.Folder==dir.FullName);
            ws.Explorer.Illustrate(preview,"language-es");
            ws.DialogFromMenu("Ajustes…",dialog=>{
                var choices=dialog.Controls.OfType<ComboBox>().OrderBy(c=>c.Top).First();
                Library.Check(choices.Items.Count==5 && choices.Text=="Español","Lista języków");
                Capture(dialog,"settings-es");
                choices.SelectedIndex=4;
                dialog.AcceptButton!.PerformClick();
            });
            ws.CheckLanguage("视图(V)","下载采样库(D)","设置(S)…","采样库");
            ws.Explorer.Illustrate(preview,"language-zh");
            ws.DialogFromMenu("设置(S)…",dialog=>{
                Library.Check(dialog.Controls.OfType<ComboBox>().OrderBy(c=>c.Top).First().Text=="简体中文","Chiński uproszczony");
                Capture(dialog,"settings-zh");
                dialog.CancelButton!.PerformClick();
            });
            Library.Check(ws.T("Zastąp pattern {0:00}").Contains("{0:00}") &&
                ws.T("WYSYŁAM")=="正在发送" && ws.T("Kick")=="Kick" && !form.Changes.Any,"Tłumaczenie danych lub utrata pól");
            form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
            using var update=new Desk(Read()){LayoutPath=path,ProbeUsb=(_,_)=>null};
            update.Show();Application.DoEvents();
            Library.Check(update.Workspace.Language==UiLanguage.ChineseSimplified,"Instalator nadpisał wybór użytkownika");
            update.Close();
            Console.WriteLine("OK first start EN/PL/DE/ES/ZH, installation fallback, settings, menu and saved overrides");
        }finally{dir.Delete(true);}
    }
}
