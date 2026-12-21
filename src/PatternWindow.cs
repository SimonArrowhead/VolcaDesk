namespace VolcaDesk;

sealed partial class PatternWindow:DeckWindow {
    internal Library? Bank { get; private set; }
    internal int Index { get; private set; }
    const int TopRow=58,TrackTop=83;
    int Divider=>W*180/626;
    int BottomRow=>H-31;
    const int Timeline=-30;
    int Grid=>Divider+14+(W-Divider-14-20)*46/100;
    int Step(int step)=>Grid+step*(W-20-Grid-12)/16+4*(step/4);
    int CellWidth(int step)=>Step(step+1)-Step(step)-(step%4==3?4:0);
    int HeadX(){
        var h=Workspace.Main.Audio.Head;
        if(!h.Pattern || h.Index!=Index || h.Duration<=0)return -100;
        int mask=Bank!.ActiveSteps(Index);
        double pos=h.Position*System.Numerics.BitOperations.PopCount((uint)mask);
        int last=Grid;
        for(int i=0;i<16;i++){
            if((mask&(1<<i))==0)continue;
            if(pos<1)return Step(i)+(int)(pos*CellWidth(i));
            last=Step(i)+CellWidth(i);pos--;
        }
        return last;
    }
    double GridPosition(int x){
        int mask=Bank!.ActiveSteps(Index);
        double progress=0;
        for(int i=0;i<16;i++)
            if((mask&(1<<i))!=0)progress+=Math.Clamp((x-Step(i))/(double)CellWidth(i),0,1);
        return progress/Math.Max(1,System.Numerics.BitOperations.PopCount((uint)mask));
    }
    readonly ContextMenuStrip patternMenu=new();
    readonly ToolStripSeparator sendSeparator=new();
    readonly ToolStripMenuItem sendPatterns=new();
    int menuPattern=-1;
    public PatternWindow():base("PATTERNY I TRACKI",202,626,394){
        EnableSampleDrops(ListDropTarget);
        patternMenu.Items.Add("",null,(_,_)=>Workspace.Main.AskName(this,true,menuPattern));
        patternMenu.Items.Add("",null,(_,_)=>Workspace.Main.ImportPattern(this,menuPattern));
        patternMenu.Items.Add("",null,(_,_)=>ExportPattern(menuPattern));
        sendPatterns.Click+=(_,_)=>_=Workspace.Main.SendChanges(true);
        patternMenu.Items.Add(sendSeparator);
        patternMenu.Items.Add(sendPatterns);
        patternMenu.Closed+=(_,_)=>Invalidate();
        Disposed+=(_,_)=>patternMenu.Dispose();
    }
    internal void SetBank(Library bank){
        if(patternMenu.Visible)patternMenu.Close();
        menuPattern=-1;
        Bank=bank;Invalidate();Workspace.Editor.Sync();
    }
    internal void Follow(int index){
        if(Index==index)return;
        FocusPattern(index);
        ResetSelection();
    }
    void FocusPattern(int index){
        if(Index==index)return;
        Index=index;Invalidate();Workspace.Editor.Sync();
        FollowEditorSample(index);
    }
    internal void FollowEditorSample(int index){
        if(Workspace.Editor.Visible && Workspace.Main.TrackSample(index,Workspace.Editor.Part) is int slot)
            Workspace.Samples.Follow(slot);
    }
    internal void SelectPattern(int index)=>MarkPattern(index,Keys.None);
    protected override void OnMouseWheel(MouseEventArgs e){
        int delta=Math.Sign(e.Delta);
        if(TrackColumn)MarkTrack(Workspace.Editor.Part-delta,SelectionKeys());
        else MarkPattern(Index-delta,SelectionKeys());
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(SelectionCommand(key))return true;
        if(Bank!=null)switch(key){
            case Keys.Control|Keys.Z:Workspace.Main.UndoRecentPattern();return true;
            case Keys.Enter:
                if(TrackColumn && parts.Current>=0){
                    if(Workspace.Main.TrackSample(Index,parts.Current) is not int slot)return true;
                    Workspace.Main.SelectSound(false,slot);
                }else Workspace.Main.SelectSound(true,Index);
                Workspace.Main.PlaySound();return true;
            case Keys.Left:SelectPattern(Index-1);return true;
            case Keys.Right:SelectPattern(Index+1);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override int HitBody(int x,int y){
        if(Bank==null)return 0;
        if(y>=BottomRow)return 0;
        // Na samym padzie pierwszeństwo ma edycja, nawet pod ruchomą kreską odsłuchu.
        if(x>=Grid && y>=TrackTop && GridPad(x,y) is int pad)return pad;
        if(y>=TopRow && x>=Grid-3 && x<W-15 && Workspace.Main.CanListen){
            int line=HeadX();
            if(line>=0 && (y<TrackTop || Math.Abs(x-line)<=3))return Timeline;
        }
        return RowAt(x,y);
    }
    int RowAt(int x,int y){
        if(y<TopRow || y>=BottomRow)return 0;
        if(x>=17 && x<Divider-4)return 1+((y-TopRow+1)*16-1)/(BottomRow-TopRow);
        if(x>=Divider+10 && x<W-17 && y>=TrackTop)return 17+((y-TrackTop+1)*10-1)/(BottomRow-TrackTop);
        return 0;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(down!=0 || BeginGridPaint(e))return;
        base.OnMouseDown(e);
        if(down==Timeline){
            double pos=GridPosition((int)(e.X/ScaleUI));
            Workspace.Main.GrabSound(BeginAdjustment(pos,FineAdjustment()?Workspace.Main.Audio.Head.Position:pos));
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(gridDraft!=null){ExtendGridPaint();return;}
        if(down==Timeline)Workspace.Main.DragSound(Math.Clamp(AdjustTo(GridPosition((int)(e.X/ScaleUI))),0,1));
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(gridDraft!=null){CommitGridPaint(e.Button);return;}
        if(e.Button==MouseButtons.Left && down==Timeline)Workspace.Main.DropSound();
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Right || down!=0 || RolledUp || !Workspace.Main.CanOrganize)return;
        int row=HitBody((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI));
        if(row is <1 or >16)return;
        ShowPatternMenu(this,e.Location,row-1);
    }
    internal bool CanExport(int index)=>Workspace.Main.CanOrganize && Bank!=null &&
        index>=0 && index<Bank.Patterns.Count && Bank.ActiveSteps(index)!=0;
    internal void ExportPattern(int index){
        if(CanExport(index))Workspace.Wave.ExportWave(index,pattern:true);
    }
    internal void ShowPatternMenu(DeckWindow owner,Point location,int index){
        if(Bank==null || index<0 || index>=Bank.Patterns.Count || !Workspace.Main.CanOrganize)return;
        menuPattern=index;
        patternMenu.Items[0].Text=T("Zmień nazwę")+"…";
        patternMenu.Items[1].Text=T("Importuj pattern… (beta)");
        patternMenu.Items[0].Visible=patternMenu.Items[1].Visible=owner==this;
        patternMenu.Items[2].Text=T("Eksportuj do WAV…");
        patternMenu.Items[2].ToolTipText=T("Eksportuj jeden przebieg miksu stereo.");
        patternMenu.Items[2].Enabled=CanExport(index);
        sendSeparator.Visible=sendPatterns.Visible=owner==this;
        sendPatterns.Text=T("Wyślij zmienione patterny do Volki…");
        sendPatterns.Enabled=Workspace.Main.CanRequestSend(true) && !Workspace.Main.WaitingToSend;
        patternMenu.Show(owner,location);
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture)gridDraft=null;
        if(!Capture && down==Timeline)Workspace.Main.DropSound();
        base.OnMouseCaptureChanged(e);
    }
    protected override void RunAction(int action){
        if(action<=16){
            // Wybór patternu nie przejmuje odtwarzania poprzedniego sampla.
            if(Workspace.Main.Audio.Head.State!=Transport.Stopped)Workspace.Main.StopAudio();
            MarkPattern(action-1,SelectionKeys());
        }
        else MarkTrack(action-17,SelectionKeys());
    }
    protected override void DrawBody(){
        if(Bank==null){EmptyBank("16 PATTERNÓW   /   10 TRACKÓW");return;}
        Label(T("PATTERNY"),15,30,100,22,12,FrameText,true);
        Label(T("TRACKI"),Divider+8,30,100,22,12,FrameText,true);
        Label(T("KROKI    01 – 16"),W-178,30,162,22,12,FrameDetail,true,true,2);
        var list=ListColors;
        var tracks=TrackColors;
        Panel(13,53,Divider-13,H-79,list.Background);
        Panel(Divider+6,53,W-Divider-19,H-79,tracks.Background);
        for(int i=0;i<16;i++){
            var area=PatternArea(i);
            int y=area.Top,h=area.Height;
            bool active=patterns.Contains(i);
            RowBackground(list,17,y,Divider-21,h,i,active,patternMenu.Visible?menuPattern==i:hover==1+i);
            if(i==Index && patterns.Count!=1)Box(17,y,3,h,list.Highlight);
            string flag=Workspace.Main.Changes.Patterns[i]?"*":"";
            Label($"{i+1:00}{flag}",21,y,30,h,14,active?list.Highlight:list.Number,true,true);
            string name=Bank.PatternName(i);
            Label(name.Length==0?Library.PatternEmpty(Bank.Patterns[i])?T("— pusty"):"—":name,50,y,Divider-55,h,13,active?list.Highlight:list.Text,active && !Classic,true);
        }
        int start=Divider+14,grid=Grid;
        Label(T("SLOT"),start,TopRow,42,21,12,tracks.Muted,true,true);
        Label(T("SAMPEL"),start+44,TopRow,grid-start-45,21,12,tracks.Muted,true,true);
        int mask=PreviewMask(Bank.ActiveSteps(Index),-1);
        for(int s=0;s<16;s++){
            bool skipped=(mask&(1<<s))==0;
            if(s==Workspace.Main.PlayingStep)
                Box(Step(s)-1,TopRow+19,Step(s+1)-Step(s)-(s%4==3?4:0),3,IsWinamp?gold:red);
            Label(skipped?"×":s%4==0 || s==15?$"{s+1}":"·",Step(s)-4,TopRow,
                Step(s+1)-Step(s)-(s%4==3?4:0)+6,21,12,skipped?(IsVolca?red:IsWinamp?gold:led):tracks.Muted,true,true,1);
        }
        for(int i=0;i<10;i++){
            var area=TrackArea(i);
            int y=area.Top,h=area.Height;
            var track=Bank.GetTrack(Index,i);
            int hits=PreviewMask(track.Steps,i);
            var slot=Bank.Slots[track.Slot];
            bool editing=(TrackColumn || Workspace.Editor.Visible) && PartMarked(i);
            if(Classic && editing){
                Box(Divider+10,y,W-Divider-27,h,0x363638);
                Box(Divider+10,y,3,h,led);
            }else if(Classic && hover==17+i)Box(Divider+10,y,W-Divider-27,h,0x433235);
            else RowBackground(tracks,Divider+10,y,W-Divider-27,h,i,editing,hover==17+i);
            if(parts.Count>1 && TrackColumn && Workspace.Editor.Part==i)Box(Divider+10,y,3,h,tracks.Highlight);
            Label($"{track.Slot:000}",start,y,42,h,14,editing?tracks.Highlight:tracks.Number,true,true);
            Label(SampleCaption(slot),start+44,y,grid-start-47,h,13,editing?tracks.Highlight:slot.Pcm.Length==0?tracks.Muted:tracks.Text,false,true);
            for(int s=0;s<16;s++){
                bool on=(hits&(1<<s))!=0,active=(mask&(1<<s))!=0;
                var pad=GridRect(area,s);
                DrawStep(pad.X,pad.Y,pad.Width,on,active);
                if(s==Workspace.Main.PlayingStep || hover==GridBase+i*16+s){
                    int color=hover==GridBase+i*16+s?tracks.Text:IsWinamp?gold:red;
                    Rim(pad.X-1,pad.Y-1,pad.Width+2,16,color,color);
                }
            }
        }
        int head=HeadX();
        if(head>=0){
            int color=IsWinamp?gold:IsVolca?0x972333:0xffcf6e;
            Box(head,TrackTop-5,1,BottomRow-TrackTop+5,color);
            for(int j=0;j<5;j++)Box(head-4+j,TrackTop-6+j,9-2*j,1,color);
        }
        string footer=Bank.OverLimit?DeviceCapacity.Excess(Bank.Size,language:Workspace.Language):
            Workspace.Editor.Visible?"WYBIERZ TRACK DO EDYCJI":Workspace.AutoEditor?
            "WYBIERZ PATTERN LUB TRACK":"KLIKNIJ TRACK, ABY POKAZAĆ SAMPEL";
        DrawSampleTarget();
        string hint=Bank.OverLimit?footer:hover>=GridBase?GridHint():
            ActiveMarks.Count>1?$"{GroupLabel}    •    Ctrl + ↑ / ↓    •    Del    •    Ctrl + Z":T(footer);
        Label(DropHint??hint,13,H-26,W-36,22,12,Bank.OverLimit?(IsWinamp?gold:0x94151b):FrameText,true,true);
    }
    void DrawStep(int x,int y,int width,bool on,bool active){
        if(IsVolca){
            int fill=!active?(on?0xb87d7b:0xaaa6a5):on?0xed3931:0x999695;
            Box(x,y,width,14,fill);
            Rim(x,y,width,14,on?0x8d4140:0x807d7c,0xe8e5e3);
            if(on && active)Box(x+2,y+2,width-4,2,0xffaba4);
        }else if(IsWinamp){
            Box(x,y,width,14,active?(on?phosphor:0x202c29):(on?0x527747:0x171b1c));
            if(on && active)Box(x,y+11,width,3,0x24ad4d);
        }else if(Classic){
            Box(x,y,width,14,active?(on?led:0x48484b):(on?0x8e4243:0x30292b));
        }else{
            Box(x,y,width,14,active?(on?0xff7966:0x52595d):(on?0x985e55:0x3e4144));
            if(active && on)Box(x,y+11,width,3,0xe24836);
        }
    }
}
