namespace VolcaDesk;

sealed partial class PatternWindow {
    readonly ListSelection patterns=new(),parts=new();
    internal bool TrackColumn {get;private set;}
    ListSelection ActiveMarks=>TrackColumn?parts:patterns;
    internal int[] SelectedPatterns=>patterns.Rows.ToArray();
    internal int[] SelectedParts=>TrackColumn?parts.Rows.ToArray():[Workspace.Editor.Part];
    internal bool PartMarked(int part)=>TrackColumn?parts.Contains(part):Workspace.Editor.Part==part;
    internal string GroupLabel=>ActiveMarks.Count>1?
        $"{T(TrackColumn?"TRACKI":"PATTERNY")} × {ActiveMarks.Count}":string.Empty;
    internal void ResetSelection(){
        patterns.Single(Index);parts.Single(-1);TrackColumn=false;
    }
    void SwitchColumn(bool tracks){
        if(tracks==TrackColumn)return;
        patterns.Single(Index);
        parts.Single(Workspace.Editor.Part);
        TrackColumn=tracks;
    }
    void MarkPattern(int index,Keys keys){
        if(Bank==null)return;
        SwitchColumn(false);
        patterns.Change(Math.Clamp(index,0,15),keys);
        if(patterns.Current>=0){
            FocusPattern(patterns.Current);
            Workspace.Main.SelectSound(true,Index);
            if(Workspace.AutoEditor && Workspace.Main.CanListen && !Workspace.Editor.Visible)
                Workspace.Editor.Reveal(activate:false);
        }
        Workspace.Editor.Sync();Invalidate();
    }
    internal void MarkTrack(int part,Keys keys,bool editor=false){
        if(Bank==null)return;
        bool first=!TrackColumn;
        SwitchColumn(true);
        if(first && keys==Keys.Control && !Workspace.Editor.Visible)parts.Single(-1);
        parts.Change(Math.Clamp(part,0,9),keys);
        if(parts.Current>=0){
            if(editor || Workspace.AutoEditor || Workspace.Editor.Visible)
                Workspace.Editor.OpenTrack(parts.Current,activate:editor);
            else{
                Workspace.Editor.Part=parts.Current;
                if(Workspace.Main.TrackSample(Index,parts.Current) is int slot)Workspace.Samples.ShowSlot(slot);
            }
            if(!editor && Visible && !ContainsFocus)Activate();
        }
        Workspace.Editor.Sync();Invalidate();
    }
    internal void FocusDrop(int index,int part){
        Index=index;
        TrackColumn=true;
        patterns.Single(index);parts.Single(part);Workspace.Editor.Part=part;
        Workspace.Editor.Sync();Invalidate();
    }
    internal void RestoreMarks(int index,bool tracks,int[] rows,int focus){
        // Po przeniesieniu lub cofnięciu dopiero nowy pattern wskaże właściwy sampel.
        Index=index;
        TrackColumn=tracks;
        if(tracks){
            patterns.Single(Index);parts.Set(rows,focus);Workspace.Editor.Part=focus;
        }else{
            patterns.Set(rows,focus);parts.Single(-1);
        }
        Workspace.Editor.Sync();Invalidate();
    }
    internal bool SelectionCommand(Keys key,bool editor=false){
        if(Bank==null)return false;
        bool tracks=editor || TrackColumn;
        int n=tracks?10:16,focus=tracks?Workspace.Editor.Part:Index;
        var marks=tracks?parts:patterns;
        Keys code=key&Keys.KeyCode,mods=key&Keys.Modifiers;
        if(key==(Keys.Control|Keys.A)){
            SwitchColumn(tracks);
            marks.Set(Enumerable.Range(0,n),focus);
            Workspace.Editor.Sync();Invalidate();return true;
        }
        if(key==Keys.Delete){
            if(editor && !TrackColumn && patterns.Count!=1)return true;
            SwitchColumn(tracks);
            Workspace.Main.ClearPatternRows(tracks,marks.Rows.ToArray());return true;
        }
        if(code is not (Keys.Up or Keys.Down or Keys.Home or Keys.End))return false;
        if(mods==Keys.Control && code is Keys.Up or Keys.Down){
            if(editor && !TrackColumn && patterns.Count!=1)return true;
            SwitchColumn(tracks);
            Workspace.Main.MovePatternRows(tracks,marks.Rows.ToArray(),code==Keys.Up?-1:1);
            return true;
        }
        if(mods!=Keys.None && mods!=Keys.Shift && mods!=(Keys.Control|Keys.Shift))return false;
        int to=code switch{Keys.Home=>0,Keys.End=>n-1,Keys.Up=>focus-1,_=>focus+1};
        if(tracks)MarkTrack(to,mods,editor);
        else MarkPattern(to,mods);
        return true;
    }
}
