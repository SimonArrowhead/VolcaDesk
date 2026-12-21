using Microsoft.VisualBasic.ApplicationServices;
namespace VolcaDesk;

// Windows przekazuje wybrany plik jako jeden argument, także gdy ścieżka zawiera spacje.
sealed class DeskApplication:WindowsFormsApplicationBase {
    readonly Func<Desk> create;
    internal DeskApplication(Func<Desk> create){
        this.create=create;
        IsSingleInstance=true;
    }
    protected override void OnCreateMainForm(){
        var desk=create();
        MainForm=desk;
        desk.Shown+=async (_,_)=>await desk.StartLibraries(CommandLineArgs);
    }
    protected override void OnStartupNextInstance(StartupNextInstanceEventArgs e){
        e.BringToForeground=true;
        base.OnStartupNextInstance(e);
        if(MainForm is Desk desk)desk.QueueLibrary(e.CommandLine);
    }
}

sealed partial class Desk {
    internal Func<OpenFileDialog,DialogResult> PickLibrary;
    internal bool CanOpenLibrary=>CanOrganize && !Audio.Scrubbing && !comparing;
    readonly Queue<string> requestedLibraries=new();
    bool checkingRequests;
    internal void QueueLibrary(IReadOnlyList<string> args){
        if(args.Count!=1 || !args[0].EndsWith(".vlcspllib",StringComparison.OrdinalIgnoreCase) ||
            IsDisposed || Disposing || !timer.Enabled)return;
        try{requestedLibraries.Enqueue(Path.GetFullPath(args[0]));}
        catch(Exception e) when(BankCopies.FileError(e)){return;}
        if(!checkingRequests)BeginInvoke(OpenRequestedLibraries);
    }
    async void OpenRequestedLibraries(){
        if(checkingRequests)return;
        checkingRequests=true;
        try{
            while(requestedLibraries.Count!=0 && !IsDisposed && !Disposing && timer.Enabled){
                // Dwuklik w trakcie pobierania lub przy otwartym monicie poczeka na zakończenie operacji.
                if(!Enabled || !CanOpenLibrary || Application.OpenForms.Cast<Form>().Any(f=>f.Modal)){
                    await Task.Delay(150);
                    continue;
                }
                if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                Activate();Workspace.QueueGroupRestore();
                await OpenBank(requestedLibraries.Dequeue());
            }
        }finally{checkingRequests=false;}
    }
    bool openingLibrary;
    void CancelLibraryRead(){
        if(!openingLibrary)return;
        importCancel?.Cancel();
        importCancel=null;openingLibrary=false;ImportProgress="";
    }
    bool ConfirmLibrary(string path){
        bool dirty=Unsaved;
        var open=new PromptButton(T(dirty?"Otwórz bez zapisu":"Otwórz"));
        var save=new PromptButton(T("Zapisz i otwórz"));
        var cancel=new PromptButton(T("Anuluj"));
        var page=new PromptPage{
            Heading=T("Otworzyć bibliotekę?"),
            Text=path+"\n\n"+T(pending==null?"Plik zostanie otwarty na komputerze. Volca pozostanie bez zmian.":
                "Plik zastąpi bieżącą bibliotekę w programie. Volca pozostanie bez zmian."),
            Notice=dirty?T("Bieżąca biblioteka ma niezapisane zmiany. Otwarcie bez zapisu je usunie."):"",
            DefaultButton=cancel,Primary=dirty?save:open
        };
        if(dirty)page.Buttons.Add(save);
        page.Buttons.Add(open);page.Buttons.Add(cancel);
        var choice=ShowPrompt(page);
        return choice==open || (choice==save && SaveBank());
    }
    internal async Task OpenBank(string? path=null,bool restore=false){
        if(!CanOpenLibrary)return;
        if(path==null){
            using var dialog=new OpenFileDialog{
                Title=T("Otwórz bibliotekę"),Filter="KORG volca sample 2 (*.vlcspllib)|*.vlcspllib",
                DefaultExt="vlcspllib",CheckFileExists=true,RestoreDirectory=true,
                InitialDirectory=Path.GetDirectoryName(workingPath)??Workspace.Explorer.Folder
            };
            if(PickLibrary(dialog)!=DialogResult.OK)return;
            path=dialog.FileName;
        }
        var previous=pending;
        if(restore && (previous!=null || Disk!=null))return;
        if(!CanOpenLibrary || (!restore && !ConfirmLibrary(path)) || !CanOpenLibrary || pending!=previous)return;
        CancelOpen();
        using var cts=importCancel=new();
        openingLibrary=true;
        ImportProgress=T("Otwieram bibliotekę…")+"   •   Esc";
        Workspace.Explorer.Invalidate();Workspace.Samples.Invalidate();
        try{
            Library bank;
            try{
                bank=await Task.Run(()=>Library.OpenFile(path),cts.Token).WaitAsync(TimeSpan.FromSeconds(15),cts.Token);
            }catch(OperationCanceledException) when(cts.IsCancellationRequested){return;}
            catch(Exception e) when(BankCopies.FileError(e) || e is TimeoutException){
                if(restore){
                    if(!cts.IsCancellationRequested)Log(T("Nie otwarto ostatniej biblioteki.")+" "+Path.GetFileName(path));
                    return;
                }
                if(!cts.IsCancellationRequested)AudioNotice("Nie otwarto biblioteki",Path.GetFileName(path)+"\n\n"+
                    T(e is TimeoutException?"Dysk nie odpowiedział na czas.":"Sprawdź, czy plik jest dostępny i zawiera pełną bibliotekę volca sample 2."));
                return;
            }
            if(cts.IsCancellationRequested || IsDisposed || Disposing || !timer.Enabled || pending!=previous)return;
            StopAudio();UseBank();
            pending=bank;
            Audio.SetBank(bank);
            Workspace.SetBank(bank,fromFile:true);
            RememberCopy(bank,path);
            preview=error=false;
            UpdateInfo(new(216,"OTWARTO",Path.GetFileName(path),bank.Used,bank.Size));
            CheckWorkerRelease(openingFile:true);
            if(!restore)Workspace.Samples.Reveal();
        }finally{
            if(importCancel==cts){
                importCancel=null;openingLibrary=false;ImportProgress="";
                if(!IsDisposed){
                    Workspace.Explorer.Invalidate();Workspace.Samples.Invalidate();
                    Workspace.Patterns.Invalidate();Workspace.Wave.Invalidate();Workspace.Editor.Invalidate();Invalidate();
                }
            }
        }
    }
}
