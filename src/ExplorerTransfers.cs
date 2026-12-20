namespace VolcaDesk;

sealed partial class ExplorerWindow {
    string? dropFolder;
    int dropNode=-1;
    string? TargetFolder(DragEventArgs e,out int node){
        node=-1;
        if(RolledUp || listing || Folder=="" || !Player.CanOrganize ||
            (e.AllowedEffect&DragDropEffects.Copy)==0 || Workspace.Samples.DraggedSlots.Length==0)return null;
        var point=PointToClient(new(e.X,e.Y));
        int x=(int)(point.X/ScaleUI),y=(int)(point.Y/ScaleUI);
        if(!ClientRectangle.Contains(point) || y<30 || y>=H-35)return null;
        if(x>=RightPane || y<76)return Folder;
        int id=HitBody(x,y);
        if(id<TreeBase || id>=FileBase)return null;
        node=id-TreeBase;
        return nodes[node].Path;
    }
    void DrawDropTarget(){
        if(dropFolder==null)return;
        int c=IsWinamp?gold:ListColors.Number;
        if(dropNode>=0)Rim(16,TopRow+(dropNode-treeFirst)*Line,Split-35,Line,c,c);
        else Rim(RightPane,76,W-RightPane-13,H-113,c,c);
    }
    protected override void OnDragEnter(DragEventArgs e)=>OnDragOver(e);
    protected override void OnDragOver(DragEventArgs e){
        var folder=TargetFolder(e,out int node);
        e.Effect=folder==null?DragDropEffects.None:DragDropEffects.Copy;
        if(dropFolder!=folder || dropNode!=node){dropFolder=folder;dropNode=node;Invalidate();}
    }
    protected override void OnDragLeave(EventArgs e){dropFolder=null;dropNode=-1;Invalidate();}
    protected override void OnDragDrop(DragEventArgs e){
        var folder=TargetFolder(e,out _);
        OnDragLeave(EventArgs.Empty);
        if(folder!=null)_=Player.ExportSlots(Workspace.Samples.DraggedSlots,folder);
    }
}

sealed partial class Desk {
    internal async Task ExportSlots(int[] indices,string folder){
        if(!CanOrganize || pending is not {} bank || indices.Length==0)return;
        var explorer=Workspace.Explorer;
        WritingAudio=true;explorer.Invalidate();
        int done=0;
        try{
            await Task.Run(()=>{
                foreach(int i in indices){
                    var slot=bank.Slots[i];
                    if(slot.Pcm.Length==0)continue;
                    var invalid=Path.GetInvalidFileNameChars();
                    string name=new string(slot.Name.Select(c=>invalid.Contains(c)?'_':c).ToArray()).Trim().TrimEnd('.');
                    string stem=Path.Combine(folder,name==""?$"SMP-{i:000}":$"{i:000} - {name}");
                    string path=stem+".wav";
                    for(int n=2;File.Exists(path) || Directory.Exists(path);n++)path=$"{stem} ({n}).wav";
                    SampleEdit.Export(path,DiskClip.RenderSlot(slot,false).Pcm,1,Slot.SampleRate);
                    done++;
                }
            });
            Log($"{T("Zapisano pliki WAV")}  {done}");
        }catch(Exception e){
            AudioNotice("Nie zapisano WAV",$"{T("Zapisano pliki WAV")}  {done}/{indices.Length}\n{e.Message}");
        }finally{
            WritingAudio=false;
            if(!IsDisposed){
                if(explorer.Folder==folder)explorer.Browse(folder);
                explorer.Invalidate();Invalidate();
            }
        }
    }

    // Osobna operacja dyskowa. Usuwanie slotów nigdy tu nie trafia.
    internal Func<string,Action> RecycleFile=RecycleBin.Delete;

    internal bool RestoreFiles(Queue<ExplorerWindow.RemovedFile> pending){
        if(!CanOrganize)return false;
        // Sprawdź całą grupę przed pierwszym przeniesieniem. Przy błędzie zachowaj resztę do ponowienia.
        foreach(var file in pending){
            if(!Path.Exists(file.Entry.Path))continue;
            AudioNotice("Nie można przywrócić plików",T("Nazwa jest zajęta. Zmień ją i ponownie naciśnij Ctrl+Z.")+"\n"+file.Entry.Path);
            return false;
        }
        WritingAudio=true;
        try{
            while(pending.TryPeek(out var file)){
                file.Restore();
                pending.Dequeue();
            }
            return true;
        }catch(Exception e){
            AudioNotice("Nie można przywrócić plików",T("Sprawdź Kosz i spróbuj ponownie.")+"\n"+
                pending.Peek().Entry.Path+"\n"+e.Message);
            return false;
        }finally{WritingAudio=false;}
    }

    internal void DeleteFiles(ExplorerWindow.AudioEntry[] files){
        if(!CanOrganize || files.Length==0 || Audio.Scrubbing)return;
        var explorer=Workspace.Explorer;
        var recycle=new TaskDialogButton(T("Przenieś do Kosza"));
        var cancel=new TaskDialogButton(T("Anuluj"));
        bool dirty=Clip is {Dirty:true} clip && files.Any(f=>f.Path.Equals(clip.FilePath,StringComparison.OrdinalIgnoreCase));
        string names=string.Join("\n",files.Take(8).Select(f=>Path.GetFileName(f.Path)));
        if(files.Length>8)names+=$"\n… +{files.Length-8}";
        if(ShowPrompt(new TaskDialogPage{
            Caption="VolcaDesk",Heading=$"{T("Usunąć pliki z dysku?")}  ({files.Length})",
            Text=explorer.Folder+"\n\n"+names+"\n\n"+
                (dirty?T("Utracisz niezapisane zmiany wybranego nagrania.")+"\n":"")+
                T("Biblioteka pozostanie bez zmian. Ctrl+Z przywraca pliki z Kosza w tej sesji."),
            Buttons={recycle,cancel},DefaultButton=cancel,AllowCancel=true,Icon=TaskDialogIcon.Warning
        })!=recycle || !CanOrganize)return;
        CancelOpen();
        WritingAudio=true;
        var deleted=new List<ExplorerWindow.RemovedFile>();
        try{
            void CheckFile(ExplorerWindow.AudioEntry entry){
                var info=new FileInfo(entry.Path);
                Library.Check(info.Exists && info.Length==entry.Bytes && info.LastWriteTimeUtc==entry.Modified,
                    T("Plik zmienił się na dysku. Odśwież listę.")+" "+info.Name);
            }
            foreach(var entry in files)CheckFile(entry);
            foreach(var entry in files){
                CheckFile(entry);
                deleted.Add(new(entry,RecycleFile(entry.Path)));
                if(Clip!=null && entry.Path.Equals(Clip.FilePath,StringComparison.OrdinalIgnoreCase)){
                    if(Disk!=null){UseBank();preview=false;Workspace.Wave.Invalidate();}
                    Clip=null;
                }
            }
        }catch(Exception e){
            AudioNotice("Nie usunięto wszystkich plików",$"{deleted.Count}/{files.Length}\n{e.Message}");
        }finally{
            WritingAudio=false;
            explorer.RememberDeleted(deleted);
            if(deleted.Count!=files.Length)explorer.Browse(explorer.Folder);
            Invalidate();
        }
    }
}
