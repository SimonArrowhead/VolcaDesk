namespace VolcaDesk;

static partial class Tests {
    static void StartLayoutTests(string? preview){
        var temp=Directory.CreateTempSubdirectory("VolcaDesk-start-");
        try{
            string path=Path.Combine(temp.FullName,"layout.json");
            var io=Music();
            using var form=new Desk{LayoutPath=path,ProbeUsb=(_,_)=>null,OpenPort=_=>io,OpenAudio=()=>new OutputStub()};
            form.Show();Application.DoEvents();
            var ws=form.Workspace;
            var files=ws.Explorer;var samples=ws.Samples;var p=ws.Patterns;var e=ws.Editor;var wave=ws.Wave;
            var panels=new DeckWindow[]{form,files,samples,p,e,wave};
            void Initial(){
                Library.Check(form.Visible && files.Visible && samples.Visible && p.Visible &&
                    !wave.Visible && !e.Visible && !ws.Log.Visible && !files.TreeHidden,"Widoczność przy pierwszym uruchomieniu");
            }
            Initial();
            foreach(var area in new[]{new Rectangle(-1536,0,1536,840),new Rectangle(0,0,1280,720),
                new Rectangle(0,0,1152,690),new Rectangle(0,0,1920,1020)}){
                ws.StartLayout(area,1.25f);Initial();
                Library.Check(panels.All(panel=>area.Contains(panel.Bounds) &&
                    panels.All(other=>other==panel || !other.Bounds.IntersectsWith(panel.Bounds))) &&
                    files.Top==form.Top && files.Right==form.Left && form.Right==p.Left && p.Top==form.Top &&
                    samples.Top==form.Bottom && samples.Left==form.Left && samples.Right==form.Right &&
                    files.Bottom==p.Bottom && samples.Bottom==p.Bottom && wave.Top==samples.Bottom &&
                    wave.Left==files.Left && wave.Right==e.Left && e.Top==p.Bottom && e.Left==p.Left &&
                    e.Right==p.Right && e.Bottom==wave.Bottom,"Szczeliny w układzie startowym "+area+
                    string.Join(" ",panels.Select(w=>$"{w.GetType().Name} {w.Bounds} min {w.MinimumSize} DPI {w.DeviceDpi}")));
            }
            Library.Check(files.Width==608 && files.TreeWidth==157 && form.Size==new Size(464,189) &&
                p.Size==new Size(651,742) && samples.Size==new Size(464,553) &&
                wave.Size==new Size(1072,278) && e.Size==new Size(651,278),"Proporcje ze zrzutu");
            SampleEdit.Export(Path.Combine(temp.FullName,"Kick.wav"),io.source.Slots[1].Pcm,1,Slot.SampleRate);
            files.Browse(temp.FullName);Until(()=>files.Files.Count==1);
            files.Illustrate(preview,"first-run");
            var receive=form.Transfer();Until(()=>receive.IsCompleted);receive.GetAwaiter().GetResult();
            Initial();
            var reference=panels.Select(w=>w.Bounds).ToArray();
            samples.Mouse(76,68);
            Library.Check(!wave.Visible && !e.Visible,"Pusty slot otworzył edytor");
            p.Focus();p.Mouse(62,68);
            Library.Check(p.ContainsFocus && e.Visible && !wave.Visible && form.Audio.Head.Pattern &&
                form.Audio.Head.Index==0,"Kliknięcie pierwszego patternu nie otworzyło wyłącznie edytora");
            e.Close();p.Press(Keys.Down);
            Library.Check(e.Visible && p.Index==1 && !wave.Visible,"Wybór drugiego patternu z klawiatury");
            samples.Focus();samples.Mouse(76,89);
            Library.Check(samples.ContainsFocus && wave.Visible && e.Visible && form.Audio.Head is {Pattern:false,Index:1} &&
                panels.Select(w=>w.Bounds).SequenceEqual(reference),"Po wyborze sampla panele zmieniły położenie lub fokus");
            files.Illustrate(preview,"first-expanded");
            wave.Close();e.Close();
            p.Mouse(230,110);
            Library.Check(e.Visible && !wave.Visible,"Wskazanie sampla przez track otworzyło też Waveform");
            ws.Pick("Układ początkowy");Initial();
            Library.Check(form.PendingBank!=null && io.closed==0,"Przywrócenie układu zmieniło bank lub MIDI");
            files.Mouse(260,90);Until(()=>!form.OpeningAudio);
            Library.Check(wave.Visible && !e.Visible && form.Disk!=null && wave.Left==files.Left && wave.Right==samples.Right,
                "Otwarcie pliku z Eksploratora");
            ws.ApplySettings(UiLanguage.Polish,Appearance.Volca,true,false);
            p.Mouse(63,68);Library.Check(!e.Visible,"Ignorowanie wyłączenia automatycznego edytora");
            var screen=Screen.FromControl(form).WorkingArea;
            wave.Bounds=new(screen.Left+76,screen.Top+52,630,240);
            var custom=wave.Bounds;
            wave.Close();samples.Mouse(76,89);
            Library.Check(wave.Visible && wave.Bounds==custom,"Własne położenie Waveform");
            form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
            using var next=new Desk{LayoutPath=path,ProbeUsb=(_,_)=>null};
            next.Show();Application.DoEvents();
            Library.Check(next.Workspace.Wave.Visible && next.Workspace.Wave.Bounds==custom &&
                !next.Workspace.Editor.Visible && next.Workspace.Theme==Appearance.Volca,
                "Układ początkowy zastąpił zapisane ustawienia");
            next.Close();
            Console.WriteLine("OK first layout, hidden panels, file/sample vs empty slot, pattern vs track, keyboard focus and custom layout");
        }finally{temp.Delete(true);}
    }
}
