using System.Buffers.Binary;
namespace VolcaDesk;

sealed partial class PatternEditor {
    internal void ImportFromMenu(){
        Mouse(19,16,pump:false);
        Library.Check(actions.Visible && actions.Items[0].Text=="Importuj pattern… (beta)","Nie otwarto menu edytora");
        actions.Close();actions.Items[0].PerformClick();
    }
}

sealed partial class PatternImportDialog {
    internal void CheckImport(string folder,string? preview,bool cancel,bool firstBank){
        string pick="";
        Pick=d=>{d.FileName=pick;return DialogResult.OK;};
        int conversions=0,errors=0;
        bool convert=false;
        Confirm=p=>{
            if(p.Buttons.Count==2){
                conversions++;
                return p.Buttons[convert?0:1];
            }
            Library.Check(p.Text!.Contains("Piano roll"),"Brak podpowiedzi eksportu do MIDI");
            errors++;
            return TaskDialogButton.OK;
        };
        void Click(string filename,int part=-1){
            pick=Path.Combine(folder,filename);
            (part<0?choose:files[part]).PerformClick();
            Tests.WaitForImport(()=>loading==null);
        }
        void Capture(string label){
            if(preview==null)return;
            using var image=new Bitmap(Width,Height);
            DrawToBitmap(image,new(Point.Empty,Size));
            image.Save(Path.ChangeExtension(preview,label+".png"));
        }
        Capture("import-empty");
        Click("Projekt.flp");
        Library.Check(errors==1 && !apply.Enabled,"Odrzucenie projektu DAW");
        demo.PerformClick();
        Tests.WaitForImport(()=>loading==null);
        Library.Check(midi is {Steps:16,Hits:18} && midi.Pages.Length==1 && !accept.Visible &&
            draft.Rows[0] is {Name:"Kick",Mask:0x941} && draft.Rows[1] is {Name:"Snare",Mask:0x1010} &&
            draft.Rows[2]?.Name=="Closed hat" && draft.Rows[3]?.Name=="Clap","Niezależny przykład MIDI z czterema partiami");
        Capture("import-demo");
        if(firstBank){
            for(int i=0;i<4;i++)Click("Short.wav",i);
            Library.Check(apply.Enabled && draft.Files.Length==1,"Pierwszy bank z przykładu MIDI i wspólnego sampla");
            apply.PerformClick();return;
        }
        Click("Rytm.mid");
        Library.Check(pages.Items.Count==2 && !apply.Enabled && accept.Visible &&
            summary.Text.Contains("(+16)") && summary.Text.Contains("(+2)"),"Brak nadwyżek po imporcie");
        sources[0].SelectedIndex=12;
        Library.Check(draft.Rows[0]?.Key.Note==47,"Nie można wybrać partii spoza pierwszej dziesiątki");
        Capture("import-wide");
        pages.SelectedIndex=1;
        Library.Check(draft.Rows[0]?.Key.Note==36 && draft.Rows[1]?.Key.Note==38 && !apply.Enabled,"Wybór drugiej części");
        Click("Snare.wav",1);
        Library.Check(conversions==1 && draft.Files.Length==0,"Anulowanie konwersji");
        convert=true;
        Click("Snare.wav",1);
        Library.Check(conversions==2 && draft.Files.Single().Sample.Pcm.Length==6250,"Konwersja pliku stereo do mono");
        Click("Snare.wav",0);
        Library.Check(draft.Files.Length==1 && conversions==2,"Wielokrotne dodanie tego samego pliku");
        Click("Long.wav",0);
        accept.Checked=true;
        Library.Check(!apply.Enabled && usage.Text.Contains("Ponad limit") && usage.Text.Contains(DeviceCapacity.Megabytes(draft.Size-DiskClip.Limit)),
            "Łączny rozmiar po konwersji");
        Capture("import-limit");
        if(cancel){CancelButton!.PerformClick();return;}
        sounds[0].SelectedIndex=1;
        Library.Check(draft.Sounds[0]!.Index==1 && draft.Files.Length==1 && apply.Enabled,"Przypisanie z biblioteki");
        Capture("import-ready");
        apply.PerformClick();
    }
}

static partial class Tests {
    internal static void WaitForImport(Func<bool> done)=>Until(done);

