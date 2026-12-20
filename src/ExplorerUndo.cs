namespace VolcaDesk;

sealed partial class ExplorerWindow {
    // Kolejność służy wyłącznie odsłuchowi i importowi. Zmiana folderu nie zapisuje nic na dysku.
    readonly Dictionary<string,string[]> fileOrders=new(StringComparer.OrdinalIgnoreCase);
    internal sealed record RemovedFile(AudioEntry Entry,Action Restore);
    sealed record FileStep(string Folder,string[]? Order,string[] Paths,string Focus,Queue<RemovedFile>? Deleted=null);
    readonly List<FileStep> fileHistory=[];
    void RememberFiles(FileStep step){
        fileHistory.Add(step);
        if(fileHistory.Count>64)fileHistory.RemoveAt(0);
    }
    AudioEntry[] OrderedFiles(AudioEntry[] entries){
        if(!fileOrders.TryGetValue(Folder,out var order))return entries;
        var ranks=new Dictionary<string,int>(StringComparer.Ordinal);
        for(int i=0;i<order.Length;i++)ranks[order[i]]=i;
        return entries.OrderBy(f=>ranks.GetValueOrDefault(f.Path,int.MaxValue)).ToArray();
    }
    void SelectPaths(string[] paths,string? focus){
        var selected=paths.ToHashSet(StringComparer.Ordinal);
        marks.Set(Enumerable.Range(0,files.Length).Where(i=>selected.Contains(files[i].Path)),
            Array.FindIndex(files,f=>f.Path==focus));
    }
    void ShowFiles(){
        fileFirst=Math.Min(fileFirst,Limit(false));
        if(marks.Current>=0 && (marks.Current<fileFirst || marks.Current>=fileFirst+FileRows))
            ScrollList(false,marks.Current-FileRows/2);
        else Invalidate();
    }
    void ShiftFiles(int direction){
        if(listing || !Player.CanOrganize || DraggingFile || marks.Count==0)return;
        int[] rows=marks.Rows.ToArray();
        var swaps=ListSelection.ShiftPairs(rows,direction,files.Length);
        if(swaps.Length==0)return;
        RememberFiles(new(Folder,fileOrders.GetValueOrDefault(Folder),SelectedPaths,files[marks.Current].Path));
        // Nowa tablica unieważnia indeks pliku aktywnego w odtwarzaczu.
        files=files.ToArray();
        foreach(var (from,to) in swaps)(files[from],files[to])=(files[to],files[from]);
        fileOrders[Folder]=files.Select(f=>f.Path).ToArray();
        marks.Set(rows.Select(i=>i+direction),marks.Current+direction);
        ShowFiles();
    }
    internal void RememberDeleted(List<RemovedFile> deleted){
        if(deleted.Count==0)return;
        string[] paths=deleted.Select(d=>d.Entry.Path).ToArray();
        string focus=marks.Current>=0?files[marks.Current].Path:paths[0];
        RememberFiles(new(Folder,null,paths,focus,new(deleted)));
        var removed=paths.ToHashSet(StringComparer.Ordinal);
        files=files.Where(f=>!removed.Contains(f.Path)).ToArray();
        marks.Single(-1);
        ShowFiles();
    }
    void UndoFiles(){
        if(listing || !Player.CanOrganize || DraggingFile)return;
        int i=fileHistory.FindLastIndex(s=>StringComparer.OrdinalIgnoreCase.Equals(s.Folder,Folder));
        if(i<0)return;
        var step=fileHistory[i];
        if(step.Deleted is {} pending){
            int before=pending.Count;
            if(!Player.RestoreFiles(pending)){
                if(pending.Count<before)Browse(Folder);
                return;
            }
            fileHistory.RemoveAt(i);
            Browse(Folder,step.Focus,step.Paths);
            return;
        }
        fileHistory.RemoveAt(i);
        if(step.Order==null)fileOrders.Remove(Folder);
        else fileOrders[Folder]=step.Order;
        files=OrderedFiles(files.OrderBy(f=>f.Path,StringComparer.CurrentCultureIgnoreCase).ToArray());
        SelectPaths(step.Paths,step.Focus);
        ShowFiles();
    }
}
