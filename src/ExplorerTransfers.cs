using Microsoft.VisualBasic.FileIO;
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
    internal Action<string> RecycleFile=path=>FileSystem.DeleteFile(path,UIOption.OnlyErrorDialogs,
        RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);

    internal void DeleteFiles(ExplorerWindow.AudioEntry[] files){
        if(!CanOrganize || files.Length==0)return;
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
                T("Biblioteka pozostanie bez zmian. Jeśli Kosz jest niedostępny, usunięcie może być trwałe."),
            Buttons={recycle,cancel},DefaultButton=cancel,AllowCancel=true,Icon=TaskDialogIcon.Warning
        })!=recycle)return;
        CancelOpen();
        WritingAudio=true;
        int done=0;
        try{
            foreach(var entry in files){
                var info=new FileInfo(entry.Path);
                Library.Check(info.Exists && info.Length==entry.Bytes && info.LastWriteTimeUtc==entry.Modified,
                    T("Plik zmienił się na dysku. Odśwież listę.")+" "+info.Name);
                RecycleFile(entry.Path);
                if(Clip!=null && entry.Path.Equals(Clip.FilePath,StringComparison.OrdinalIgnoreCase)){
                    if(Disk!=null){UseBank();preview=false;Workspace.Wave.Invalidate();}
                    Clip=null;
                }
                done++;
            }
        }catch(Exception e){
            AudioNotice("Nie usunięto wszystkich plików",$"{done}/{files.Length}\n{e.Message}");
        }finally{
            WritingAudio=false;
            explorer.Browse(explorer.Folder);Invalidate();
        }
    }
}
