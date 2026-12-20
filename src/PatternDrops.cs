namespace VolcaDesk;

sealed partial class Library {
    internal bool DefaultPart(int index,int part){
        int pos=PartOffset(part);
        // Domyślna partia nie ma uderzeń. Chroń także ręczne ustawienia i automatykę.
        return Patterns[index].AsSpan(pos,768).SequenceEqual(Blank.AsSpan(pos,768));
    }
}

sealed partial class Desk {
    // Pusty pattern również zawiera numery 000–009. Ręczne przypisanie
    // domyślnego numeru oznacza, że użytkownik wybrał nagranie świadomie.
    internal int? TrackSample(int index,int part){
        if(pending==null)return null;
        int slot=pending.GetTrack(index,part).Slot;
        if(pending.Slots[slot].Pcm.Length==0)return null;
        if((assignedParts[index]&(1<<part))==0 && pending.DefaultPart(index,part))return null;
        return slot;
    }
    internal int FirstFreePart(int index){
        if(pending==null)return -1;
        for(int part=0;part<10;part++)if(TrackSample(index,part)==null)return part;
        return -1;
    }
    internal void AssignSlot(int index,int part,int slot){
        if(!CanOrganize || Audio.Scrubbing || pending==null ||
            index is <0 or >=16 || part is <0 or >=10 || slot is <0 or >=200)return;
        var copy=pending.Patterns[index].ToArray();
        copy[Library.PartOffset(part)]=(byte)slot;
        EditPattern(index,copy,assignedPart:part);
    }
    internal void DropOnPattern(int index,int part,int slot){
        if(pending==null || !CanOrganize || Audio.Scrubbing || slot is <0 or >=200 || pending.Slots[slot].Pcm.Length==0)return;
        if(part<0){
            AudioNotice("Brak wolnych miejsc w patternie",
                $"{T("PATTERN")} {index+1:00}   {pending.PatternName(index)}\n"+T("Upuść sampel na konkretny track, aby zmienić jego brzmienie."));
            return;
        }
        Workspace.Patterns.FocusDrop(index,part);
        AssignSlot(index,part,slot);
        // Przy upuszczeniu aktualnego numeru bajty patternu nie muszą się zmienić.
        if(!Audio.Head.Pattern || Audio.Head.Index!=index)SelectSound(true,index);
        Workspace.Patterns.Follow(index);
        Workspace.Patterns.Invalidate();
        Workspace.Editor.Sync();
        if(Workspace.AutoEditor && !Workspace.Editor.Visible)Workspace.Editor.Reveal(activate:false);
        Workspace.Samples.Follow(slot);
    }
}

abstract partial class DeckWindow {
    protected readonly record struct SampleTarget(int Index,int Part,Rectangle Area);
    SampleTarget? sampleTarget;
    protected string? DropHint=>sampleTarget is not {} target?null:target.Part<0?T("Brak wolnych miejsc w patternie"):
        $"PTN {target.Index+1:00}   •   {T("TRACK")} {target.Part+1:00}   ←   {T("SLOT")} {Workspace.Samples.DraggedSlot:000}";

    protected void EnableSampleDrops(Func<int,int,SampleTarget?> hit){
        AllowDrop=true;
        SampleTarget? Target(DragEventArgs e){
            var player=Workspace.Main;
            if(RolledUp || !player.CanOrganize || player.Audio.Scrubbing || Workspace.Patterns.Bank==null ||
                Workspace.Samples.DraggedSlot<0 || (e.AllowedEffect&DragDropEffects.Copy)==0)return null;
            var point=PointToClient(new(e.X,e.Y));
            if(!ClientRectangle.Contains(point))return null;
            return hit((int)(point.X/ScaleUI),(int)(point.Y/ScaleUI));
        }
        void Show(SampleTarget? target){
            if(sampleTarget==target)return;
            sampleTarget=target;Invalidate();
        }
        void Over(object? sender,DragEventArgs e){
            Show(Target(e));
            e.Effect=sampleTarget==null?DragDropEffects.None:DragDropEffects.Copy;
        }
        DragEnter+=Over;DragOver+=Over;
        DragLeave+=(_,_)=>Show(null);
        DragDrop+=(_,e)=>{
            var target=Target(e);
            Show(null);
            if(target is not {} t)return;
            e.Effect=DragDropEffects.Copy;
            Workspace.Main.DropOnPattern(t.Index,t.Part,Workspace.Samples.DraggedSlot);
            if(t.Part>=0)Focus();
        };
    }
    protected void DrawSampleTarget(){
        if(sampleTarget is not {} target)return;
        var r=target.Area;
        int color=IsWinamp?gold:ListColors.Number;
        Rim(r.X,r.Y,r.Width,r.Height,color,color);
        Rim(r.X+1,r.Y+1,r.Width-2,r.Height-2,color,color);
    }
}

sealed partial class PatternWindow {
    SampleTarget? ListDropTarget(int x,int y){
        int row=RowAt(x,y);
        if(row is >=1 and <=16){
            int index=row-1;
            return new(index,Workspace.Main.FirstFreePart(index),PatternArea(index));
        }
        return row is >=17 and <=26?new(Index,row-17,TrackArea(row-17)):null;
    }
    Rectangle PatternArea(int index)=>Rectangle.FromLTRB(17,TopRow+index*(BottomRow-TopRow)/16,
        Divider-4,TopRow+(index+1)*(BottomRow-TopRow)/16);
    Rectangle TrackArea(int part)=>Rectangle.FromLTRB(Divider+10,TrackTop+part*(BottomRow-TrackTop)/10,
        W-17,TrackTop+(part+1)*(BottomRow-TrackTop)/10);
}

sealed partial class PatternEditor {
    SampleTarget? EditorDropTarget(int x,int y){
        if(NameArea.Contains(x,y))return new(Index,Player.FirstFreePart(Index),NameArea);
        var slot=RegionFor(Choose);
        if(slot.Contains(x,y))return new(Index,Part,slot);
        for(int i=0;i<10;i++){
            var r=RegionFor(Parts+i);
            if(r.Contains(x,y))return new(Index,i,r);
        }
        return null;
    }
}
