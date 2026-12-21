namespace VolcaDesk;

// Wybór użytkownika jest niezależny od kursora odtwarzacza. Kolejność to kolejność listy.
sealed class ListSelection {
    readonly SortedSet<int> rows=[];
    int anchor=-1;
    internal int Current {get;private set;}=-1;
    internal bool Pinned {get;private set;}
    internal int Count=>rows.Count;
    internal IEnumerable<int> Rows=>rows;
    internal bool Contains(int index)=>rows.Contains(index);
    internal bool Extend(Keys key,int count,Action<int,Keys> mark,int? visibleRow=null){
        if(!key.HasFlag(Keys.Shift) || key.HasFlag(Keys.Alt))return false;
        int row=visibleRow??Current;
        int target=(key&Keys.KeyCode) switch{
            Keys.Up=>row-1,Keys.Down=>row+1,Keys.Home=>0,Keys.End=>count-1,
            _=>int.MinValue
        };
        if(target==int.MinValue)return false;
        if(count>0)mark(target,key&Keys.Modifiers);
        return true;
    }
    // Oczekuje posortowanych wierszy. Zacznij od krawędzi w kierunku ruchu.
    internal static (int From,int To)[] ShiftPairs(int[] rows,int direction,int count){
        if(rows.Length==0 || direction is not (-1 or 1) || rows[0]+direction<0 || rows[^1]+direction>=count)return [];
        return (direction<0?rows:rows.Reverse()).Select(i=>(i,i+direction)).ToArray();
    }
    internal void Single(int index){
        rows.Clear();
        if(index>=0)rows.Add(index);
        anchor=Current=index;
        Pinned=false;
    }
    internal void Set(IEnumerable<int> indices,int focus=-1){
        rows.Clear();rows.UnionWith(indices);
        anchor=Current=rows.Count==0?-1:rows.Contains(focus)?focus:rows.Min;
        Pinned=true;
    }
    internal void Change(int index,Keys keys,Predicate<int>? include=null){
        bool toggle=keys.HasFlag(Keys.Control);
        if(keys.HasFlag(Keys.Shift)){
            if(anchor<0)anchor=index;
            if(!toggle)rows.Clear();
            for(int i=Math.Min(anchor,index);i<=Math.Max(anchor,index);i++)if(include==null || include(i))rows.Add(i);
            Current=index;
        }else if(toggle){
            anchor=index;
            if(rows.Add(index))Current=index;
            else{
                rows.Remove(index);
                if(index==Current)Current=rows.Count==0?-1:rows.Max;
            }
        }else{Single(index);return;}
        Pinned=true;
    }
}

abstract partial class DeckWindow {
    internal Func<Keys> SelectionKeys=()=>ModifierKeys&(Keys.Control|Keys.Shift);
}

sealed partial class SampleWindow {
    readonly ListSelection marks=new();
    internal int Selection=>marks.Current;
    internal int[] SelectedSlots=>Bank==null?[]:marks.Rows.Where(i=>Bank.Slots[i].Pcm.Length>0).ToArray();
    internal void SelectSlots(int[] indices,int focus){
        if(indices.Length>1)marks.Set(indices,focus);
        else marks.Single(RowOf(focus)>=0?focus:-1);
        ShowSelection();
    }
    void ShowSelection(){
        int row=RowOf(Selection);
        if(row>=0 && (row<First || row>=First+Rows))ScrollTo(row-Rows/2);
        else Invalidate();
    }
    void MarkRow(int index,Keys keys){
        if(Bank==null || RowOf(index)<0)return;
        if(keys==Keys.None){SelectRow(index);return;}
        marks.Change(index,keys,i=>ShowEmptySlots || Bank.Slots[i].Pcm.Length>0);
        ShowSelection();
    }
    void DeleteSelection()=>Workspace.Main.DeleteSlots(SelectedSlots);
}

sealed partial class ExplorerWindow {
    readonly ListSelection marks=new();
    internal string[] SelectedPaths=>marks.Rows.Select(i=>files[i].Path).ToArray();
    internal void FollowClip(){
        int index=Index;
        if(index>=0 && Reading==null)marks.Single(index);
        Invalidate();
    }
    void MarkFile(int index,Keys keys){
        if(listing || files.Length==0)return;
        index=Math.Clamp(index,0,files.Length-1);
        if(keys.HasFlag(Keys.Shift) && files[index].IsLibrary){
            int step=index>marks.Current?1:-1;
            while(index>=0 && index<files.Length && files[index].IsLibrary)index+=step;
            if(index<0 || index>=files.Length)return;
        }
        if(files[index].IsLibrary || LibrarySelected)marks.Single(index);
        else marks.Change(index,keys,i=>!files[i].IsLibrary);
        if(index<fileFirst || index>=fileFirst+FileRows)ScrollList(false,index-FileRows/2);
        else Invalidate();
    }
}
