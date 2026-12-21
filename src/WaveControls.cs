namespace VolcaDesk;

sealed partial class WaveWindow {
    int dragIndex=-1;
    SampleEdit before;
    int TrimRate=>FineAdjustment()?1:4;
    protected override int HitBody(int x,int y){
        if(!Player.CanListen)return 0;
        var h=Engine.Head;
        EnsureView(h);
        for(int id=PreviousId;id<=NextId;id++)
            if(ControlBounds(id).Contains(x,y))return CanTransport(id)?id:0;
        if(frames==0)return 0;
        if(x>=LeftEdge-5 && x<=RightEdge+5 && y>=TopEdge-3 && y<=BottomEdge+1){
            if(!h.Pattern){
                var r=draft??Range(h.Index);
                int a=XAt(r.Start),b=XAt(r.End);
                if(a>=LeftEdge && a<=RightEdge && y<=TopEdge+15 && x>=a-5 && x<=a+16)return LeftHandle;
                if(b>=LeftEdge && b<=RightEdge && y>=BottomEdge-16 && x>=b-16 && x<=b+5)return RightHandle;
            }
            return ScrubId;
        }
        for(int id=h.Pattern?MinusId:StartId;id<=(h.Pattern?PlusId:SaveId);id++)
            if(ControlBounds(id).Contains(x,y))return id;
        return 0;
    }
    void ZoomAt(int x,int direction){
        if(frames==0)return;
        double anchor=Math.Clamp((x-LeftEdge)/(double)PlotWidth,0,1);
        int next=direction>0?Math.Max(Math.Min(16,frames),(span+1)/2):direction<0?Math.Min(frames,span*2):frames;
        first=Math.Clamp(first+(int)Math.Round((span-next)*anchor),0,frames-next);
        span=next;
        Invalidate();
    }
    SampleEdit Adjust(SampleEdit edit,int action,double delta,bool fineWheel=false){
        if(delta==0)return edit;
        int samples=(int)Math.Round(delta*Math.Max(1,span/PlotWidth));
        int speed=(int)Math.Round(delta*(fineWheel?16:164));
        int level=(int)Math.Round(delta*(fineWheel?66:655));
        return action switch{
            StartId=>edit with{Start=Math.Clamp(edit.Start+samples,0,edit.End-1)},
            EndId=>edit with{End=Math.Clamp(edit.End+samples,edit.Start+1,frames)},
            SpeedId when speed!=0=>edit with{Speed=Math.Clamp((edit.Speed==0?16384:edit.Speed)+speed,164,65535)},
            LevelId=>edit with{Level=Math.Clamp(edit.Level+level,0,65535)},
            _=>edit
        };
    }
    double Fraction(int x){
        if(shownPattern)return FrameAt(x)/(double)frames;
        var range=Range(shownIndex);
        return Math.Clamp((FrameAt(x)-range.Start)/(double)(range.End-range.Start),0,1);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left || down<=0)return;
        int x=(int)(e.X/ScaleUI),y=(int)(e.Y/ScaleUI);
        dragIndex=shownIndex;
        if(down==ScrubId){
            double pos=Fraction(x);
            Player.GrabSound(BeginAdjustment(pos,FineAdjustment()?Engine.Head.Position:pos));
        }else if(down is LeftHandle or RightHandle or >=StartId and <=LevelId){
            BeginAdjustment(down is LeftHandle or RightHandle?x:x-y,0);
            before=Range(shownIndex);
            draft=before;
            if(e.Clicks==2){
                var original=new SampleEdit(Original(shownIndex));
                draft=down switch{
                    StartId or LeftHandle=>before with{Start=0},
                    EndId or RightHandle=>before with{End=frames},
                    SpeedId=>before with{Speed=original.Speed},
                    _=>before with{Level=original.Level}
                };
            }
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(!Capture || down<=0 || dragIndex!=shownIndex || frames==0)return;
        int x=(int)(e.X/ScaleUI),y=(int)(e.Y/ScaleUI);
        if(down==ScrubId)Player.DragSound(Math.Clamp(AdjustTo(Fraction(x)),0,1));
        else if(draft!=null){
            double motion=down switch{
                LeftHandle or RightHandle=>AdjustTo(x,TrimRate),
                StartId or EndId=>AdjustTo(x-y,TrimRate),
                _=>AdjustTo(x-y)
            };
            int delta=(int)Math.Round(motion*span/PlotWidth);
            draft=down switch{
                LeftHandle=>before with{Start=Math.Clamp(before.Start+delta,0,before.End-1)},
                RightHandle=>before with{End=Math.Clamp(before.End+delta,before.Start+1,frames)},
                _=>Adjust(before,down,motion)
            };
            Invalidate();
        }
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Right && !RolledUp && down==0 &&
            NameArea.Contains((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI)))ShowPatternExport(e.Location);
        if(e.Button==MouseButtons.Left){
            if(down==ScrubId)Player.DropSound();
            if(draft is SampleEdit edit && dragIndex==shownIndex){
                draft=null;
                Change(dragIndex,edit);
            }
        }
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){
            if(down==ScrubId)Player.DropSound();
            draft=null;
        }
        base.OnMouseCaptureChanged(e);
    }
    protected override void RunAction(int action){
        var h=Engine.Head;
        if(!Player.CanListen || h.Index<0 || h.Index!=dragIndex || h.Pattern!=shownPattern)return;
        switch(action){
            case PreviousId:Player.Navigate(-1);break;
            case PlayId:
                if(h.State==Transport.Playing)Player.PauseSound();else Player.PlaySound();
                break;
            case NextId:Player.Navigate(1);break;
            case UndoId:Undo(h.Index);break;
            case ResetId:Change(h.Index,new SampleEdit(Original(h.Index)));break;
            case ExportId when Disk!=null:_=Player.SaveAudio(true);break;
            case SaveId:if(Disk!=null)_=Player.SaveAudio(false);else Player.SaveBank();break;
            case MinusId:case PlusId:ZoomAt(W/2,action==PlusId?1:-1);break;
        }
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        if(RolledUp || !Player.CanListen || down!=0)return;
        int x=(int)(e.X/ScaleUI),action=HitBody(x,(int)(e.Y/ScaleUI));
        int direction=Math.Sign(e.Delta);
        if(action is StartId or EndId)
            Change(shownIndex,Adjust(Range(shownIndex),action,direction*TrimRate));
        else if(action is SpeedId or LevelId)
            Change(shownIndex,Adjust(Range(shownIndex),action,direction,FineAdjustment()));
        else if(action is ScrubId or LeftHandle or RightHandle){
            if(FineAdjustment()){
                first=Math.Clamp(first-direction*Math.Max(1,span/6),0,frames-span);
                Invalidate();
            }else ZoomAt(x,direction);
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==(Keys.Control|Keys.Z) && Engine.Head is {Pattern:false,Index:>=0} h){
            Undo(h.Index);return true;
        }
        if(key==Keys.Escape && Capture && down>0){Capture=false;return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
}
