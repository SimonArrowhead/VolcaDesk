using System.Runtime.InteropServices;
using NAudio.Wave;
namespace VolcaDesk;

static partial class Tests {
    static Fixture Music(){
        var fixture=Example();
        var data=fixture.source;
        for(int i=0;i<200;i++){
            int length=i is 1 or 5 or 8 or 199?3125:0;
            var bytes=new byte[length*2];
            MemoryMarshal.Cast<byte,short>(bytes.AsSpan()).Fill((short)(i==1?1000:i==5?2000:i==8?3000:4000));
            data.Slots[i]=new($"Slot {i}",65535,16384,bytes);
        }
        foreach(var p in data.Patterns){
            for(int i=0;i<10;i++){
                var part=p.AsSpan(Library.PartOffset(i),768);
                part[0]=1;part[9]=16;part[10]=255;part[11]=192;part[12]=192;
                part[14]=255;part[19]=255;part[20]=255;
            }
        }
        return fixture;
    }
    static byte[] Render(PreviewEngine engine,int frames){
        byte[] buffer=new byte[4*frames];
        Library.Check(engine.Read(buffer,0,buffer.Length)==buffer.Length,"Rozmiar danych stereo");
        return buffer;
    }
    static void SoundTests(){
        using var sample=Music();
        var bank=sample.source;
        var engine=new PreviewEngine{Volume=100};
        engine.SetBank(bank);
        Library.Check(engine.Mode==PlayMode.Once && engine.Head.Index==1 && engine.Play(),"Domyślny odsłuch");
        var first=Render(engine,1200);
        Library.Check(BitConverter.ToInt16(first,0)==1000 && BitConverter.ToInt16(first,2)==1000,"Pierwsza ramka i oba kanały");
        engine.Pause();var paused=engine.Head;
        Library.Check(Render(engine,240).All(b=>b==0) && engine.Head==paused,"Pauza przesuwa dźwięk");
        engine.Seek(.5);engine.Play();
        Library.Check(Math.Abs(engine.Head.Seconds-.05)<.00001,"Przewijanie");
        Render(engine,2402);
        Library.Check(engine.Head.State==Transport.Stopped && engine.Head.Index==1,"Pojedynczy sampel zagrał kolejny");
        engine.Select(false,2);Library.Check(!engine.Play(),"Odtwarzanie pustego slotu");
        engine.Move(1);Library.Check(engine.Head.Index==5,"Pominięcie pustych slotów");
        engine.Move(-1);Library.Check(engine.Head.Index==1,"Poprzedni zajęty slot");
        int[] Order(PlayMode mode,int start,int count){
            engine.Stop();engine.Mode=mode;engine.Select(false,start);engine.Play();
            var bytes=Render(engine,count*4800+3);
            return Enumerable.Range(0,count).Select(i=>BitConverter.ToInt16(bytes,(i*4800+10)*4)/1000).ToArray();
        }
        Library.Check(Order(PlayMode.ToEnd,5,4).SequenceEqual([2,3,4,0]) && engine.Head.State==Transport.Stopped,"Do końca listy");
        Library.Check(Order(PlayMode.RepeatOne,8,4).SequenceEqual([3,3,3,3]),"Pętla utworu");
        Library.Check(Order(PlayMode.RepeatAll,8,5).SequenceEqual([3,4,1,2,3]),"Pętla listy");
        var shuffle=Order(PlayMode.Shuffle,8,5);
        Library.Check(shuffle[0]==3 && shuffle[4]==0 && shuffle.Take(4).Order().SequenceEqual([1,2,3,4]) &&
            engine.Head.State==Transport.Stopped,"Losowanie bez powtórzeń");
        engine.Play();Render(engine,5000);
        Library.Check(engine.Head.State==Transport.Playing,"Ponowna sesja Shuffle kończy się po jednej pozycji");
        var repeat=Order(PlayMode.ShuffleRepeat,5,120);
        for(int i=0;i<120;i+=4){
            Library.Check(repeat.Skip(i).Take(4).Order().SequenceEqual([1,2,3,4]) &&
                (i==0 || repeat[i-1]!=repeat[i]),"Powtórka w Shuffle Repeat");
        }
        engine.Stop();
        var pattern=bank.Patterns[0];
        pattern[8]=5;pattern[9]=0;
        for(int i=0;i<10;i++){
            pattern[Library.PartOffset(i)+2]=1;
            pattern[Library.PartOffset(i)+3]=0;
        }
        engine.Select(true,0);engine.Play();
        first=Render(engine,1);
        Library.Check(engine.Head is {Step:0,Pulse:true} && BitConverter.ToInt16(first,0)==4800 && BitConverter.ToInt16(first,2)==4800,
            "Jednoczesny miks 10 partii");
        Render(engine,5000);
        Library.Check(engine.Head is {Step:0,Pulse:false},"Dioda nie wygasła");
        Render(engine,1000);
        Library.Check(engine.Head.Step==2,"Active Step lub tempo 120");
        engine.Tempo=60;Render(engine,6100);
        Library.Check(engine.Head.Step==2,"Zmiana tempa bez restartu");
        Render(engine,6000);
        Library.Check(engine.Head.Step==0,"Pętla patternu");
        engine.LoopPattern=false;Render(engine,24000);
        Library.Check(engine.Head.State==Transport.Stopped,"Koniec patternu");
        for(int i=0;i<9;i++)pattern[Library.PartOffset(i)+9]=0;
        pattern[Library.PartOffset(9)+11]=128;
        engine.Play();first=Render(engine,1);
        Library.Check(BitConverter.ToInt16(first,0)==480 && BitConverter.ToInt16(first,2)==0,"Wyciszenie partii lub panorama");
        engine.Volume=0;Library.Check(Render(engine,128).All(x=>x==0),"Wyciszenie");
        Console.WriteLine("OK stereo, pause, seek, empty slots, six playback modes, 30 shuffle rounds, ten parts, active steps, mute, pan, BPM and LED");
    }
    static void RenderBank(Library bank){
        var engine=new PreviewEngine{LoopPattern=false};
        engine.SetBank(bank);int audible=0;
        for(int i=0;i<bank.Patterns.Count;i++){
            engine.Select(true,i);
            if(!engine.Play())continue;
            var bytes=Render(engine,PreviewEngine.Rate*2+1);
            if(bytes.Any(b=>b!=0))audible++;
            else{
                for(int p=0;p<10;p++){
                    var track=bank.GetTrack(i,p);
                    var offset=Library.PartOffset(p);
                    Library.Check((track.Steps&bank.ActiveSteps(i))==0 || bank.Slots[track.Slot].Pcm.Length==0 ||
                        (bank.Patterns[i][offset+9]&16)==0 || (bank.Patterns[i][offset+10]&127)==0,
                        $"Cisza mimo aktywnego tracku {p+1} w patternie {i+1}");
                }
            }
            Library.Check(engine.Head.State==Transport.Stopped,"Za długi pattern");
        }
        Console.WriteLine($"OK pattern render, signal in {audible}/16 patterns");
    }
    static void LayoutTests(){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-windows-");
        string path=Path.Combine(dir.FullName,"layout.json");
        try{
            Rectangle main,log,patterns;
            using(var form=new Desk{LayoutPath=path}){
                form.Show();Application.DoEvents();
                var ws=form.Workspace;
                Library.Check(!ws.Log.Visible && ws.Patterns.Visible && ws.Samples.Visible,"Układ początkowy");
                form.Press(Keys.F5);
                ws.PickTheme(Appearance.Winamp);
                form.Audio.Tempo=136;form.Audio.Volume=47;
                var origin=Screen.FromControl(form).WorkingArea.Location;
                main=form.Bounds=new(origin.X+8,origin.Y+10,600,206);
                log=ws.Log.Bounds=new(origin.X+35,origin.Y+275,568,161);
                patterns=ws.Patterns.Bounds=new(origin.X+390,origin.Y+40,569,370);
                ws.Patterns.Mouse(-42,16);
                ws.Pick("Biblioteka");
                Library.Check(!ws.Samples.Visible,"Biblioteka pozostała otwarta po kliknięciu zaznaczonej pozycji");
                form.Close();Until(()=>form.IsDisposed);
            }
            using(var form=new Desk{LayoutPath=path}){
                form.Show();Application.DoEvents();
                var ws=form.Workspace;
                Library.Check(form.Bounds==main && ws.Log.Visible && ws.Log.Bounds==log && !ws.Samples.Visible &&
                    ws.Patterns.RolledUp && ws.Theme==Appearance.Winamp && form.Audio.Tempo==136 && form.Audio.Volume==47,
                    $"Nie odtworzono układu. Ekranik {form.Bounds}, Konsola {ws.Log.Bounds}, skórka {ws.Theme}");
                ws.Patterns.Mouse(-42,16);
                Library.Check(ws.Patterns.Bounds==patterns,"Wymiary po rozwinięciu");
                ws.Log.Close();form.Close();
            }
            // Pliki 0.2.21 pamiętały pełny ekran i zwinięty ekranik.
            var old=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            old.AsObject().Remove("Version");
            old["Main"]!["Rolled"]=true;
            old["Patterns"]!["Full"]=true;
            old["Patterns"]!["Visible"]=false;
            File.WriteAllText(path,old.ToJsonString());
            using(var form=new Desk{LayoutPath=path}){
                form.Show();Application.DoEvents();
                var ws=form.Workspace;
                Library.Check(form.Floating && !form.RolledUp && form.Bounds==main && ws.Patterns.Floating &&
                    ws.Patterns.Bounds==patterns && ws.Samples.Floating && !ws.Log.Visible && ws.Theme==Appearance.Winamp,
                    "Migracja własnego układu");
                ws.Patterns.Close();ws.Samples.Close();
                form.Close();
                Library.Check(!File.ReadAllText(path).Contains("\"Full\""),"Zapisano nieaktualny stan");
            }
            using(var form=new Desk{LayoutPath=path}){
                form.Show();Application.DoEvents();
                Library.Check(!form.Workspace.Patterns.Visible && !form.Workspace.Samples.Visible,
                    "Po migracji nie zapamiętano zamknięcia paneli");
                form.Close();
            }
            foreach(bool narrow in new[]{false,true}){
                var legacy=new DeckLayout(Appearance.Studio,new(10,10,556,226,true,false),new(10,236,556,168,false,false),
                    new(566,10,626,394,false,false),new(narrow?566:1192,narrow?404:10,418,394,false,false),137,42);
                legacy.Write(path);
                using var form=new Desk{LayoutPath=path};
                form.Show();Application.DoEvents();
                var ws=form.Workspace;
                Library.Check(ws.Patterns.Floating && ws.Samples.Floating && ws.Samples.Top==form.Bottom &&
                    ws.Samples.Left==form.Left && ws.Samples.Width==form.Width && !ws.Log.Visible &&
                    ws.Theme==Appearance.Studio && form.Audio.Tempo==137 && form.Audio.Volume==42,"Migracja układu początkowego");
                form.Close();
            }
            File.WriteAllText(path,"{abc");
            using(var form=new Desk{LayoutPath=path}){
                form.Show();Application.DoEvents();
                Library.Check(!form.Workspace.Log.Visible && form.Workspace.Theme==Appearance.Classic,"Uszkodzony plik układu");
                form.Close();
            }
            var panel=new PanelLayout(-5000,3000,500,340,true,false);
            var screen=new Rectangle(50,50,1000,700);
            Library.Check(screen.Contains(panel.BoundsOn(screen,new(350,150))),"Okno zostało poza monitorem");
            Console.WriteLine("OK hidden console, F5, persisted theme, position, size, roll, close, legacy layout, BPM, volume, corrupt file and monitor bounds");
        }finally{dir.Delete(true);}
    }

