using System.Runtime.InteropServices;
using NAudio.Wave;
namespace VolcaDesk;

sealed partial class SampleWindow {
    internal void RightClick(int index,bool export=true,bool rename=false){
        int Px(int units)=>(int)Math.Round(units*ScaleUI);
        int row=index-First;
        Library.Check(row>=0 && row<Rows,"Slot poza widoczną listą");
        int x=Px(84),y=Px(68+20*row);
        OnMouseDown(new(MouseButtons.Right,1,x,y,0));
        OnMouseUp(new(MouseButtons.Right,1,x,y,0));
        Library.Check(slotMenu.Visible==export,"Menu pod prawym przyciskiem, slot "+index);
        if(!export)return;
        Library.Check(slotMenu.Items.Count==2 && slotMenu.Items[0].Text=="Zmień nazwę…" &&
            slotMenu.Items[1].Text=="Eksportuj do WAV…" && menuSlot==index,
            "Eksport niewłaściwego slotu");
        slotMenu.Items[rename?0:1].PerformClick();
        slotMenu.Close();Application.DoEvents();
    }
}

abstract partial class DeckWindow {
    internal void RightClickName(int x,int y){
        var e=new MouseEventArgs(MouseButtons.Right,1,(int)(x*ScaleUI),(int)(y*ScaleUI),0);
        OnMouseDown(e);OnMouseUp(e);
    }
    protected static void ChooseExport(ContextMenuStrip menu,bool enabled=true){
        Library.Check(menu.Visible,"Brak menu eksportu patternu");
        var item=menu.Items.Cast<ToolStripItem>().Single(i=>i.Text=="Eksportuj do WAV…");
        Library.Check(item.Available && item.Enabled==enabled,"Dostępność eksportu patternu");
        if(enabled)item.PerformClick();
        menu.Close();Application.DoEvents();
    }
}

sealed partial class PatternEditor {
    internal void ExportFromEditor(bool rightClick){
        if(rightClick)RightClickName(NameArea.Left+30,NameArea.Top+7);
        else Mouse(19,16,pump:false);
        ChooseExport(actions);
    }
}

sealed partial class PatternWindow {
    internal void ExportRow(int index,bool enabled=true){
        RightClickName(66,TopRow+(2*index+1)*(BottomRow-TopRow)/32);
        Library.Check(menuPattern==index && patternMenu.Items[0].Available && patternMenu.Items[1].Available,
            "Menu listy po otwarciu menu Waveform");
        ChooseExport(patternMenu,enabled);
    }
    internal void ExportFromWave(bool rightClick){
        var wave=Workspace.Wave;
        if(rightClick)wave.RightClickName(85,40);
        else wave.Mouse(19,16,pump:false);
        Library.Check(!patternMenu.Items[0].Available && !patternMenu.Items[1].Available &&
            !sendPatterns.Available && !sendSeparator.Available,"Inne polecenia w Waveform");
        ChooseExport(patternMenu);
    }
}

abstract partial class DeckWindow {
    internal void SecondClick(int x,int y){
        int px=(int)Math.Round(x*ScaleUI),py=(int)Math.Round(y*ScaleUI);
        OnMouseDown(new(MouseButtons.Left,2,px,py,0));
        OnMouseUp(new(MouseButtons.Left,2,px,py,0));
    }
}

