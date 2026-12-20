namespace VolcaDesk;

static partial class Tests {
    static void CloseTests(){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-close-");
        string target=Path.Combine(dir.FullName,"kopia.vlcspllib");
        string taken=Path.Combine(dir.FullName,"istniejaca.vlcspllib");
        static void Read(Desk form){
            var read=form.Transfer();
            Until(()=>read.IsCompleted);
            Library.Check(form.CanSave && form.Status=="POBRANO","Brak testowego banku");
        }
        try{
            using(var empty=new Desk()){
                int prompts=0;
                empty.ShowPrompt=_=>{prompts++;return TaskDialogButton.Cancel;};
                empty.Show();Application.DoEvents();
                empty.Mouse(-19,15);
                Library.Check(prompts==0 && empty.IsDisposed,"Pytanie bez banku");
            }
            File.WriteAllText(taken,"istniejąca kopia");
            using(var form=new Desk()){
                var io=new Fixture();
                form.OpenPort=_=>io;
                int asks=0,files=0,errors=0;
                string answer="Anuluj";
                string? path=null;
                var show=form.ShowPrompt;
                form.ShowPrompt=page=>{
                    bool error=page.Buttons.Count==1;
                    if(error)errors++;else asks++;
                    // Przejdź przez rzeczywisty dialog Windows w oknie testowym.
                    page.Created+=(_,_)=>form.BeginInvoke(()=>{
                        if(error)page.Buttons[0].PerformClick();
                        else if(answer=="×")page.BoundDialog!.Close();
                        else page.Buttons.Single(b=>b.Text==answer).PerformClick();
                    });
                    return show(page);
                };
                form.PickFile=dialog=>{
                    files++;
                    if(path==null)return DialogResult.Cancel;
                    dialog.FileName=path;
                    return DialogResult.OK;
                };
                form.Show();Application.DoEvents();form.Press(Keys.F5);Read(form);
                var bank=form.PendingBank!;
                void CheckOpen(int count){
                    Library.Check(form.Visible && !form.IsDisposed && form.PendingBank==bank && form.CanSave &&
                        form.Workspace.Log.Visible && form.CanRelease && io.closed==0 && asks==count,"Utrata banku lub MIDI podczas wyjścia");
                }
                form.Workspace.Patterns.Mouse(-19,15);
                CheckOpen(0);
                form.Mouse(-19,15);
                CheckOpen(1);
                answer="×";
                form.Mouse(-19,15);
                CheckOpen(2);
                Library.Check(files==0,"Anuluj otworzyło okno pliku");
                answer="Zapisz";
                form.Mouse(-19,15);
                CheckOpen(3);
                Library.Check(files==1 && form.Detail.Contains("Anulowano zapis"),"Anulowanie wyboru pliku");
                path=taken;
                form.Close();Application.DoEvents();
                CheckOpen(4);
                Library.Check(errors==1 && form.Status=="BŁĄD ZAPISU" && File.ReadAllText(taken)=="istniejąca kopia","Błąd zapisu przy wychodzeniu");
                path=target;
                form.Mouse(-19,15);
                Until(()=>form.IsDisposed);
                using var restored=new Fixture(target);
                Library.Check(asks==5 && files==3 && io.closed==1 && bank.SameContents(restored.source),"Niezgodna kopia lub powtórne pytanie");
            }
            Console.WriteLine("OK main X, native save and cancel dialogs, file cancellation, save failure, verified copy, one MIDI release");
            foreach(var change in new[]{"brak","identyczny","PCM","pattern","parametr","nazwa","nowy"}){
                using var form=new Desk();
                var io=new Fixture();
                int asks=0,files=0;
                form.OpenPort=_=>io;
                var show=form.ShowPrompt;
                form.ShowPrompt=page=>{
                    asks++;
                    var discard=page.Buttons.Single(b=>b.Text=="Nie zapisuj");
                    if(change!="nowy")return discard;
                    page.Created+=(_,_)=>form.BeginInvoke(discard.PerformClick);
                    return show(page);
                };
                form.PickFile=dialog=>{files++;dialog.FileName=target;return DialogResult.OK;};
                form.Show();Application.DoEvents();Read(form);
                if(change!="nowy"){
                    File.Delete(target);
                    form.Press(Keys.Control|Keys.S);
                    Library.Check(form.Status=="ZAPISANO","Zapis przed zamknięciem");
                }
                var s=io.source.Slots[157];
                switch(change){
                    case "PCM":s.Pcm[^1]^=1;break;
                    case "pattern":io.source.Patterns[0][130]^=1;break;
                    case "parametr":io.source.Slots[157]=s with{Speed=s.Speed+1};break;
                    case "nazwa":io.source.Slots[157]=s with{Name="inna nazwa"};break;
                }
                if(change is not ("brak" or "nowy"))Read(form);
                form.Workspace.PickTheme(Appearance.Winamp);
                form.Mouse(-19,15);
                Until(()=>form.IsDisposed);
                Library.Check(asks==(change is "brak" or "identyczny"?0:1) && files==(change=="nowy"?0:1) &&
                    io.closed==1,"Nieprawidłowa decyzja przy zamykaniu dla zmiany "+change);
            }
            Console.WriteLine("OK silent clean exit, unchanged redownload, changed PCM, pattern, settings, name and discard");
        }finally{
            File.Delete(target);File.Delete(taken);dir.Delete();
        }
    }
}