    static byte[] Smf(int format,params byte[][] tracks){
        using var buffer=new MemoryStream();
        buffer.Write("MThd"u8);buffer.Write([0,0,0,6,0,(byte)format,0,(byte)tracks.Length,0,96]);
        byte[] size=new byte[4];
        foreach(var track in tracks){
            buffer.Write("MTrk"u8);BinaryPrimitives.WriteInt32BigEndian(size,track.Length+4);
            buffer.Write(size);buffer.Write(track);buffer.Write([0,255,47,0]);
        }
        return buffer.ToArray();
    }
    static void PatternImportTests(string? preview){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-MIDI-");
        try{
            string FileAt(string file)=>Path.Combine(dir.FullName,file);
            byte[] drum=[0,255,3,4,75,105,99,107,0,192,60,0,176,7,90,0,153,36,99,1,36,90,23,36,0,
                0,36,110,24,153,38,100,0,240,2,1,247,0,137,38,0,0x82,56,153,36,80];
            var simple=Smf(0,drum);
            var parsed=MidiPattern.Parse(simple);
            var lane=parsed.Pages.Single().Lanes[0];
            Library.Check(lane.Key==new MidiKey(1,10,36) && lane.Mask==0x8003 && lane.Rounded==1 &&
                lane.Merged==1 && lane.Name=="Kick" && parsed.Hits==5,"MIDI 0, running status, meta, sysex, kwantyzacja, krok 16");
            for(int n=0;n<simple.Length;n++){
                try{MidiPattern.Parse(simple.AsSpan(0,n));throw new Exception("Zaakceptowano ucięty plik");}
                catch(InvalidDataException){}
            }
            var smpte=simple.ToArray();smpte[12]=0xe7;
            ExpectError(()=>MidiPattern.Parse(smpte));
            ExpectError(()=>MidiPattern.Parse(Smf(2,drum)));
            ExpectError(()=>MidiPattern.Parse(Smf(0,[])));
            ExpectError(()=>MidiPattern.Parse(Smf(0,[0,36,100])));
            ExpectError(()=>MidiPattern.Parse(Smf(0,[128,128,128,128,0,153,36,99])));
            byte[] tempo=[0,255,81,3,7,161,32,0x86,0,255,1,0];
            List<byte> hits=[0,255,3,5,68,114,117,109,115];
            for(byte n=36;n<48;n++)hits.AddRange([0,153,n,110]);
            hits.AddRange([0x83,0,153,36,99,48,38,99,48,36,99,48,38,99,48,36,99,48,38,99,48,36,99,48,38,99]);
            var full=Smf(1,tempo,hits.ToArray());
            File.WriteAllBytes(FileAt("Rytm.mid"),full);
            var sequence=MidiPattern.Parse(full);
            var page=sequence.Pages[1];
            Library.Check(sequence.Steps==32 && page.Start==16 && page.Lanes.Length==2 &&
                page.Lanes[0].Mask==0x1111 && page.Lanes[1].Mask==0x4444,"MIDI 1, odliczanie osobno dla każdej ścieżki");
            var stereo=new byte[4410*4];Array.Fill(stereo,(byte)47);
            SampleEdit.Export(FileAt("Snare.wav"),stereo,2,44100);
            SampleEdit.Export(FileAt("Short.wav"),stereo,1,Slot.SampleRate);
            SampleEdit.Export(FileAt("Long.wav"),new byte[DiskClip.Limit],1,Slot.SampleRate);
            var occupied=Library.Empty();
            for(int i=0;i<200;i++)occupied.Slots[i]=new("Kick",65535,16384,[1,1]);
            var blocked=new PatternDraft(occupied,0);
            blocked.Select(page);
            blocked.Sounds[0]=new(-1,occupied.Slots[0],"test.wav");
            Library.Check(!blocked.Ready && blocked.Free.Length==0,"Brak wolnych slotów");
            ExpectError(()=>blocked.Build());
            using var io=Music();
            var wire=new RecordingVolca(io);
            string path=FileAt("test.vlcspllib");
            using var form=new Desk{ProbeUsb=(_,_)=>null,OpenPort=_=>wire,OpenAudio=()=>new OutputStub(),
                PickFile=d=>{d.FileName=path;return DialogResult.OK;},ShowPrompt=p=>throw new Exception(p.Text)};
            form.Show();Application.DoEvents();
            var ws=form.Workspace;
            void Open(bool fromEditor,bool firstBank=false){
                Exception? failure=null;
                using var timer=new System.Windows.Forms.Timer{Interval=60};
                timer.Tick+=(_,_)=>{
                    var dialog=Application.OpenForms.OfType<PatternImportDialog>().FirstOrDefault();
                    if(dialog==null)return;
                    timer.Stop();
                    try{dialog.CheckImport(dir.FullName,preview,fromEditor && !firstBank,firstBank);}
                    catch(Exception ex){failure=ex;}
                    finally{if(dialog.Visible)dialog.Close();}
                };
                timer.Start();
                if(fromEditor)ws.Editor.ImportFromMenu();else ws.Patterns.RightClickPattern(import:true);
                if(failure!=null)throw failure;
                Library.Check(!timer.Enabled,"Nie otwarto importera");
            }
            form.Press(Keys.F8);ws.Editor.Size=ws.Editor.Design;
            Open(true);
            Library.Check(form.PendingBank==null && !form.Changes.Any,"Anulowanie stworzyło bank");
            Open(true,true);
            Library.Check(form.PendingBank is {Used:1} local && local.GetTrack(0,0)==new Track(0,0x941) &&
                form.Changes.Local && local.Slots[0].Name=="Short" && form.CanSend(false) && form.CanSend(true),
                "Import z menu edytora bez pobrania biblioteki");
            form.MarkSaved();
            var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
            var original=form.PendingBank!;
            Library.Check(form.SaveBank(),"Tworzenie biblioteki");
            ws.Patterns.Size=ws.Patterns.Design;
            Open(false);
            var next=form.PendingBank!;
            int slot=form.Changes.Indices(false).Single();
            Library.Check(next.PatternName(1)=="Groove A" && next.GetTrack(1,0)==new Track(1,0x1111) &&
                next.GetTrack(1,1)==new Track(slot,0x4444) && next.ActiveSteps(1)==65535 &&
                form.Changes.Indices(true).SequenceEqual(new[]{1}) && next.Slots[slot].Pcm.Length==6250 &&
                original.Slots[slot].Pcm.Length==0 && original.References(slot)=="" && ws.Patterns.Index==1 &&
                ws.Wave.Range(slot).End==3125 && ws.Samples.Bank==next,"Podmiana tylko wskazanego patternu i dodanie sampla");
            Library.Check(PreviewEngine.PatternAudio(next,1,120).Any(b=>b!=0),"Brak sygnału po imporcie");
            Library.Check(form.SaveBank() && next.Difference(path)==null && wire.Messages.Count==0 &&
                File.ReadAllBytes(FileAt("Rytm.mid")).SequenceEqual(full) && new FileInfo(FileAt("Snare.wav")).Length>stereo.Length,
                "Zapis lokalny, bez zmian MIDI i plików źródłowych");
            form.Audio.Mode=PlayMode.Once;
            int previous=Enumerable.Range(0,200).LastOrDefault(i=>i<slot && next.Slots[i].Pcm.Length>0,199);
            form.SelectSound(false,previous);form.Audio.Move(1);
            Library.Check(form.Audio.Head.Index==slot,"Następny sampel pominął zaimportowany slot");
            form.Audio.Mode=PlayMode.Shuffle;
            form.SelectSound(false,1);
            var order=new HashSet<int>();
            for(int i=0;i<next.Used;i++){order.Add(form.Audio.Head.Index);form.Audio.Move(1);}
            Library.Check(order.Count==next.Used && order.Contains(slot),"Shuffle pominęło dodany sampel");
            ws.Editor.Press(Keys.Control|Keys.Z);
            Library.Check(!form.CanSend(true) && form.PendingBank!.Slots[slot]==next.Slots[slot],"Cofnięcie patternu i zachowanie sampla");
            form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
            Console.WriteLine("OK MIDI 0/1, bounds, quantization, page/part selection, conversion, bank limits, cancel, save, undo and no device writes");
        }finally{dir.Delete(true);}
    }
}
