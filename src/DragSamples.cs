namespace VolcaDesk;

abstract partial class DeckWindow {
    Point dragStart;
    protected void MarkDrag(Point point)=>dragStart=point;
    protected bool StartDrag(MouseEventArgs e){
        if(!Capture || e.Button!=MouseButtons.Left ||
            Math.Abs(e.X-dragStart.X)<SystemInformation.DragSize.Width/2 &&
            Math.Abs(e.Y-dragStart.Y)<SystemInformation.DragSize.Height/2)return false;
        down=0;Capture=false;return true;
    }
}

sealed partial class SampleWindow {
    int dragSlot=-1,dropSlot=-1;
    long nextScroll;
    int dropCount;
    int[] dragSlots=[];
    // Jeden track przyjmuje dokładnie ten sampel, za który złapano zaznaczenie.
    internal int DraggedSlot=>dragSlot;
    internal int[] DraggedSlots=>dragSlot<0?[]:dragSlots.Length>0?dragSlots:[dragSlot];
    protected override int HitBody(int x,int y)=>y>=RowsBottom?SendAction(x,y):base.HitBody(x,y);
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(down is >0 and <=200)MarkDrag(e.Location);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        int source=down-1;
        if(Bank==null || !Workspace.Main.CanOrganize || source is <0 or >=200 ||
            Bank.Slots[source].Pcm.Length==0 || !StartDrag(e))return;
        if(!marks.Contains(source))marks.Single(source);
        dragSlot=source;dragSlots=SelectedSlots;
        Invalidate();
        try{
            var data=new DataObject();
            data.SetData("VolcaDesk.Slots",false,string.Join(",",dragSlots));
            DoDragDrop(data,DragDropEffects.Move|DragDropEffects.Copy);
        }finally{dragSlots=[];dragSlot=dropSlot=-1;Invalidate();}
    }
    static string[]? Dropped(DragEventArgs e)=>e.Data?.GetData(DataFormats.FileDrop) is string[] {Length:>0} files &&
        files.Any(DiskClip.Supports)?files:null;
    int Target(DragEventArgs e,bool scroll){
        if(RolledUp || !Workspace.Main.CanOrganize)return -1;
        var point=PointToClient(new(e.X,e.Y));
        int x=(int)(point.X/ScaleUI),y=(int)(point.Y/ScaleUI);
        if(!ClientRectangle.Contains(point) || y<30)return -1;
        if(Bank==null)return 0;
        if(scroll && y>=59 && y<RowsBottom && Environment.TickCount64>=nextScroll){
            int dir=y<71?-1:y>RowsBottom-15?1:0;
            if(dir!=0){ScrollTo(First+dir);nextScroll=Environment.TickCount64+110;}
        }
        int row=base.HitBody(x,y);
        if(row is >0 and <=200)return row-1;
        if(!ShowEmptySlots && dragSlot<0 && x>=17 && x<W-40 && y>=59 && y<RowsBottom &&
            First+(y-59)/20>=Count)return Bank.Slots.FindIndex(s=>s.Pcm.Length==0);
        return -1;
    }
    protected override void OnDragEnter(DragEventArgs e)=>OnDragOver(e);
    protected override void OnDragOver(DragEventArgs e){
        dropCount=dragSlot>=0?DraggedSlots.Length:Dropped(e)?.Length??0;
        int target=dropCount>0?Target(e,true):-1;
        e.Effect=target<0?DragDropEffects.None:(dragSlot>=0?DragDropEffects.Move:DragDropEffects.Copy)&e.AllowedEffect;
        if(dropSlot!=target){dropSlot=target;Invalidate();}
    }
    protected override void OnDragLeave(EventArgs e){dropSlot=-1;Invalidate();}
    protected override void OnDragDrop(DragEventArgs e){
        int to=Target(e,false);
        dropSlot=-1;Invalidate();
        if(to<0)return;
        if(dragSlot>=0){
            if(to!=dragSlot)Workspace.Main.MoveSlots(DraggedSlots,to);
        }else if(Dropped(e) is {} paths)_=Workspace.Main.ImportSounds(paths,to,Workspace.Explorer.DraggingFile);
    }
}
