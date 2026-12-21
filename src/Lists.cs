namespace VolcaDesk;

abstract class ListWindow(string title,int titleWidth,int width,int height,int top,int line):DeckWindow(title,titleWidth,width,height) {
    protected abstract int Count {get;}
    protected virtual TableColors Colors=>ListColors;
    protected virtual int PanelBottom=>H-26;
    protected int RowsBottom=>PanelBottom-5;
    protected int Rows=>Math.Max(1,(RowsBottom-top)/line);
    protected int Last=>Math.Max(0,Count-Rows);
    protected int First {get;private set;}
    protected void ScrollTo(int index){First=Math.Clamp(index,0,Last);Invalidate();}
    protected override void OnResize(EventArgs e){
        base.OnResize(e);
        if(Design.Width>0 && line>0 && WindowState!=FormWindowState.Minimized)ScrollTo(First);
    }
    protected override void OnMouseWheel(MouseEventArgs e)=>ScrollTo(First-(FineAdjustment()?1:3)*Math.Sign(e.Delta));
    protected override int HitBody(int x,int y){
        if(y<top || y>=RowsBottom)return 0;
        if(x>=W-39 && x<W-15 && Last>0)return ScrollId;
        int row=(y-top)/line;
        return x>=17 && x<W-40 && row<Rows && First+row<Count?RowAction(First+row):0;
    }
    protected virtual int RowAction(int row)=>0;
    double ScrollPosition(int y)=>(y-top-10)*Last/(double)(RowsBottom-20-top);
    protected override void StartScroll(int y){
        double pos=ScrollPosition(y);
        BeginAdjustment(pos,FineAdjustment()?First:pos);
        DragScroll(y);
    }
    protected override void DragScroll(int y)=>ScrollTo((int)Math.Round(AdjustTo(ScrollPosition(y))));
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        switch(key){
            case Keys.Up:ScrollTo(First-1);return true;
            case Keys.Down:ScrollTo(First+1);return true;
            case Keys.PageDown:ScrollTo(First+Rows);return true;
            case Keys.PageUp:ScrollTo(First-Rows);return true;
            case Keys.End:ScrollTo(Last);return true;
            case Keys.Home:ScrollTo(0);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected abstract void DrawRow(int index,int y);
    protected void DrawRows(){
        Panel(13,top-5,W-26,PanelBottom-(top-5),Colors.Background);
        for(int i=0;i<Rows && First+i<Count;i++)DrawRow(First+i,top+i*line);
        ScrollBar(top,RowsBottom-top,First,Last,Colors);
    }
}

sealed class LogWindow:ListWindow {
    protected override TableColors Colors=>TrackColors;
    readonly List<string> history=[];
    protected override int Count=>history.Count;
    internal string Latest=>history[^1];
    public LogWindow():base("KONSOLA",102,556,168,38,19){}
    internal void Add(string msg){
        history.Add(DateTime.Now.ToString("HH:mm:ss")+"   "+msg);
        if(history.Count>100)history.RemoveAt(0);
        ScrollTo(Last);
    }
    protected override void DrawRow(int index,int y){
        bool latest=index==Count-1;
        if(latest)Box(18,y,W-60,19,Classic?0x423033:Colors.Selection);
        Label(history[index][..8],21,y,78,19,14,latest?(IsVolca?red:IsWinamp?gold:led):Colors.Muted,false,true);
        Label(T(history[index][11..]),100,y,W-142,19,14,latest && !IsVolca?white:Colors.Text,false,true);
    }
    protected override void DrawBody(){
        DrawRows();
        Label(T("DZIENNIK POŁĄCZENIA"),13,H-26,214,22,12,FrameText,true,true);
        Label($"{First+1:00} – {Math.Min(First+Rows,Count):00}   /   {Count:00}",W-216,H-26,191,22,12,FrameDetail,true,true,2);
    }
}

sealed partial class SampleWindow:ListWindow {
    internal Library? Bank {get;private set;}
    readonly ContextMenuStrip slotMenu=new();
    int menuSlot=-1;
    public SampleWindow():base("BIBLIOTEKA",118,418,394,59,20){
        AllowDrop=true;
        slotMenu.Items.Add("",null,(_,_)=>{
            if(CanOpenMenu(menuSlot))Workspace.Main.AskName(this,false,menuSlot);
        });
        slotMenu.Items.Add("",null,(_,_)=>{
            if(CanOpenMenu(menuSlot))Workspace.Wave.ExportWave(menuSlot,pattern:false);
        });
        slotMenu.Closed+=(_,_)=>Invalidate();
        Disposed+=(_,_)=>slotMenu.Dispose();
    }
    bool CanOpenMenu(int index)=>Bank!=null && index>=0 && index<Bank.Slots.Count &&
        Bank.Slots[index].Pcm.Length>0 && Workspace.Main.CanOrganize;
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Right || down!=0 || RolledUp)return;
        int index=HitBody((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI))-1;
        if(!CanOpenMenu(index))return;
        menuSlot=index;
        slotMenu.Items[0].Text=T("Zmień nazwę")+"…";
        slotMenu.Items[1].Text=T("Eksportuj do WAV…");
        slotMenu.Show(this,e.Location);
        Invalidate();
    }
    // Pozycja na ekranie jest indeksem wiersza. Zaznaczenie, edycja i MIDI używają numeru slotu.
    int[] visibleSlots=[];
    internal bool ShowEmptySlots {get;private set;}=true;
    protected override int Count=>visibleSlots.Length;
    protected override int RowAction(int row)=>visibleSlots[row]+1;
    int RowOf(int slot)=>Array.BinarySearch(visibleSlots,slot);
    void RefreshRows(){
        visibleSlots=Bank==null?[]:Enumerable.Range(0,Bank.Slots.Count)
            .Where(i=>ShowEmptySlots || Bank.Slots[i].Pcm.Length>0).ToArray();
        ScrollTo(First);
    }
    internal void SetShowEmptySlots(bool show){
        if(ShowEmptySlots==show)return;
        int top=Count>0?visibleSlots[First]:0;
        ShowEmptySlots=show;
        RefreshRows();
        int row=RowOf(top);
        ScrollTo(row>=0?row:~row);
        if(!show && marks.Count>0){
            var selected=SelectedSlots;
            if(selected.Length>1)marks.Set(selected,Selection);
            else marks.Single(selected.Length==1?selected[0]:-1);
        }
        ShowSelection();
    }
    internal void SetBank(Library bank){
        UpdateBank(bank);marks.Single(-1);ScrollTo(0);
    }
    internal void UpdateBank(Library bank){
        if(slotMenu.Visible)slotMenu.Close();
        menuSlot=-1;Bank=bank;RefreshRows();
    }
    internal void ShowSlot(int index){
        int row=RowOf(index);
        if(row<0)return;
        Reveal();
        SelectRow(index,openWave:false);ScrollTo(row-Rows/2);
    }
    internal void Follow(int index,bool playback=false){
        if(playback && marks.Pinned || index==Selection && !marks.Pinned || index>=0 && RowOf(index)<0)return;
        marks.Single(index);
        ShowSelection();
    }
    void SelectRow(int index,bool openWave=true){
        if(Bank==null || RowOf(index)<0)return;
        Follow(index);
        Workspace.Main.SelectSound(false,Selection);
        if(openWave && Workspace.Main.CanListen && !Workspace.Wave.Visible && Bank.Slots[Selection].Pcm.Length>0)
            Workspace.Wave.Reveal(activate:false);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        int row=Selection<0?-1:RowOf(Selection);
        int At(int position)=>Count==0?-1:visibleSlots[Math.Clamp(position,0,Count-1)];
        if(Bank!=null && marks.Extend(key,Count,(pos,keys)=>MarkRow(At(pos),keys),row))return true;
        if(Bank!=null)switch(key){
            case Keys.Control|Keys.Z:Workspace.Main.UndoLibrary();return true;
            case Keys.Control|Keys.A:
                marks.Set(visibleSlots.Where(i=>Bank.Slots[i].Pcm.Length>0),Selection);
                Invalidate();return true;
            case Keys.Delete:DeleteSelection();return true;
            case Keys.Control|Keys.Up:Workspace.Main.ShiftSlots(SelectedSlots,Selection,-1);return true;
            case Keys.Control|Keys.Down:Workspace.Main.ShiftSlots(SelectedSlots,Selection,1);return true;
            case Keys.Up:SelectRow(At(row-1));return true;
            case Keys.Down:SelectRow(At(row+1));return true;
            case Keys.Home:SelectRow(At(0));return true;
            case Keys.End:SelectRow(At(Count-1));return true;
            case Keys.Enter:
                if(Count==0)return true;
                SelectRow(Selection<0?Bank.Slots.FindIndex(s=>s.Pcm.Length>0):Selection);
                if(Selection>=0)Workspace.Main.PlaySound();
                return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void RunAction(int action){
        if(action==SendId)_=Workspace.Main.SendChanges();
        else if(action==EmptySlotsId)SetShowEmptySlots(!ShowEmptySlots);
        else{
            int slot=action-1;
            var keys=SelectionKeys();
            MarkRow(slot,keys);
            if(keys==Keys.None && Selection==slot && Bank!.Slots[slot].Pcm.Length>0)
                Workspace.Main.PlaySound();
        }
    }
    protected override void DrawRow(int row,int y){
        int index=visibleSlots[row];
        var s=Bank!.Slots[index];
        bool empty=s.Pcm.Length==0,active=marks.Contains(index) && (!empty || marks.Count==1);
        int color=active?Colors.Highlight:empty?Colors.Muted:Colors.Text;
        RowBackground(Colors,18,y,W-60,20,row,active,slotMenu.Visible?index==menuSlot:hover==index+1);
        if(index==dropSlot)Rim(18,y,W-60,20,IsWinamp?gold:Colors.Number,IsWinamp?gold:Colors.Number);
        string flag=Workspace.Wave.IsEdited(index)?"*":"";
        Label($"{index:000}{flag}",21,y,43,20,14,active?Colors.Highlight:empty?Colors.Muted:Colors.Number,true,true);
        Label(SampleCaption(s),65,y,W-276,20,13,color,active && !Classic,true);
        if(empty)return;
        Label($"{s.Duration:0.000} s",W-210,y,73,20,13,color,false,true,2);
        Label(DeviceCapacity.Megabytes(s.Pcm.Length)+" MB",W-138,y,94,20,13,color,false,true,2);
    }
    protected override void DrawBody(){
        if(Bank==null){
            EmptyBank("BIBLIOTEKA SAMPLI");
            Label(T("lub upuść tu plik, aby utworzyć bibliotekę"),16,H/2+45,W-32,22,14,ListColors.Text,false,false,1);
            if(dropSlot>=0)Rim(16,39,W-32,H-72,ListColors.Number,ListColors.Number);
            return;
        }
        Label(T("SLOT"),19,30,44,22,11,FrameText,true);
        Label(T("CZAS"),W-210,30,73,22,11,FrameText,true,false,2);
        Label(T("ROZMIAR"),W-138,30,94,22,11,FrameText,true,false,2);
        DrawRows();
        var sendStatus=Workspace.Main.SendStatus;
        string info=Workspace.Main.Importing?Workspace.Main.ImportProgress:
            dropSlot>=0 && dropCount>1?$"{T("SLOT")}  {dropSlot:000}   × {dropCount}":
            dropSlot>=0?(dragSlot>=0?$"{T("ZAMIEŃ")}  {dragSlot:000}  ↔  {dropSlot:000}":$"{T("SLOT")}  {dropSlot:000}"):
            Bank.OverLimit?$"+{DeviceCapacity.Megabytes(Bank.Size-DiskClip.Limit)} MB":
            Workspace.Main.WaitingToSend?$"{T(sendStatus)}   {Workspace.Main.SendWaitSeconds} s":
            sendStatus.Length>0?sendStatus:
            marks.Count>1?$"{T("Zaznaczono")}  {SelectedSlots.Length}":"SAMPEL";
        Label(T(info),65,30,W-276,22,11,Bank.OverLimit?(IsWinamp?gold:0x94151b):FrameText,true);
        DrawSlotFilter(Bank.Used);
        DrawSendButton();
    }
}
