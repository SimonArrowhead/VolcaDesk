namespace VolcaDesk;

sealed partial class Desk {
    internal readonly DeviceChanges Changes=new();
    internal bool Sending {get;private set;}
    // Brak wskazanego zakresu oznacza wspólny przycisk Biblioteki.
    internal bool CanSend(bool? patterns=null)=>CanOrganize && !RestartPending && pending is {OverLimit:false} &&
        (patterns is bool p?(p?Changes.Patterns:Changes.Samples).Contains(true):Changes.Any);
    internal void RefreshChanges(){
        if(pending!=null)Changes.Compare(pending);
        Workspace.Samples.Invalidate();Workspace.Patterns.Invalidate();Workspace.Editor.Invalidate();Workspace.Wave.Invalidate();Invalidate();
    }
    string UploadSummary(Upload job){
        string scope=job.Patterns?T("Patterny"):T("Sloty sampli");
        string text=$"{scope} {T("do zapisu")} ({job.Count})\n{job.Selection}\n\n";
        if(job.Removals>0)text+=$"{T("Pozycje do wyczyszczenia w pamięci Volki")} ({job.Removals})\n{job.Removed}\n\n";
        return text;
    }
    Upload[] ConfirmUpload(Library bank,bool? scope){
        Upload? Plan(bool patterns)=> (scope==null || scope==patterns) && CanSend(patterns)
            ?new Upload(bank,patterns,Changes.Indices(patterns)):null;
        var samples=Plan(false);
        var patterns=Plan(true);
        if((samples??patterns) is not {} job)return [];
        bool choose=samples!=null && patterns!=null;
        var confirm=new TaskDialogButton(T(choose?"Wyślij sample":"Wyślij do Volki"));
        var sendPatterns=new TaskDialogButton(T("Wyślij patterny"));
        var sendAll=new TaskDialogButton(T("Wyślij wszystko"));
        var cancel=new TaskDialogButton(T("Anuluj"));
        string text=UploadSummary(job);
        if(choose)text+=UploadSummary(patterns!);
        if(Changes.Local && samples!=null)text+=T("Lokalna biblioteka może zastąpić istniejące nagrania pod wskazanymi numerami. Pozostałe sloty zostaną zachowane.")+"\n";
        if(choose)text+=T("„Wyślij wszystko” zapisze tylko wymienione zmiany. Najpierw sample, potem patterny.")+"\n\n";
        else if(job.Patterns && Changes.Samples.Contains(true))text+=T("Sample mają niewysłane zmiany. Patterny mogą zabrzmieć inaczej.")+"\n";
        else if(!job.Patterns && Changes.Patterns.Contains(true))text+=T("Patterny mają niewysłane zmiany. Wyślij je osobno, aby zaktualizować przypisania.")+"\n";
        text+=T("Zapis zmieni pamięć instrumentu. Zatrzymaj sekwencer i nie odłączaj USB ani zasilania. Esc zatrzyma wysyłkę po bieżącej pozycji.");
        var page=new TaskDialogPage{
            Caption="VolcaDesk",Heading=T(choose?"Co zapisać w Volce?":job.Patterns?"Zapisać patterny w Volce?":"Zapisać sample w Volce?"),
            Text=text,Icon=TaskDialogIcon.Warning,Buttons={confirm,cancel},DefaultButton=cancel,AllowCancel=true
        };
        if(choose){
            page.Buttons.Insert(1,sendPatterns);
            page.Buttons.Insert(2,sendAll);
        }
        var answer=ShowPrompt(page);
        if(answer==confirm)return [job];
        if(samples!=null && patterns!=null){
            if(answer==sendPatterns)return [patterns];
            if(answer==sendAll)return [samples,patterns];
        }
        return [];
    }
    internal async Task SendChanges(bool? scope=null){
        if(!CanSend(scope))return;
        var bank=pending!;
        var jobs=ConfirmUpload(bank,scope);
        if(jobs.Length==0 || bank!=pending || jobs.Any(job=>!CanSend(job.Patterns)))return;
        using var cts=new CancellationTokenSource();
        var token=cts.Token;
        CancelOpen();StopAudio();preview=false;error=false;Sending=true;active=cts;
        RefreshChanges();
        UpdateInfo(new(0,"SPRAWDZAM","Sprawdzam połączenie z Volką…",bank.Used,bank.Size));
        bool acquired=false;
        Exception? failure=null;
        try{
            await midiGate.WaitAsync(token);
            acquired=true;
            if(OpenPort==null){
                var view=await Inspect(false,token);
                if(view!=null && (view.Multiple || view.Device?.Volca!=true))throw new IOException("Podłącz jedną Volkę przez USB.");
            }
            if(!session.IsOpen && OldWorkerRunning())throw new PortBusyException();
            var progress=new Progress<Report>(r=>{if(active==cts && !token.IsCancellationRequested)UpdateInfo(r);});
            var trace=new Progress<string>(s=>{if(!IsDisposed)Log(s);});
            await Task.Run(()=>session.Send(jobs,Changes,()=>OpenPort?.Invoke(token)??new Receiver(token,trace),
                ((IProgress<Report>)progress).Report,token),token);
        }catch(Exception e){failure=e;}
        finally{
            if(acquired)midiGate.Release();
            active=null;Sending=false;
        }
        if(IsDisposed || Disposing)return;
        foreach(var job in jobs){
            Changes.Accept(job);
            if(job.Patterns)continue;
            if(job.Verified.Count==job.Count && job.Memory!=null)deviceCapacity=job.Memory;
            else if(job.Unconfirmed!=null || job.Verified.Count!=0)deviceCapacity=null;
        }
        RefreshChanges();
        int verified=jobs.Sum(job=>job.Verified.Count),total=jobs.Sum(job=>job.Count);
        string result=$"{T("Potwierdzono")} {verified} {T("z")} {total}.";
        if(failure==null){
            string ok=jobs.Length>1?"WYSŁANO ZMIANY":jobs[0].Patterns?"WYSŁANO PATTERNY":"WYSŁANO SAMPLE";
            Log(ok+"   "+result);UpdateInfo(new(216,ok,result,bank.Used,bank.Size));
        }else{
            bool cancelled=failure is OperationCanceledException;
            var interrupted=jobs.FirstOrDefault(job=>job.Unconfirmed!=null);
            string detail=interrupted?.Unconfirmed is int i?$"{interrupted.Item(i)} {T("bez potwierdzenia.")} ":"";
            string title=cancelled?"PRZERWANO":"BŁĄD WYSYŁKI";
            error=!cancelled;
            UpdateInfo(new(216*verified/total,title,detail+result,bank.Used,bank.Size));
            Log(title+"   "+detail+result+"   "+failure.Message);
            if(!cancelled)AudioNotice("Nie zakończono wysyłki",detail+failure.Message+"\n"+result+
                "\n"+T("Zachowano bibliotekę w pamięci komputera. Volca mogła już zapisać część zmian."));
        }
    }
}