sealed partial class WaveWindow {
    internal void CheckTransport(string? preview){
        var start=Engine.Head;
        void Click(int id){
            EnsureView(Engine.Head);
            var r=ControlBounds(id);
            Library.Check(HitBody(r.Left+2,r.Top+2)==id && HitBody(r.Right-2,r.Bottom-2)==id &&
                r.Right<ControlBounds(shownPattern?MinusId:SaveId).Left,"Przyciski Waveform");
            Mouse(r.Left+r.Width/2,r.Top+r.Height/2);
        }
        if(start.State==Transport.Playing){
            Click(PlayId);
            Library.Check(Engine.Head.State==Transport.Paused && Engine.Head.Position==start.Position,"Pauza w Waveform");
        }
        Picture(preview,start.Pattern?"pattern-transport":"sample-transport");
        Click(PlayId);
        Library.Check(Engine.Head.State==Transport.Playing,"Play w Waveform");
        Click(NextId);
        Library.Check(Engine.Head.State==Transport.Playing && Engine.Head.Pattern==start.Pattern &&
            Engine.Head.Index==(start.Pattern?1:5),"Następny w Waveform pomija puste sloty");
        Click(PreviousId);
        Library.Check(Engine.Head.State==Transport.Playing && Engine.Head.Index==start.Index,"Poprzedni w Waveform");
    }
    internal void ResetByMouse(){
        var r=ControlBounds(ResetId);
        Mouse(r.Left+r.Width/2,r.Top+r.Height/2);
    }
    internal int VisibleFrames=>span;
    internal int DrawnTempo=>mixTempo;
    internal void CheckWaveNavigation(string? preview){
        int Px(int units)=>(int)Math.Round(units*ScaleUI);
        Library.Check(HitBody(55,H-16)==0,"Nieusunięta akcja porównania sampla");
        Library.Check(ControlBounds(ExportId).IsEmpty && !Enumerable.Range(0,W).Any(x=>HitBody(x,ControlsTop+16)==ExportId),
            "Pozostawiono przycisk eksportu sampla");
        var old=Range(1);
        OnMouseMove(new(MouseButtons.None,0,Px(276),Px(100),0));
        Library.Check(hover==ScrubId,"Brak podpowiedzi nad falą");
        Picture(preview,"wave-hover");
        Wheel(276,100,1);
        int start=first,width=span;
        Fine(true);
        Wheel(276,100,-1);
        Library.Check(first>start && span==width,"Shift z kółkiem nie przesuwa w prawo");
        Wheel(276,100,1);
        Library.Check(first==start && span==width,"Shift z kółkiem nie przesuwa w lewo");
        Fine(false);
        Wheel(276,100,-1);
        Library.Check(first==0 && span==frames && old==Range(1),"Przewijanie zmieniło zakres sampla");
        OnMouseLeave(EventArgs.Empty);
    }
    internal void CheckTrimRates(){
        int Px(int units)=>(int)Math.Round(units*ScaleUI);
        int step=Math.Max(1,span/PlotWidth);
        var original=Range(1);
        foreach(bool fine in new[]{true,false}){
            Fine(fine);
            int rate=fine?1:4;
            Wheel(50,-48,1);Wheel(152,-48,-1);
            Library.Check(Range(1)==(original with{Start=step*rate,End=frames-step*rate}),"Tempo kółka A/B");
            Wheel(50,-48,-1);Wheel(152,-48,1);
            Mouse(50,-48,Px(20));Mouse(152,-48,-Px(20));
            var moved=Range(1);
            Library.Check(Math.Abs(moved.Start-20*step*rate)<=step*rate &&
                Math.Abs(frames-moved.End-20*step*rate)<=step*rate,"Tempo pól A/B");
            Change(1,original);
            Mouse(26,64,Px(20));Mouse(601,-78,-Px(20));
            moved=Range(1);
            double distance=20d*span/PlotWidth*rate;
            Library.Check(Math.Abs(moved.Start-distance)<distance*.1 &&
                Math.Abs(frames-moved.End-distance)<distance*.1,"Tempo uchwytów A/B");
            Change(1,original);
        }
        MouseEventArgs At(int x)=>new(MouseButtons.Left,1,Px(x),Px(H-48),0);
        OnMouseDown(At(40));OnMouseMove(At(60));
        Fine(true);OnMouseMove(At(80));OnMouseUp(At(80));
        Library.Check(Math.Abs(Range(1).Start-100*step)<=5*step,"Skok A przy wciśnięciu Shift");
        Fine(false);Change(1,original);
        Console.WriteLine("OK A/B drag, handles, wheel 4:1 and Shift during drag");
    }
    internal void Picture(string? path,string label){
        if(path==null && !IsVolca)return;
        using var bitmap=new Bitmap(Width,Height);
        DrawToBitmap(bitmap,ClientRectangle);
        if(IsVolca)CheckVolcaPlot(bitmap);
        if(path!=null)bitmap.Save(Path.ChangeExtension(path,label+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }
    void CheckVolcaPlot(Bitmap bitmap){
        int Px(int units)=>(int)Math.Round(units*ScaleUI);
        int Count(int rgb,int top,int bottom){
            int count=0;
            for(int y=Px(top);y<Px(bottom);y++)
                for(int x=Px(LeftEdge);x<Px(RightEdge);x++)
                    if((bitmap.GetPixel(x,y).ToArgb()&0xffffff)==rgb)count++;
            return count;
        }
        int OnPlot(int rgb)=>Count(rgb,TopEdge,BottomEdge);
        Library.Check(OnPlot(0x1d1f22)==0 && OnPlot(0x101113)==0,"Ciemny wykres w Jasnej Volce");
        Library.Check(OnPlot(TableColors.Pearl.Background)>1000,"Brak jasnego tła Waveform");
        if(frames==0)return;
        Library.Check(OnPlot(TableColors.Pearl.Text)>100 && OnPlot(red)>15,"Brak ciemnej fali lub kursora");
        if(Engine.Head.Pattern)return;
        Library.Check(OnPlot(0xd3d0ce)>100 && OnPlot(0x484446)>100 &&
            Count(TableColors.Silver.Background,ControlsTop,ControlsTop+32)>500 &&
            Count(TableColors.Silver.Text,ControlsTop,ControlsTop+32)>10,"Uchwyty, wycięte fragmenty lub pola edycji");
    }
    internal void DropCapture(){
        int x=(int)(W/2*ScaleUI),y=(int)(100*ScaleUI);
        OnMouseDown(new(MouseButtons.Left,1,x,y,0));
        Library.Check(Engine.Scrubbing,"Nie chwycono kursora");
        Capture=false;
        Library.Check(!Engine.Scrubbing,"Kursor pozostał chwycony");
    }
}
sealed partial class Desk {
    internal void ResetTempoByMouse(){
        var e=new MouseEventArgs(MouseButtons.Left,2,(int)((W-40)*ScaleUI),(int)(180*ScaleUI),0);
        OnMouseDown(e);OnMouseUp(e);
    }
}
static partial class Tests {
    static void PatternTimingTests(){
        using var io=Music();
        var bank=io.source;
        var engine=new PreviewEngine{LoopPattern=false};
        engine.SetBank(bank);
        foreach(var (bpm,mask,count) in new[]{
            (120,65535,96000),(60,65535,192000),(137,65535,84088),
            (100,0x55d5,64800),(150,0x07ff,52800),(240,0x8000,3000),(40,0,0)}){
            BitConverter.TryWriteBytes(bank.Patterns[0].AsSpan(8),(ushort)mask);
            engine.Tempo=bpm;engine.Select(true,0);
            Library.Check(engine.Head.Duration==count/48000d && PreviewEngine.PatternAudio(bank,0,bpm).Length==count*4,
                $"Czas cyklu i miksu przy {bpm} BPM");
            if(count==0){
                Library.Check(!engine.Play() && !engine.Head.CycleLabel.Contains(" s"),"Czas pustego patternu");continue;
            }
            engine.Play();Render(engine,count-1);
            Library.Check(engine.Head.State==Transport.Playing,"Przedwczesny koniec cyklu");
            Render(engine,1);
            Library.Check(engine.Head.State==Transport.Stopped && engine.Head.Position==1,"Za długi cykl");
        }
        engine.Tempo=120;engine.Select(true,1);engine.Play();Render(engine,48000);
        engine.Tempo=60;
        Library.Check(engine.Head.Position==.5 && engine.Head.Duration==4 && engine.Head.Step==8,"Zmiana tempa przesunęła kursor");
        Render(engine,95999);
        Library.Check(engine.Head.State==Transport.Playing,"Brak drugiej połowy w nowym tempie");
        Render(engine,1);
        Library.Check(engine.Head.State==Transport.Stopped,"Zmiana tempa nie skróciła lub nie wydłużyła reszty cyklu");
        Console.WriteLine("OK pattern duration and mix to one frame, skipped steps, empty sequence and BPM change mid-cycle");
    }
    static void DragTests(){
        using var f=Music();
        var slot=f.source.Slots[1];
        var pcm=MemoryMarshal.Cast<byte,short>(slot.Pcm.AsSpan());
        for(int i=0;i<pcm.Length;i++)pcm[i]=(short)(i*8);
        var engine=new PreviewEngine{Volume=100};
        engine.SetBank(f.source);
        Library.Check(engine.BeginDrag(engine.Head,0,null),"Początek przesuwania");
        engine.DragTo(.5,.02);
        var slow=Render(engine,960);
        engine.DragTo(1,.01);
        var fast=Render(engine,480);
        engine.DragTo(.5,.02);
        var back=Render(engine,960);
        static int At(byte[] raw,int n)=>BitConverter.ToInt16(raw,n*4);
        Library.Check(Math.Abs(At(slow,480)-6250)<=1 && Math.Abs(At(fast,240)-18750)<=1 &&
            At(back,0)>At(back,959) && Math.Abs(At(back,480)-18750)<=1,"Prędkość lub kierunek przesuwania");
        Library.Check(Render(engine,240).All(b=>b==0),"Dźwięk mimo nieruchomego kursora");
        engine.EndDrag();
        Library.Check(engine.Head.State==Transport.Stopped && engine.Head.Position==.5 && engine.Play() &&
            At(Render(engine,1),0)==12500,"Odtwarzanie od kursora");
        engine.Pause();engine.BeginDrag(engine.Head,.2,null);engine.DragTo(.1,.01);engine.EndDrag();
        Render(engine,480);
        Library.Check(engine.Head.State==Transport.Paused && Render(engine,50).All(b=>b==0),"Pauza po przeciąganiu");
        f.source.Slots[1]=slot with{Level=32768,Speed=32768};
        engine.Select(false,1);engine.Play();
        Library.Check(Math.Abs(engine.Head.Duration-.05)<1e-8 && At(Render(engine,1201),1200)==6250,"Poziom lub szybkość sampla");
        engine.Stop();
        f.source.Slots[1]=slot;
        var sequence=f.source.Patterns[0];
        for(int i=1;i<10;i++)sequence[Library.PartOffset(i)+9]=0;
        engine.Select(true,0);
        var mix=PreviewEngine.PatternAudio(f.source,0,120);
        Library.Check(mix.Length==96000*4 && At(mix,1920)>0,"Miks patternu");
        engine.Play();
        engine.BeginDrag(engine.Head,.01,mix);
        engine.DragTo(.02,.01);
        Library.Check(At(Render(engine,480),240)==At(mix,1440),"Odsłuch miksu w trakcie przesuwania");
        engine.EndDrag();
        Library.Check(engine.Head.State==Transport.Playing && At(Render(engine,1),0)==At(mix,1920),
            "Po puszczeniu kursora wybrzmienie zaczęło się od początku kroku");
        Console.WriteLine("OK scrub forward, double speed, reverse, stationary, paused, resumed, gain, rate, stereo pattern seek");
    }
    static void WaveTests(string? preview){
        PatternTimingTests();
        DragTests();
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-wave-");
        string FileIn(string name)=>Path.Combine(dir.FullName,name);
        string layout=FileIn("layout.json"),wav=FileIn("fragment.wav"),copy=FileIn("test.vlcspllib");
        try{
            using var music=Music();
            var bytes=new byte[62500];
            for(int i=0;i<31250;i++){
                double t=i/31250d;
                double u=t*4%1;
                double e=Math.Min(1,u*45)*Math.Exp(-u*3.1)*(1-t*.58);
                short v=(short)(30000*e*Math.Sin(2*Math.PI*(170*t+2*Math.Sin(11*t))));
                BitConverter.TryWriteBytes(bytes.AsSpan(2*i),v);
            }
            BitConverter.TryWriteBytes(bytes.AsSpan(2*29000),short.MinValue);
            music.source.Slots[1]=new("Synth pulses",65535,16384,bytes);
            music.source.Patterns[14][8]=music.source.Patterns[14][9]=0;
            int prompts=0;
            using var form=new Desk{
                LayoutPath=layout,OpenPort=_=>music,OpenAudio=()=>new OutputStub(),ProbeUsb=(_,_)=>null,
                ShowPrompt=p=>{prompts++;return p.Buttons.Single(b=>b.Text=="Nie zapisuj");}
            };
            form.Show();Application.DoEvents();
            var ws=form.Workspace;var wave=ws.Wave;
            Library.Check(!wave.Visible,"Waveform otwarty domyślnie");
            form.Press(Keys.F6);
            Library.Check(wave.Visible,"F6");
            // Gesty poniżej podają współrzędne uchwytów w bazowym rozmiarze edytora.
            wave.Size=wave.Design;
            var read=form.Transfer();Until(()=>read.IsCompleted);
            read.GetAwaiter().GetResult();
            var original=form.PendingBank!;
            var capacity=form.MemoryAtDownload;
            var audio=form.Audio;
            var start=wave.Range(1);
            Library.Check(start==new SampleEdit(0,31250,65535,16384) && audio.Head.Index==1,"Oryginalny zakres");
            form.PickFile=d=>{d.FileName=copy;return DialogResult.OK;};
            form.Press(Keys.Control|Keys.S);
            Library.Check(form.CopyPath==copy,"Pierwsza kopia");
            int Dx(int n)=>(int)Math.Round(wave.ScaleUI*n);
            wave.CheckTrimRates();
            wave.Mouse(26,64,Dx(12));
            wave.Mouse(601,-78,Dx(-19));
            wave.Mouse(260,-48,0,Dx(-20));
            wave.Mouse(358,-48,0,Dx(30));
            Until(()=>!form.Comparing);
            var cut=wave.Range(1);
            var edited=form.PendingBank!;
            Library.Check(capacity!=null && capacity.PcmBytes>edited.Size && form.MemoryAtDownload==capacity,
                "Edycja na PC zmieniła stan pamięci Volki");
            var slot=edited.Slots[1];
            Library.Check(cut.Start>2000 && cut.End<28000 && cut.Speed>16384 && cut.Level<65535 && form.CopyPath==null,
                "Uchwyty, parametry lub status kopii "+cut);
            Library.Check(edited!=original && original.Difference(copy)==null &&
                slot.Pcm.SequenceEqual(bytes[(cut.Start*2)..(cut.End*2)]) && original.Slots[5]==edited.Slots[5] &&
                original.Patterns.SequenceEqual(edited.Patterns),"Zmiana źródła lub innego slotu");
            wave.Mouse(310,104,Dx(44));
            Library.Check(!audio.Scrubbing && audio.Head.Position>.5 && audio.Head.State==Transport.Stopped,"Kursor na fali");
            wave.DropCapture();
            foreach(var theme in Enum.GetValues<Appearance>()){
                ws.PickTheme(theme);
                wave.Picture(preview,"wave-"+theme);
            }
            wave.Mouse(-36,-15);
            Library.Check(wave.VisibleFrames<31250,"Powiększenie wykresu");
            wave.Mouse(-64,-15);
            Library.Check(wave.VisibleFrames==31250,"Cały przebieg");
            wave.CheckWaveNavigation(preview);
            var head=audio.Head;
            ws.Samples.RightClick(0,export:false);
            form.PickFile=d=>{d.FilterIndex=2;d.FileName=wav;return DialogResult.OK;};
            ws.Samples.RightClick(1);
            Library.Check(audio.Head==head && form.PendingBank==edited && form.CopyPath==null,"Eksport zmienił odsłuch lub stan banku");
            using(var file=new WaveFileReader(wav)){
                var samples=new byte[file.Length];file.ReadExactly(samples);
                Library.Check(file.WaveFormat.SampleRate==31250 && file.WaveFormat.Channels==1 &&
                    samples.SequenceEqual(slot.Pcm),"WAV różni się od PCM");
            }
            try{SampleEdit.Export(wav,bytes,1,Slot.SampleRate);throw new Exception("Nadpisano WAV");}
            catch(IOException){}
            string editedPath=FileIn("po edycji.vlcspllib");
            form.PickFile=d=>{d.FileName=editedPath;return DialogResult.OK;};
            form.Press(Keys.Control|Keys.Shift|Keys.S);
            using(var saved=new Fixture(editedPath)){
                var again=Protocol.Download(saved,_=>{},default);
                Library.Check(edited.SameContents(again) && original.Difference(copy)==null,"Zapis i ponowny odczyt po zmianach");
            }
            wave.Press(Keys.Control|Keys.Z);
            Library.Check(wave.Range(1).Level==start.Level && wave.Range(1).Speed==cut.Speed,"Cofnięcie sampla");
            wave.ResetByMouse();
            Until(()=>!form.Comparing);
            Library.Check(wave.Range(1)==start && !wave.HasEdits && form.CopyPath==null,
                "Reset przywraca wersję Volki i zachowuje cel Zapisz jako");
            wave.Picture(preview,"wave-original");
            if(Environment.GetEnvironmentVariable("VOLCADESK_SILENT_AUDIO_TEST")=="1"){
                form.StopAudio();
                audio.Volume=0;
                form.OpenAudio=()=>new WaveOutEvent{DesiredLatency=48,NumberOfBuffers=3};
                form.GrabSound(.35);form.DragSound(.5);
                Library.Check(audio.Scrubbing && form.Status!="BŁĄD AUDIO","Wyjście podczas przesuwania. "+form.Detail);
                form.DragSound(.25);form.DropSound();
                form.PlaySound();
                Until(()=>audio.Head.Position>.25 || audio.Head.State==Transport.Stopped);
                Library.Check(audio.Head.State==Transport.Playing,"Wznowienie przez Windows. "+form.Detail);
                form.StopAudio();form.OpenAudio=()=>new OutputStub();
                Console.WriteLine("OK Windows output, silent drag in both directions and playback");
            }
            ws.Patterns.Mouse(64,68);
            form.Mouse(516,180,0,(int)Math.Round(60*form.ScaleUI));
            wave.Update();
            Library.Check(wave.DrawnTempo==60 && wave.VisibleFrames==192000 && audio.Head.Duration==4,"Tempo przy zatrzymanym PTN");
            form.PlaySound();form.PauseSound();
            form.ResetTempoByMouse();wave.Update();
            Library.Check(wave.DrawnTempo==120 && wave.VisibleFrames==96000 && audio.Head.Duration==2 &&
                audio.Head.State==Transport.Paused,"Reset tempa nie odświeżył czasu podczas pauzy");
            form.StopAudio();
            wave.Mouse(200,114,Dx(45));
            Library.Check(audio.Head.Pattern && audio.Head.Position>.35 && !audio.Scrubbing,"Przesuwanie miksu");
            wave.Picture(preview,"wave-pattern");
            string mixFile=FileIn("miks.wav");
            int exported=0;
            form.PickFile=d=>{
                Library.Check(d.FileName==$"Pattern-{exported+1:00}","Błędna nazwa eksportowanego patternu");
                d.FileName=mixFile;
                return DialogResult.OK;
            };
            wave.Mouse(-50,-45);
            Library.Check(!File.Exists(mixFile),"Przycisk WAV pod wykresem patternu nadal działa");
            void CheckFile(){
                using(var file=new WaveFileReader(mixFile)){
                    var pcm=PreviewEngine.PatternAudio(form.PendingBank!,exported,audio.Tempo);
                    var actual=new byte[file.Length];file.ReadExactly(actual);
                    Library.Check(file.WaveFormat.SampleRate==48000 && file.WaveFormat.Channels==2 &&
                        file.WaveFormat.BitsPerSample==16 && actual.SequenceEqual(pcm),"Niewłaściwy miks patternu");
                }
                File.Delete(mixFile);
            }
            ws.Patterns.ExportFromWave(false);CheckFile();
            ws.Patterns.ExportFromWave(true);CheckFile();
            ws.Editor.ExportFromEditor(false);CheckFile();
            ws.Editor.ExportFromEditor(true);CheckFile();
            wave.Wheel(260,104,1);
            int zoom=wave.VisibleFrames;
            form.PlaySound();Render(audio,1000);
            var prior=audio.Head;
            exported=15;
            ws.Patterns.ExportRow(15);CheckFile();
            wave.Update();
            Library.Check(prior is {Pattern:true,State:Transport.Playing,Index:0} && audio.Head==prior &&
                ws.Patterns.Index==0 && wave.VisibleFrames==zoom && zoom<96000 && !wave.HasEdits,
                "Eksport innego patternu zmienił odsłuch, powiększenie, zaznaczenie lub bank");
            form.StopAudio();wave.Wheel(260,104,-1);
            ws.Patterns.ExportRow(14,enabled:false);
            Library.Check(!File.Exists(mixFile),"Eksport bez aktywnych kroków");
            Console.WriteLine("OK pattern WAV menus, 48 kHz stereo PCM, right-click target, zoom, playback and zero active steps");
            ws.PickTheme(Appearance.Volca);
            wave.Picture(preview,"wave-pattern-Volca");
            ws.Preview(preview,"wave-workspace");
            wave.Close();
            ws.Patterns.Mouse(474,69,(int)(ws.Patterns.ScaleUI*40));
            Library.Check(audio.Head.Pattern && audio.Head.Position>.5 && !audio.Scrubbing,"Oś kroków bez Waveform");
            ws.Patterns.ExportRow(15);CheckFile();
            Library.Check(!wave.Visible,"Eksport otworzył Waveform");
            ws.Pick("Waveform");
            ws.Samples.SelectionKeys=()=>Keys.None;
            ws.Samples.Press(Keys.Home);
            ws.Samples.Mouse(73,109);
            Library.Check(audio.Head.Index==2 && !audio.Play(),$"Pusty slot, wybrano {audio.Head.Index}");
            wave.Picture(preview,"wave-empty-Volca");
            Console.WriteLine("OK light Waveform, trim, handles, time cursor, horizontal pan, pattern and empty slot");
            ws.Samples.Mouse(73,89);
            wave.Change(1,cut);
            Until(()=>!form.Comparing);
            Library.Check(form.CopyPath==editedPath,"Powtórzenie zapisanej edycji nie rozpoznało kopii");
            wave.Change(1,cut with{Start=cut.Start+1});
            Until(()=>!form.Comparing);
            Library.Check(form.CopyPath==null,"Pominięta zmiana o jedną próbkę");
            wave.Mouse(-42,16);
            var bounds=wave.Bounds;
            form.Close();Until(()=>form.IsDisposed);
            Library.Check(prompts==1,"Brak ostrzeżenia po edycji");
            using var reopened=new Desk{LayoutPath=layout};
            reopened.Show();Application.DoEvents();
            Library.Check(reopened.Workspace.Wave.Visible && reopened.Workspace.Wave.RolledUp &&
                reopened.Workspace.Wave.Bounds==bounds,"Zapis położenia i zwinięcia Waveform");
            var group=reopened.Workspace;
            foreach(var screen in new[]{new Rectangle(0,0,1920,1020),new Rectangle(0,0,1280,720),new Rectangle(0,0,1024,720),new Rectangle(0,0,768,1280)}){
                group.Arrange(screen,1.25f);
                var panels=new DeckWindow[]{reopened,group.Patterns,group.Samples,group.Log,group.Wave,group.Explorer};
                Library.Check(panels.All(w=>w.Visible && screen.Contains(w.Bounds) &&
                    panels.All(other=>other==w || !other.Bounds.IntersectsWith(w.Bounds))),"Układ sześciu okien "+screen);
            }
            group.Wave.Close();
            group.Arrange();
            Library.Check(!group.Wave.Visible,"Porządkowanie otworzyło Waveform");
            reopened.Close();
            Console.WriteLine("OK Waveform F6, menu, edit handles, zoom, level, speed, undo, reset, WAV, bank roundtrip, copy status, timeline, empty slot, close prompt, layout");
        }finally{
            File.Delete(copy);File.Delete(FileIn("po edycji.vlcspllib"));File.Delete(wav);File.Delete(layout);dir.Delete();
        }
    }
}
