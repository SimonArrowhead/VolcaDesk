using NAudio.Wave;
namespace VolcaDesk;

sealed partial class Desk {
    internal readonly PreviewEngine Audio=new();
    internal Func<IWavePlayer> OpenAudio=()=>new WaveOutEvent{DesiredLatency=48,NumberOfBuffers=3};
    readonly System.Windows.Forms.Timer clock=new(){Interval=25};
    IWavePlayer? output;
    long drainAt;
    long dragTime;
    bool preview;
    bool ShowingAudio=>preview && CanListen;
    internal int PlayingStep {get;private set;}=-1;
    internal bool CanListen=>(pending!=null || Disk!=null) && !InProgress && !WritingAudio && !Importing;

    internal void SelectSound(bool pattern,int index){
        if(!CanListen || pending==null)return;
        UseBank();Audio.Select(pattern,index);
        if(!pattern)Workspace.Samples.Follow(index);
        Workspace.Patterns.Invalidate();
        preview=true;RefreshSound();
    }
    void RefreshSound(){
        var h=Audio.Head;
        if(Disk==null && h.Index>=0){
            if(h.Pattern)Workspace.Patterns.Follow(h.Index);
            else Workspace.Samples.Follow(h.Index,playback:true);
        }
        if(PlayingStep!=h.Step || h.Pattern)Workspace.Patterns.Invalidate();
        if(Workspace.Editor.Floating && !Workspace.Editor.RolledUp)Workspace.Editor.Invalidate();
        PlayingStep=h.Step;
        if(Workspace.Wave.Floating && !Workspace.Wave.RolledUp)Workspace.Wave.Invalidate();
        Invalidate();
    }
    void AudioTick(){
        RefreshSound();
        // Daj wyjściu dokończyć ostatni bufor także dla sampli krótszych niż jeden takt zegara UI.
        if(Audio.Head.State==Transport.Playing || Audio.Scrubbing)drainAt=0;
        else if(drainAt==0)drainAt=Environment.TickCount64+100;
        else if(Environment.TickCount64>=drainAt)CloseOutput();
    }
    void CloseOutput(){
        clock.Stop();drainAt=0;
        var old=output;output=null;
        if(old==null)return;
        old.PlaybackStopped-=OutputStopped;
        try{old.Dispose();}
        catch(Exception ex){if(!Disposing && !IsDisposed)Log("Błąd zamykania audio. "+ex.Message);}
    }
    void OutputStopped(object? sender,StoppedEventArgs args){
        if(output==null || sender!=output || IsDisposed || Disposing)return;
        AudioError(args.Exception?.Message??"Utracono wyjście dźwięku.");
    }
    void AudioError(string message){
        StopAudio();preview=false;error=true;
        Restore("BŁĄD AUDIO",message);
    }
    internal void StopAudio(){
        Audio.Stop();CloseOutput();
        PlayingStep=-1;
        Workspace.Patterns.Invalidate();Workspace.Editor.Invalidate();Workspace.Wave.Invalidate();Invalidate();
    }
    internal void PlaySound(){
        if(!CanListen)return;
        preview=true;
        if(!Audio.Play()){RefreshSound();return;}
        RunOutput();
    }
    void RunOutput(){
        try{
            if(output==null){
                output=OpenAudio();
                output.PlaybackStopped+=OutputStopped;
                output.Init(Audio);
            }
            output.Play();
            drainAt=0;clock.Start();RefreshSound();
        }catch(Exception e){AudioError(e.Message);}
    }
    internal void GrabSound(double fraction){
        if(!CanListen)return;
        var head=Audio.Head;
        var mix=head.Pattern?Workspace.Wave.Mix(head.Index,Audio.Tempo):null;
        if(!Audio.BeginDrag(head,fraction,mix))return;
        preview=true;dragTime=System.Diagnostics.Stopwatch.GetTimestamp();
        RefreshSound();
    }
    internal void DragSound(double fraction){
        if(!Audio.Scrubbing || Math.Abs(fraction-Audio.Head.Position)<1e-10)return;
        long now=System.Diagnostics.Stopwatch.GetTimestamp();
        Audio.DragTo(fraction,System.Diagnostics.Stopwatch.GetElapsedTime(dragTime,now).TotalSeconds);
        dragTime=now;
        if(output?.PlaybackState!=PlaybackState.Playing)RunOutput();
        else RefreshSound();
    }
    internal void DropSound(){
        if(!Audio.Scrubbing)return;
        Audio.EndDrag();RefreshSound();
    }
    internal void PauseSound(){
        if(!CanListen)return;
        if(Audio.Head.State==Transport.Paused){PlaySound();return;}
        if(Audio.Head.State!=Transport.Playing)return;
        try{
            output?.Pause();Audio.Pause();clock.Stop();RefreshSound();
        }catch(Exception e){AudioError(e.Message);}
    }
    internal void Navigate(int delta){
        if(!CanListen)return;
        if(Disk!=null){Workspace.Explorer.NextFile(delta,Audio.Head.State==Transport.Playing);return;}
        Audio.Move(delta);preview=true;
        RefreshSound();
    }
    internal bool PlaybackKey(Keys key){
        switch(key){
            case Keys.Control|Keys.D:_=Transfer(true);return true;
            case Keys.Control|Keys.O:_=OpenBank();return true;
            case Keys.Control|Keys.S when Disk!=null:_=SaveAudio(false);return true;
            case Keys.Control|Keys.Shift|Keys.S when Disk!=null:_=SaveAudio(true);return true;
            case Keys.Control|Keys.S:SaveBank();return true;
            case Keys.Control|Keys.Shift|Keys.S:SaveBank(true);return true;
            case Keys.Space:
                if(Audio.Head.State==Transport.Playing)PauseSound();else PlaySound();
                return true;
            case Keys.Z:Navigate(-1);return true;
            case Keys.X:PlaySound();return true;
            case Keys.C:PauseSound();return true;
            case Keys.V:StopAudio();return true;
            case Keys.B:Navigate(1);return true;
            case Keys.Escape when Importing:importCancel?.Cancel();return true;
            case Keys.Escape when InProgress || WaitingToSend:CancelTransfer();return true;
        }
        return false;
    }