    sealed class OutputStub:IWavePlayer {
        public void Init(IWaveProvider provider){}
        public void Play()=>PlaybackState=PlaybackState.Playing;
        public void Pause()=>PlaybackState=PlaybackState.Paused;
        public void Stop(){PlaybackState=PlaybackState.Stopped;PlaybackStopped?.Invoke(this,new());}
        public void Dispose()=>Stop();
        public PlaybackState PlaybackState {get;private set;}
        public WaveFormat OutputWaveFormat=>new(48000,16,2);
        public float Volume {get;set;}
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;
    }
    static void PlayerWindowTests(string? preview){
        var fixture=Music();
        using var form=new Desk{OpenPort=_=>fixture,OpenAudio=()=>new OutputStub()};
        form.Show();Application.DoEvents();
        var ws=form.Workspace;
        form.HoverTempo();
        form.CheckDigits("120",preview,"tempo-idle");
        var read=form.Transfer();
        Library.Check(form.Busy,"Brak symulowanego transferu");
        form.CheckDigits("  0",preview,"tempo-transfer");
        Until(()=>read.IsCompleted);
        form.MarkSaved();
        var a=form.Audio;
        ws.CheckMenu();
        form.Mouse(271,192,pump:false);
        form.CheckModes();
        ws.Samples.Mouse(73,89);
        Library.Check(a.Head is {State:Transport.Playing,Pattern:false,Index:1} && Render(a,32).Any(b=>b!=0),
            "Kliknięcie nagrania musi od razu dać dźwięk");
        ws.Wave.CheckTransport(preview);
        ws.Patterns.Mouse(64,68);
        Library.Check(a.Head is {State:Transport.Stopped,Pattern:true,Index:0},"Kliknięcie patternu przejęło odsłuch");
        ws.Patterns.SecondClick(64,68);
        Library.Check(a.Head.State==Transport.Stopped,"Dwuklik patternu uruchomił odsłuch");
        ws.Wave.CheckTransport(preview);
        ws.Patterns.Mouse(64,68);
        Library.Check(a.Head.State==Transport.Stopped,"Kliknięcie grającego patternu");
        ws.Samples.ClickSlot(1,Keys.Control);ws.Samples.ClickSlot(5,Keys.Shift);
        Library.Check(a.Head.State==Transport.Stopped,"Zaznaczanie grupy uruchomiło odsłuch");
        ws.Samples.Mouse(73,109);
        Library.Check(a.Head is {State:Transport.Stopped,Pattern:false,Index:2},"Odsłuch pustego slotu");
        ws.Samples.Mouse(73,89);
        Render(a,128);
        double progress=a.Head.Position;
        ws.Samples.SecondClick(73,89);
        Library.Check(a.Head.Position==progress,"Dwuklik powtórzył początek sampla");
        Console.WriteLine("OK library click audio, no double trigger, silent pattern selection, Waveform transport");
        form.Mouse(74,180);
        Library.Check(a.Head is {State:Transport.Playing,Pattern:false,Index:1},"Wybór sampla i Play");
        form.Mouse(114,180);Library.Check(a.Head.State==Transport.Paused,"Pauza");
        form.Wheel(516,180,1);
        form.CheckDigits("125");
        form.Fine(true);form.Wheel(516,180,-1);form.Fine(false);
        form.CheckDigits("124");
        form.ResetTempoByMouse();
        form.CheckDigits("120",preview,"tempo-paused");
        Until(()=>!form.TempoVisible);
        form.CheckDigits("001",preview,"tempo-restored");
        Library.Check(a.Head.State==Transport.Paused && a.Tempo==120,"Powrót z BPM w pauzie");
        form.Mouse(278,145);Library.Check(Math.Abs(a.Head.Position-.5)<.01,"Przewijanie paskiem");
        form.Press(Keys.Space);
        form.Mouse(196,180);Library.Check(a.Head.Index==5 && ws.Samples.Selection==5,"Następny");
        form.Mouse(32,180);Library.Check(a.Head.Index==1 && ws.Samples.Selection==1,"Poprzedni");
        form.Mouse(156,180);Library.Check(a.Head.State==Transport.Stopped,"Stop");
        using var example=Example();
        for(int p=0;p<10;p++){
            var start=Library.PartOffset(p);
            example.source.Patterns[0].AsSpan(start,4).CopyTo(form.PendingBank!.Patterns[0].AsSpan(start));
        }
        for(int i=0;i<16;i++)form.PendingBank!.Slots[i]=example.source.Slots[i];
        a.SetBank(form.PendingBank!);
        ws.Patterns.Mouse(64,68);
        form.Mouse(516,180,0,-(int)Math.Round(12*form.ScaleUI));
        Library.Check(a.Tempo is >=131 and <=133,$"Pokrętło tempa {a.Tempo} przy skali {form.ScaleUI}");
        ws.Patterns.Press(Keys.Enter);
        Render(a,1024);
        Library.Check(a.Head is {State:Transport.Playing,Pattern:true,Pulse:true},"Start patternu");
        form.CheckDigits(a.Tempo.ToString(),preview,"tempo-pattern");
        a.Tempo=45;form.Wheel(516,180,-1);
        form.CheckDigits(" 40",preview,"tempo-low");
        Library.Check(a.Head is {State:Transport.Playing,Pattern:true,Index:0},"Zmiana BPM zatrzymała odsłuch");
        foreach(var theme in new[]{Appearance.Volca,Appearance.Winamp}){
            ws.PickTheme(theme);
            form.CheckDigits(" 40");
            ws.Preview(preview,"player-"+theme);
        }
        form.Press(Keys.V);
        form.Mouse(243,168);
        Library.Check(!a.Head.Pattern && a.Head.Index==1,"SMP");
        form.OpenAudio=()=>throw new IOException("test wyjścia");
        form.Press(Keys.X);
        Library.Check(form.Status=="BŁĄD AUDIO" && form.CanSave && a.Head.State==Transport.Stopped,"Błąd audio utracił bank");
        if(Environment.GetEnvironmentVariable("VOLCADESK_SILENT_AUDIO_TEST")=="1"){
            form.OpenAudio=()=>new WaveOutEvent{DesiredLatency=48,NumberOfBuffers=3};
            a.Volume=0;
            ws.Patterns.Press(Keys.Enter);
            Until(()=>a.Head.Position>0 || a.Head.State==Transport.Stopped);
            Library.Check(a.Head.State==Transport.Playing,"Brak wyjścia. "+form.Detail);
            form.Press(Keys.C);form.Press(Keys.X);form.Press(Keys.V);
            Console.WriteLine("OK default Windows audio device, silent stereo buffers, pause, resume, stop");
        }
        form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK playback controls, keyboard, tempo drag, mode switch and audio failure without losing bank");
    }
}

