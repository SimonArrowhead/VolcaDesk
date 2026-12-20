namespace VolcaDesk;

sealed partial class ExplorerWindow:DeckWindow {
    const int Choose=1,UpFolder=2,Collapse=3,AddFile=4,Reload=5,TreeBase=10,FileBase=1000000;
    const int TopRow=80,Line=21;
    record Node(string Path,int Depth,string Name);
    Node[] nodes=[];
    static bool LibraryPath(string path)=>path.EndsWith(".vlcspllib",StringComparison.OrdinalIgnoreCase);
    internal readonly record struct AudioEntry(string Path,long Bytes,DateTime Modified){
        internal bool IsLibrary=>LibraryPath(Path);
    }
    bool LibrarySelected=>marks.Count==1 && files[marks.Current].IsLibrary;
    AudioEntry[] files=[];
    int treeFirst,fileFirst,request;
    bool listing,closedBranch,playOnClick,scrollTree;
    string? failure,reading;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string? Reading {get=>reading;set{
        reading=value;
        if(value!=null && Index>=0)marks.Single(Index);
        Invalidate();
    }}
    internal string Folder {get;private set;}="";
    internal bool TreeHidden;
    internal const int DefaultTreeWidth=157;
    internal int TreeWidth=DefaultTreeWidth;
    int dividerStart,dividerOffset;
    bool dividing;
    internal bool DraggingFile {get;private set;}
    internal IReadOnlyList<AudioEntry> Files=>files;
    Desk Player=>Workspace.Main;
    // Rozmiar liter zależy od DPI. Nawet przy minimalnej szerokości muszą zmieścić się oba panele.
    protected override float ScaleFor(int width,int height)=>Math.Min(DeviceDpi/96f,MinimumSize.Width/260f);
    int FitTree(int value)=>Math.Clamp(value,100,Math.Max(100,W-155));
    int Split=>TreeHidden?13:FitTree(TreeWidth);
    int RightPane=>Split+20;
    int Rows=>Math.Max(1,(H-TopRow-41)/Line);
    int HeightRows=>Line*Rows;
    const int ColumnsWidth=245;
    bool CompactFiles=>W-RightPane<ColumnsWidth;
    int FileLine=>CompactFiles?37:Line;
    int FileRows=>Math.Max(1,(H-TopRow-41)/FileLine);
    int FileHeight=>FileLine*FileRows;
    int Limit(bool tree)=>Math.Max(0,tree?nodes.Length-Rows:files.Length-FileRows);
    (AudioEntry[]? Files,string? Path,int Index) selectedFile;
    int Index {
        get{
            string? path=Reading??Player.Clip?.FilePath;
            if(path==null)return -1;
            if(selectedFile.Files!=files || selectedFile.Path!=path)
                selectedFile=(files,path,Array.FindIndex(files,s=>string.Equals(s.Path,path,StringComparison.OrdinalIgnoreCase)));
            return selectedFile.Index;
        }
    }
    internal int ActiveNumber=>Index is >=0 and <999?Index+1:0;
    internal ExplorerWindow():base("EKSPLORATOR",132,464,432){AllowDrop=true;}
    internal static string Music=>Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
    internal void RefreshLibrary(string path){
        if(!listing && string.Equals(Path.GetDirectoryName(path),Folder,StringComparison.OrdinalIgnoreCase))Browse(Folder);
    }
    internal async void Browse(string folder,string? selectPath=null,string[]? restore=null){
        int current=++request;
        listing=true;failure=null;Invalidate();
        try{
            var result=await Task.Run(()=>{
                var dir=new DirectoryInfo(folder);
                var branch=new Stack<DirectoryInfo>();
                for(var d=dir;d!=null;d=d.Parent)branch.Push(d);
                var tree=new List<Node>();
                int depth=0;
                foreach(var drive in Directory.GetLogicalDrives().Order(StringComparer.OrdinalIgnoreCase)){
                    if(!drive.Equals(dir.Root.FullName,StringComparison.OrdinalIgnoreCase))tree.Add(new(drive,0,drive));
                }
                foreach(var part in branch)tree.Add(new(part.FullName,depth++,part.Name));
                var options=new EnumerationOptions{AttributesToSkip=FileAttributes.Hidden|FileAttributes.System,IgnoreInaccessible=false};
                foreach(var child in dir.EnumerateDirectories("*",options).OrderBy(d=>d.Name,StringComparer.CurrentCultureIgnoreCase))
                    tree.Add(new(child.FullName,depth,child.Name));
                // Rozmiar oryginału z listingu katalogu. Rysowanie i przewijanie nie czytają dysku.
                var list=dir.EnumerateFiles("*",options).Where(f=>DiskClip.Supports(f.Name) || LibraryPath(f.Name))
                    .Select(f=>new AudioEntry(f.FullName,f.Length,f.LastWriteTimeUtc))
                    .OrderBy(f=>f.Path,StringComparer.CurrentCultureIgnoreCase).ToArray();
                return (dir.FullName,Tree:tree.ToArray(),List:list);
            });
            if(current!=request || IsDisposed)return;
            string? lead=marks.Current>=0?files[marks.Current].Path:null;
            var prior=Folder==result.FullName?SelectedPaths:null;
            Folder=result.FullName;files=OrderedFiles(result.List);nodes=result.Tree;closedBranch=false;
            if(restore!=null)SelectPaths(restore,selectPath);
            else if(selectPath!=null)marks.Single(Array.FindIndex(files,f=>f.Path.Equals(selectPath,StringComparison.OrdinalIgnoreCase)));
            else if(prior!=null)SelectPaths(prior,lead);
            else marks.Single(Index);
            treeFirst=Math.Max(0,Array.FindIndex(nodes,n=>n.Path==Folder)-Rows/2);
            fileFirst=Math.Max(0,marks.Current-FileRows/2);
        }catch(Exception e) when(BankCopies.FileError(e)){
            if(current!=request || IsDisposed)return;
            failure="Folder niedostępny. Wybierz inny.";
            if(Folder=="" && folder!=Music && Music!="")Browse(Music);
        }finally{if(current==request && !IsDisposed){listing=false;Invalidate();}}
    }
    void ScrollList(bool tree,int first){
        first=Math.Clamp(first,0,Limit(tree));
        if(tree)treeFirst=first;else fileFirst=first;
        Invalidate();
    }
    void Open(int index,bool play,bool activate=true){
        if(index<0 || index>=files.Length || listing || !Player.CanOrganize)return;
        if(index<fileFirst || index>=fileFirst+FileRows)ScrollList(false,index-FileRows/2);
        if(files[index].IsLibrary){
            marks.Single(index);Invalidate();
            if(activate)_=Player.OpenBank(files[index].Path);
            return;
        }
        _=Player.OpenAudioFile(files[index].Path,play);
    }
    internal void NextFile(int delta,bool play){
        int i=Index<0?0:Index+delta,step=Index<0 || delta>=0?1:-1;
        while(i>=0 && i<files.Length && files[i].IsLibrary)i+=step;
        if(i>=0 && i<files.Length)Open(i,play);
    }
    void StepFile(int delta)=>Open(marks.Current<0?0:Math.Clamp(marks.Current+delta,0,Math.Max(0,files.Length-1)),false,false);
    void ParentFolder(){
        if(Folder!="" && Directory.GetParent(Folder) is {} parent)Browse(parent.FullName);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        switch(key){
            case Keys.Back:ParentFolder();return true;
            case Keys.Enter:Open(marks.Current,true);return true;
            case Keys.Control|Keys.Up:ShiftFiles(-1);return true;
            case Keys.Control|Keys.Down:ShiftFiles(1);return true;
            case Keys.Control|Keys.Z:UndoFiles();return true;
            case Keys.Control|Keys.A:
                if(!listing)marks.Set(Enumerable.Range(0,files.Length).Where(i=>!files[i].IsLibrary),marks.Current);
                Invalidate();return true;
            case Keys.Delete:if(!listing && marks.Count>0 && !LibrarySelected)Player.DeleteFiles(marks.Rows.Select(i=>files[i]).ToArray());return true;
            case Keys.Shift|Keys.Up:MarkFile(marks.Current-1,Keys.Shift);return true;
            case Keys.Shift|Keys.Down:MarkFile(marks.Current+1,Keys.Shift);return true;
            case Keys.Shift|Keys.Home:MarkFile(0,Keys.Shift);return true;
            case Keys.Shift|Keys.End:MarkFile(files.Length-1,Keys.Shift);return true;
            case Keys.Up:StepFile(-1);return true;
            case Keys.Down:StepFile(1);return true;
            case Keys.Home:Open(0,false,false);return true;
            case Keys.End:Open(files.Length-1,false,false);return true;
            case Keys.Insert:RunAction(AddFile);return true;
            case Keys.Control|Keys.O:RunAction(Choose);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void RunAction(int id){
        switch(id){
            case Choose:
                using(var dialog=new FolderBrowserDialog{Description=T("Wybierz folder"),UseDescriptionForTitle=true,
                    InitialDirectory=Folder,ShowNewFolderButton=false}){
                    if(dialog.ShowDialog(this)==DialogResult.OK)Browse(dialog.SelectedPath);
                }
                break;
            case UpFolder:ParentFolder();break;
            case Collapse:TreeHidden=!TreeHidden;Invalidate();break;
            case Reload:Browse(Folder==""?Music:Folder);break;
            case AddFile:
                if(LibrarySelected)Open(marks.Current,false);
                else if(marks.Count>0 && Reading==null && !listing)_=Player.ImportSounds(SelectedPaths);
                break;
            case >=FileBase:
                var keys=SelectionKeys();
                if(keys!=Keys.None)MarkFile(id-FileBase,keys);
                else Open(id-FileBase,playOnClick);
                break;
            case >=TreeBase:
                if(id-TreeBase>=nodes.Length)break;
                var node=nodes[id-TreeBase];
                if(node.Path==Folder){closedBranch=!closedBranch;Invalidate();}
                else Browse(node.Path);
                break;
        }
    }
    int SelectedNode=>Array.FindIndex(nodes,n=>n.Path==Folder);
    protected override int HitBody(int x,int y){
        if(y>=33 && y<56){
            if(x>=13 && x<91)return Choose;
            if(x>=94 && x<122)return UpFolder;
            if(x>=W-43 && x<W-14)return Reload;
        }
        if(y>=H-32 && y<H-9 && x>=W-155 && x<W-22)return AddFile;
        if(x>=Split && x<RightPane && y>=60 && y<H-37)return Collapse;
        bool tree=x<Split;
        if(y<TopRow || y>=TopRow+(tree?HeightRows:FileHeight) || x<16 || x>=W-16 || listing)return 0;
        if(x>=(tree?Split-18:W-40))return Limit(tree)>0?ScrollId:0;
        int i=(y-TopRow)/(tree?Line:FileLine)+(tree?treeFirst:fileFirst);
        if(tree)return i<nodes.Length && (!closedBranch || i<=SelectedNode)?TreeBase+i:0;
        return i<files.Length?FileBase+i:0;
    }
    double ScrollAt(int y)=>(y-TopRow-10)*(double)Limit(scrollTree)/((scrollTree?HeightRows:FileHeight)-20);
    protected override void StartScroll(int y){
        double pos=ScrollAt(y);
        BeginAdjustment(pos,FineAdjustment()?(scrollTree?treeFirst:fileFirst):pos);
        DragScroll(y);
    }
    protected override void DragScroll(int y)=>ScrollList(scrollTree,(int)Math.Round(AdjustTo(ScrollAt(y))));
    protected override void OnMouseWheel(MouseEventArgs e){
        bool tree=e.X/ScaleUI<Split;
        ScrollList(tree,(tree?treeFirst:fileFirst)-(FineAdjustment()?1:3)*Math.Sign(e.Delta));
    }
    protected override void OnMouseDown(MouseEventArgs e){
        scrollTree=e.X/ScaleUI<Split;
        base.OnMouseDown(e);
        playOnClick=e.Clicks==2;
        if(down==Collapse){
            dividerStart=e.X;
            dividerOffset=(int)(e.X/ScaleUI)-Split;
            dividing=false;
        }
        if(down>=FileBase)MarkDrag(e.Location);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Left && down==Collapse && dividing)down=0;
        base.OnMouseUp(e);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(down==Collapse && !TreeHidden){
            Cursor=Cursors.SizeWE;
            if(!dividing && Math.Abs(e.X-dividerStart)<SystemInformation.DragSize.Width/2)return;
            dividing=true;
            TreeWidth=FitTree((int)(e.X/ScaleUI)-dividerOffset);
            Invalidate();
            return;
        }
        base.OnMouseMove(e);
        if(down==0 && hover==Collapse && !TreeHidden)Cursor=Cursors.SizeWE;
        int i=down-FileBase;
        if(i<0 || i>=files.Length || listing || files[i].IsLibrary || !StartDrag(e))return;
        DraggingFile=true;
        try{
            var data=new DataObject();
            if(!marks.Contains(i))MarkFile(i,Keys.None);
            data.SetData(DataFormats.FileDrop,SelectedPaths);
            DoDragDrop(data,DragDropEffects.Copy);
        }finally{DraggingFile=false;}
    }
    void Key(int id,string text,int x,int y,int w,bool enabled=true){
        Button(id,x,y,w,23);
        Label(T(text),x,y,w,23,12,enabled?ink:0x797979,true,false,1);
    }
    protected override void DrawBody(){
        Key(Choose,"Folder…",13,33,78);
        Key(UpFolder,"↑",94,33,28);
        Key(Reload,"↻",W-43,33,29);
        Panel(125,33,W-171,23,ListColors.Background);
        string label=Folder;
        int length=Math.Max(10,(W-190)/7);
        if(label.Length>length)label="…"+label[^(length-1)..];
        Label(label,130,33,W-182,23,12,ListColors.Text,false,true);
        treeFirst=Math.Min(treeFirst,Limit(true));fileFirst=Math.Min(fileFirst,Limit(false));
        int selected=SelectedNode;
        if(!TreeHidden){
            Label(T("FOLDERY"),17,58,Split-22,19,11,FrameText,true);
            Panel(13,76,Split-14,H-113,TrackColors.Background);
            for(int row=0;row<Rows && row+treeFirst<nodes.Length;row++){
                int i=row+treeFirst;
                if(closedBranch && i>selected)break;
                int y=TopRow+row*Line;
                var node=nodes[i];
                int x=20+Math.Min(node.Depth*8,Math.Max(0,Split-147));
                bool active=i==selected;
                int color=active?TrackColors.Highlight:TrackColors.Text;
                RowBackground(TrackColors,16,y,Split-35,Line,i,active,hover==TreeBase+i);
                bool open=(active && !closedBranch) || (i<selected && nodes[i+1].Depth>node.Depth);
                for(int k=0;k<4;k++){
                    if(open)Box(x+k,y+9+k,7-2*k,1,color);
                    else Box(x+2+k,y+7+k,1,7-2*k,color);
                }
                Label(node.Name,x+11,y,Split-x-31,Line,13,color,active);
            }
            if(Limit(true)>0 && !closedBranch){
                int y=TopRow+(HeightRows-20)*treeFirst/Limit(true);
                Box(Split-17,TopRow,13,HeightRows,TrackColors.Stripe);
                Button(ScrollId,Split-17,y,13,20);
            }
        }
        Button(Collapse,Split+1,60,17,H-97);
        for(int i=0;i<5;i++)Box(Split+(TreeHidden?7+i:11-i),H/2-4+i,2,10-2*i,ink);
        if(!TreeHidden)foreach(int dy in new[]{-20,12}){
            Box(Split+8,H/2+dy,1,9,edge);Box(Split+11,H/2+dy,1,9,edge);
        }
        int pane=W-RightPane;
        Label($"{T("PLIKI")}   {files.Length}",RightPane+4,58,pane-(CompactFiles?21:169),19,11,FrameText,true);
        if(!CompactFiles){
            Label(T("TYP"),W-164,58,39,19,11,FrameText,true,false,2);
            Label(T("ROZMIAR"),W-123,58,80,19,11,FrameText,true,false,2);
        }
        Panel(RightPane,76,pane-13,H-113,ListColors.Background);
        int focus=Index;
        for(int row=0;row<FileRows && fileFirst+row<files.Length;row++){
            int i=fileFirst+row,y=TopRow+row*FileLine;
            var file=files[i];
            bool active=marks.Contains(i);
            RowBackground(ListColors,RightPane+3,y,pane-44,FileLine,i,active,hover==FileBase+i);
            string flag=i==focus && Reading==null && Player.Clip?.Dirty==true?"* ":"";
            int detail=active?ListColors.Highlight:ListColors.Muted;
            string name=Path.GetFileNameWithoutExtension(file.Path);
            string type=file.IsLibrary?"LIB":Path.GetExtension(file.Path)[1..].ToUpperInvariant();
            if(file.IsLibrary && !active)detail=ListColors.Text;
            Label(flag+name,RightPane+8,y,pane-(CompactFiles?50:175),Line,13,
                active?ListColors.Highlight:ListColors.Text,active || file.IsLibrary);
            string size=DeviceCapacity.Megabytes(file.Bytes)+" MB";
            if(CompactFiles){
                string info=$"{type,-4} {size}";
                Label(info,RightPane+8,y+19,pane-50,16,info.Length switch{<=13=>11,14=>10,_=>9},detail,false,true);
            }else{
                Label(type,W-164,y,39,Line,11,detail,file.IsLibrary,true,2);
                Label(size,W-123,y,80,Line,12,detail,false,true,2);
            }
        }
        if(files.Length==0 || listing){
            Label(T(listing?"Otwieram folder…":"Brak plików"),RightPane+5,TopRow,W-RightPane-47,Line,13,ListColors.Muted,true,false,1);
        }
        ScrollBar(TopRow,FileHeight,fileFirst,Limit(false),ListColors);
        DrawDropTarget();
        Key(AddFile,LibrarySelected?"Otwórz":"Do biblioteki  →",W-155,H-32,133,!listing &&
            (LibrarySelected?Player.CanOpenLibrary:marks.Count>0 && Reading==null && Player.CanOrganize));
        string hint=failure??(dropFolder!=null?$"{T("Eksportuj do WAV…")}   {Workspace.Samples.DraggedSlots.Length}":
            Player.Importing?Player.ImportProgress:Player.WritingAudio?"Zapisuję plik…":Reading!=null?"Wczytuję dźwięk…":
            (hover>=FileBase && hover-FileBase<files.Length && files[hover-FileBase].IsLibrary) ||
            (LibrarySelected && hover==AddFile)?T("Otwórz bibliotekę")+"   [Enter]":
            marks.Count>1?$"{T("Zaznaczono")}  {marks.Count}   •   Ctrl+↑/↓":
            hover==Collapse?(TreeHidden?"Pokaż drzewo folderów":"Przeciągnij • Kliknij, by zwinąć"):
            hover>=TreeBase && hover-TreeBase<nodes.Length?nodes[hover-TreeBase].Name:
            hover>=FileBase?"Kliknij, aby edytować. Przeciągnij do slotu.":
            hover==AddFile?"Dodaj do pierwszego wolnego slotu [Ins]":
            Player.Clip is {Dirty:true} clip?"* "+Path.GetFileName(clip.FilePath):"");
        Label(T(hint),14,H-32,W-174,23,12,FrameText,true);
    }
}