    readonly ContextMenuStrip modes=new();
    internal void AddBankItems(ContextMenuStrip menu){
        var receive=new ToolStripMenuItem();
        var open=new ToolStripMenuItem("&Otwórz bibliotekę…",null,(_,_)=>_=OpenBank()){ShortcutKeyDisplayString="Ctrl+O"};
        var recent=new ToolStripMenuItem("Ostatnio otwierane");
        var save=new ToolStripMenuItem{ShortcutKeyDisplayString="Ctrl+S"};
        var saveAs=new ToolStripMenuItem("Zapisz &jako…",null,(_,_)=>SaveBank(true)){ShortcutKeyDisplayString="Ctrl+Shift+S"};
        bool cancel=false;
        menu.Opening+=(_,_)=>{
            cancel=InProgress;
            receive.Text=T(Sending?"&Zatrzymaj wysyłkę":Recovering?"&Przerwij naprawę":cancel?"&Anuluj pobieranie":retryPending?"&Spróbuj ponownie":"&Pobierz bibliotekę");
            receive.ShortcutKeyDisplayString=cancel?"Esc":"Ctrl+D";
            receive.Enabled=!Importing && !WritingAudio;
            open.Enabled=CanOpenLibrary;
            PopulateRecent(recent);
            save.Text=T(PreviousBank?"&Zapisz poprzednią bibliotekę":workingPath==null?"&Zapisz bibliotekę…":"&Zapisz bibliotekę");
            save.ToolTipText=workingPath??T("Utwórz plik biblioteki .vlcspllib");
            saveAs.Enabled=save.Enabled=CanSave;
        };
        receive.Click+=(_,_)=>{
            // Odbiór mógł się zakończyć, gdy menu było otwarte.
            if(cancel)CancelTransfer();
            else if(!InProgress)_=Transfer(true);
        };
        save.Click+=(_,_)=>SaveBank();
        menu.Items.Add(receive);menu.Items.Add(open);menu.Items.Add(recent);menu.Items.Add(save);menu.Items.Add(saveAs);
    }
    internal static string ModeName(PlayMode mode)=>mode switch{
        PlayMode.Once=>"Jeden sampel",PlayMode.ToEnd=>"Do końca listy",PlayMode.RepeatOne=>"Pętla sampla",
        PlayMode.RepeatAll=>"Pętla listy",PlayMode.Shuffle=>"Shuffle",_=>"Shuffle Repeat"
    };
    void ShowModes(){
        modes.Items.Clear();
        if(Audio.Head.Pattern){
            Audio.LoopPattern=!Audio.LoopPattern;Invalidate();return;
        }
        foreach(var mode in Enum.GetValues<PlayMode>()){
            modes.Items.Add(new ToolStripMenuItem(T(ModeName(mode)),null,(_,_)=>{Audio.Mode=mode;Invalidate();}){
                Checked=mode==Audio.Mode
            });
        }
        modes.Show(this,new Point((int)(ModeLeft*ScaleUI),(int)(202*ScaleUI)));
    }
}
