namespace VolcaDesk;

sealed partial class Desk {
    internal DiskClip? Clip {get;private set;}
    internal DiskClip? Disk {get;private set;}
    internal bool WritingAudio {get;private set;}
    CancellationTokenSource? loadingAudio;
    internal bool OpeningAudio=>loadingAudio!=null;
    PlayMode previousMode;
    internal void AudioNotice(string heading,string message){
        if(!IsDisposed && !Disposing)ShowPrompt(new TaskDialogPage{
            Caption="VolcaDesk",Heading=T(heading),Text=T(message),Icon=TaskDialogIcon.Warning,Buttons={TaskDialogButton.OK}
        });
    }
    bool LeaveFile(Action afterSave){
        if(WritingAudio)return false;
        if(Clip is not {Dirty:true} clip)return true;
        var save=new TaskDialogButton(T("Zapisz…"));
        var discard=new TaskDialogButton(T("Nie zapisuj"));
        var choice=ShowPrompt(new TaskDialogPage{
            Caption="VolcaDesk",Heading=T("Masz niezapisane zmiany pliku audio."),
            Text=Path.GetFileName(clip.FilePath)+"\n"+T("Zapis biblioteki nie zmienia oryginału na dysku."),
            Icon=TaskDialogIcon.Warning,Buttons={save,discard,new TaskDialogButton(T("Anuluj"))},
            DefaultButton=save,AllowCancel=true
        });
        if(choice==save){
            UseClip(clip);
            _=SaveAudio(false,afterSave);
        }
        return choice==discard;
    }
    void CancelOpen(){
        loadingAudio?.Cancel();loadingAudio=null;
        Workspace.Explorer.Reading=null;
    }
    internal async Task OpenAudioFile(string file,bool play=false){
        if(!CanOrganize)return;
        CancelOpen();
        if(Clip is {} known && string.Equals(known.FilePath,file,StringComparison.OrdinalIgnoreCase) && known.Dirty){
            UseClip(known);if(play)PlaySound();return;
        }
        if(!LeaveFile(()=>_=OpenAudioFile(file,play)))return;
        using var cts=loadingAudio=new();
        Workspace.Explorer.Reading=file;
        try{
            var clip=await Task.Run(()=>DiskClip.Read(file,cts.Token),cts.Token);
            if(loadingAudio!=cts || InProgress || IsDisposed)return;
            UseClip(clip);
            if(play)PlaySound();
        }catch(OperationCanceledException){}
        catch(Exception e){if(loadingAudio==cts)AudioNotice("Nie otwarto nagrania",e.Message);}
        finally{if(loadingAudio==cts){loadingAudio=null;Workspace.Explorer.Reading=null;}}
    }
    void UseClip(DiskClip clip){
        StopAudio();
        if(Disk==null){previousMode=Audio.Mode;Audio.Mode=PlayMode.Once;}
        Clip=Disk=clip;
        Workspace.Explorer.FollowClip();
        Audio.SetBank(clip.Preview(clip.Edit));
        bool focus=Workspace.Explorer.ContainsFocus;
        preview=true;Workspace.Wave.Reveal();RefreshSound();Workspace.Explorer.Invalidate();
        if(focus)Workspace.Explorer.Focus();
    }
    void UseBank(){
        CancelOpen();
        if(Disk==null)return;
        StopAudio();Disk=null;
        Audio.Mode=previousMode;
        if(pending!=null)Audio.SetBank(pending);
        Workspace.Explorer.Invalidate();
    }
    internal async Task SaveAudio(bool export,Action? afterSave=null){
        if(Disk is not {} clip || !CanOrganize || loadingAudio!=null)return;
        if(!export){
            var replace=new TaskDialogButton(T("Nadpisz oryginał"));
            var wav=new TaskDialogButton(T("WAV dla Volki…"));
            var answer=ShowPrompt(new TaskDialogPage{
                Caption="VolcaDesk",Heading=T("Nadpisać oryginalny plik audio?"),
                Text=clip.FilePath+"\n\n"+T("Zapiszesz tylko fragment A–B z ustawioną prędkością i poziomem. ")+
                    T("Nadpisanie zachowuje kanały i częstotliwość źródła. Możesz utracić dodatkowe metadane. Ponowna kompresja stratna może pogorszyć jakość.")+
                    (clip.Compatible?"":"\n"+T("Aby uzyskać zgodny format, wybierz WAV dla Volki.")),
                Icon=TaskDialogIcon.Warning,Buttons={replace,wav,new TaskDialogButton(T("Anuluj"))},
                DefaultButton=wav,AllowCancel=true
            });
            if(answer!=replace && answer!=wav)return;
            export=answer==wav;
        }
        string path=clip.FilePath;
        if(export){
            using var dlg=new SaveFileDialog{
                Filter=T("WAV dla Volki")+" (mono, 31 250 Hz, PCM 16 bit)|*.wav",DefaultExt="wav",
                InitialDirectory=Path.GetDirectoryName(path),FileName=Path.GetFileNameWithoutExtension(path)+"-Volca.wav",
                Title=T("Zapisz nowy WAV dla Volki"),OverwritePrompt=false,RestoreDirectory=true
            };
            if(PickFile(dlg)!=DialogResult.OK)return;
            path=dlg.FileName;
        }
        StopAudio();WritingAudio=true;Workspace.Wave.Invalidate();Workspace.Explorer.Invalidate();
        try{
            var saved=await Task.Run(()=>clip.Save(path,!export));
            if(IsDisposed)return;
            UseClip(saved);
            Workspace.Explorer.Browse(Path.GetDirectoryName(path)!,path);
            Log("Zapisano audio  /  "+Path.GetFileName(path));
        }catch(Exception e){AudioNotice("Nie zapisano nagrania",e.Message);return;}
        finally{WritingAudio=false;Workspace.Wave.Invalidate();Workspace.Explorer.Invalidate();Invalidate();}
        if(afterSave!=null)BeginInvoke(afterSave);
    }
}
