using System.Text.Json;
namespace VolcaDesk;

sealed partial class Desk {
    const int RecentLimit=5;
    List<string>? recentLibraries;
    string? RecentFile=>Copies.Folder is {} dir?Path.Combine(dir,"recent.json"):null;
    internal IReadOnlyList<string> RecentLibraries=>recentLibraries??=ReadRecentLibraries();

    static bool LibraryPath(string? path)=>!string.IsNullOrWhiteSpace(path) &&
        path.EndsWith(".vlcspllib",StringComparison.OrdinalIgnoreCase) && !path.Contains('\0') &&
        Path.IsPathFullyQualified(path);

    // Starsze wersje zapamiętywały ścieżki pod kluczem zawartości, bez kolejności projektów.
    static IEnumerable<string> PreviousPaths(string folder){
        foreach(var file in new DirectoryInfo(folder).EnumerateFiles("*.txt")
            .Where(f=>f.Name.Length==68 && f.Name[..64].All(Uri.IsHexDigit) && f.Length<=65536)
            .OrderByDescending(f=>f.LastWriteTimeUtc)){
            string path;
            try{path=File.ReadAllText(file.FullName);}
            catch(Exception e) when(BankCopies.FileError(e)){continue;}
            if(LibraryPath(path))yield return path;
        }
    }

    List<string> ReadRecentLibraries(){
        if(RecentFile is not string file || !Directory.Exists(Copies.Folder))return [];
        try{
            IEnumerable<string> paths;
            if(File.Exists(file)){
                if(new FileInfo(file).Length>1024*1024)return [];
                paths=JsonSerializer.Deserialize<string[]>(File.ReadAllText(file))??[];
            }else paths=PreviousPaths(Copies.Folder);
            return paths.Where(LibraryPath).Distinct(StringComparer.OrdinalIgnoreCase).Take(RecentLimit).ToList();
        }catch(Exception e) when(BankCopies.FileError(e) || e is JsonException){return [];}
    }

    void SaveRecentLibraries(List<string> paths){
        recentLibraries=paths;
        if(RecentFile is not string file)return;
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            try{
                File.WriteAllText(tmp,JsonSerializer.Serialize(paths));
                File.Move(tmp,file,true);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }catch(Exception e) when(BankCopies.FileError(e)){Log("Nie udało się zapisać listy ostatnich bibliotek.");}
    }

    void RememberLibraryPath(string path){
        if(!LibraryPath(path))return;
        var list=RecentLibraries.Prepend(path).Distinct(StringComparer.OrdinalIgnoreCase).Take(RecentLimit).ToList();
        SaveRecentLibraries(list);
    }

    internal Task StartLibraries(IReadOnlyList<string> args){
        if(args.Count!=0){QueueLibrary(args);return Task.CompletedTask;}
        if(pending!=null || Disk!=null || !CanOpenLibrary || RecentLibraries.FirstOrDefault() is not string path)
            return Task.CompletedTask;
        return OpenBank(path,restore:true);
    }

    void PopulateRecent(ToolStripMenuItem menu){
        while(menu.DropDownItems.Count>0)menu.DropDownItems[0].Dispose();
        int index=0;
        foreach(var path in RecentLibraries){
            var file=Path.GetFileNameWithoutExtension(path);
            if(RecentLibraries.Count(p=>string.Equals(Path.GetFileNameWithoutExtension(p),file,StringComparison.OrdinalIgnoreCase))>1)
                file+="  ·  "+Path.GetFileName(Path.GetDirectoryName(path));
            if(file.Length>61)file=file[..37]+"…"+file[^23..];
            var item=new ToolStripMenuItem($"&{++index}   {file.Replace("&","&&")}",null,(_,_)=>_=OpenBank(path)){
                ToolTipText=path,Checked=string.Equals(workingPath,path,StringComparison.OrdinalIgnoreCase)
            };
            menu.DropDownItems.Add(item);
        }
        menu.Enabled=index>0 && CanOpenLibrary;
        if(index==0)return;
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(T("Wyczyść listę"),null,(_,_)=>SaveRecentLibraries([]));
    }
}