sealed partial class Desk {
    internal bool TempoVisible=>ShowingTempo;
    internal void HoverTempo()=>OnMouseMove(new(MouseButtons.None,0,(int)((W-40)*ScaleUI),(int)(180*ScaleUI),0));
    internal void CheckDigits(string expected,string? path=null,string? name=null){
        using var bitmap=new Bitmap(Width,Height);
        DrawToBitmap(bitmap,ClientRectangle);
        if(path!=null)bitmap.Save(Path.ChangeExtension(path,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
        // Odczyt siedmiu segmentów z faktycznego obrazu głównego okna.
        (int x,int y)[] segments=[(12,2),(22,12),(22,31),(12,41),(2,31),(2,12),(12,21)];
        int[] digits=[63,6,91,79,102,109,125,7,127,111];
        string actual="";
        for(int i=0;i<3;i++){
            int mask=0;
            for(int j=0;j<segments.Length;j++){
                var (x,y)=segments[j];
                var pixel=bitmap.GetPixel((int)((28+31*i+x)*ScaleUI),(int)((49+y)*ScaleUI));
                if((pixel.ToArgb()&0xffffff)==Signal)mask|=1<<j;
            }
            actual+=mask==0?" ":Array.IndexOf(digits,mask).ToString();
        }
        Library.Check(actual==expected,$"Wyświetlacz [{actual}], oczekiwano [{expected}]");
    }
    internal void CheckModes(){
        Library.Check(modes.Visible && modes.Items.Count==6,"Lista trybów");
        modes.Items[5].PerformClick();
        Library.Check(Audio.Mode==PlayMode.ShuffleRepeat,"Wybór Shuffle Repeat z menu");
        modes.Close();Audio.Mode=PlayMode.Once;
    }
}