sealed partial class SampleWindow {
    const int SendId=202;
    Rectangle SendButton=>new(W-186,H-29,164,22);
    // Odstęp nad i pod przyciskiem po 4 px wewnątrz ramki okna.
    protected override int PanelBottom=>SendButton.Top-4;
    bool ReadyToSend=>Workspace.Main.CanSend();
    int SendAction(int x,int y)=>SendButton.Contains(x,y) && ReadyToSend?SendId:0;
    void DrawSendButton(){
        var r=SendButton;
        bool enabled=ReadyToSend,pressed=down==SendId && hover==SendId;
        Button(SendId,r.X,r.Y,r.Width,r.Height);
        int color=0x747478;
        if(enabled){
            var (top,bottom,text)=Theme switch{
                Appearance.Winamp=>(0x254532,0x0b2015,phosphor),
                Appearance.Studio=>(0x336889,0x203f56,white),
                _=>(0xc62d37,0x911824,white)
            };
            Gradient(r.X+2,r.Y+2,r.Width-4,r.Height-4,pressed?bottom:top,pressed?top:bottom);
            if(hover==SendId)Rim(r.X+2,r.Y+2,r.Width-4,r.Height-4,text,text);
            color=text;
        }
        int shift=pressed?1:0;
        int x=r.X+16+shift,y=r.Y+5+shift;
        for(int i=0;i<5;i++)Box(x-i,y+i,2*i+1,1,color);
        Box(x-1,y+5,3,4,color);
        Box(x-6,y+8,2,4,color);Box(x+5,y+8,2,4,color);Box(x-6,y+10,13,2,color);
        Label(T("Wyślij do Volki"),r.X+21+shift,r.Y+shift,r.Width-26,r.Height,12,color,true,false,1);
    }
}
