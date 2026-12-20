namespace VolcaDesk;

sealed partial class PatternWindow {
    // Poza zakresem numerów wierszy, których dwuklik uruchamia odsłuch.
    const int GridBase=301;
    sealed class GridPaint(Library bank,int index,int part,int step,bool global,bool on){
        internal readonly Library Bank=bank;
        internal readonly int Index=index,Part=part;
        internal readonly bool Global=global,On=on;
        internal int Mask=1<<step,Last=step;
    }
    GridPaint? gridDraft;
    Rectangle GridRect(Rectangle row,int step)=>new(Step(step),row.Top+(row.Height-14)/2,CellWidth(step)-2,14);
    int? GridPad(int x,int y){
        int part=RowAt(x,y)-17;
        if(part is <0 or >=10 || (gridDraft==null && (SelectionKeys()&(Keys.Control|Keys.Shift))!=0))return null;
        var row=TrackArea(part);
        for(int s=0;s<16;s++)
            if(GridRect(row,s).Contains(x,y))return GridBase+16*part+s;
        return null;
    }
    bool BeginGridPaint(MouseEventArgs e){
        if(Bank==null || RolledUp || e.Button is not (MouseButtons.Left or MouseButtons.Right) ||
            GridPad((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI)) is not int id)return false;
        if(!Workspace.Main.CanOrganize || Workspace.Main.Audio.Scrubbing)return true;
        int part=(id-GridBase)/16,step=(id-GridBase)%16;
        bool global=e.Button==MouseButtons.Right;
        int bits=global?Bank.ActiveSteps(Index):Bank.GetTrack(Index,part).Steps;
        gridDraft=new(Bank,Index,part,step,global,(bits&(1<<step))==0);
        down=hover=id;
        Capture=true;Invalidate();
        return true;
    }
    void ExtendGridPaint(){
        if(gridDraft is not {} edit || hover<GridBase || (hover-GridBase)/16!=edit.Part)return;
        int step=(hover-GridBase)%16;
        if(step==edit.Last)return;
        for(int i=Math.Min(step,edit.Last);i<=Math.Max(step,edit.Last);i++)edit.Mask|=1<<i;
        edit.Last=step;
        Invalidate();
    }
    int PreviewMask(int bits,int part){
        if(gridDraft is not {} edit || edit.Bank!=Bank || edit.Index!=Index)return bits;
        bool included=edit.Global?part==-1:
            part==edit.Part || (TrackColumn && parts.Contains(edit.Part) && parts.Contains(part));
        if(!included)return bits;
        return edit.On?bits|edit.Mask:bits&~edit.Mask;
    }
    void CommitGridPaint(MouseButtons button){
        if(gridDraft is not {} edit || button!=(edit.Global?MouseButtons.Right:MouseButtons.Left))return;
        gridDraft=null;down=0;Capture=false;Invalidate();
        if(edit.Bank!=Bank || edit.Index!=Index || !Workspace.Main.CanOrganize || Workspace.Main.Audio.Scrubbing)return;
        if(patterns.Count==0 || TrackColumn && parts.Count==0)FocusDrop(Index,edit.Part);
        else if(!edit.Global){
            if(!TrackColumn && patterns.Count>1){
                Workspace.Editor.Part=edit.Part;
                Workspace.Editor.Sync();
            }else if(TrackColumn && parts.Count>1 && parts.Contains(edit.Part))
                RestoreMarks(Index,true,SelectedParts,edit.Part);
            else FocusDrop(Index,edit.Part);
        }
        PaintSteps(edit.Mask,edit.On,edit.Global);
    }
    // Ta sama zmiana dla listy i edytora. Maska aktywnych kroków jest wspólna dla całego patternu.
    internal void PaintSteps(int painted,bool on,bool global){
        Workspace.Main.EditTracks(SelectedPatterns,SelectedParts,(p,pos)=>{
            int at=global?8:pos+2;
            for(int i=0;i<2;i++){
                int mask=(painted>>(8*i))&255;
                p[at+i]=(byte)(on?p[at+i]|mask:p[at+i]&~mask);
            }
        },assign:false);
    }
    string GridHint(){
        int cell=hover-GridBase;
        string group=ActiveMarks.Count>1 && (!TrackColumn || parts.Contains(cell/16))?GroupLabel+"   •   ":"";
        return $"{group}{cell/16+1:00} / {cell%16+1:00}   •   {T("LPM  Uderzenie     •     PPM  Aktywny krok")}";
    }
}
