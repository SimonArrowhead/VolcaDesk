namespace VolcaDesk;

sealed partial class Desk {
    internal void ClearPatternRows(bool tracks,int[] rows){
        if(!CanOrganize || Audio.Scrubbing || pending is not {} bank || rows.Length==0)return;
        int index=Workspace.Patterns.Index;
        int[] targets=rows.Where(i=>tracks?!bank.DefaultPart(index,i) || (assignedParts[index]&(1<<i))!=0:
            !Library.PatternEmpty(bank.Patterns[i]) || assignedParts[i]!=0).ToArray();
        if(targets.Length==0)return;
        var remove=new TaskDialogButton(T("Usuń z biblioteki"));
        var cancel=new TaskDialogButton(T("Anuluj"));
        string numbers=string.Join(", ",targets.Select(i=>$"{i+1:00}"));
        string heading=tracks?$"{T("Wyczyścić tracki?")}   PTN {index+1:00}":
            targets.Length==1?$"{T("Usunąć pattern")} {numbers}  •  {bank.PatternName(targets[0])}?":T("Wyczyścić patterny?");
        string text=tracks?$"{T("TRACKI")}   {numbers}\n\n"+T("Rytm, przypisania i ustawienia tych tracków wrócą do wartości domyślnych. Sample pozostaną w bibliotece."):
            (targets.Length==1?T("Wyczyścisz 10 tracków w lokalnej bibliotece. Sample i numery pozostałych patternów pozostaną bez zmian. ")+
                T("Na instrumencie pattern zniknie dopiero po wysłaniu."):$"{T("PATTERNY")}   {numbers}\n\n"+
                T("Wyczyścisz wszystkie tracki tych patternów. Sample pozostaną w bibliotece."));
        if(ShowPrompt(new TaskDialogPage{
            Caption="VolcaDesk",Heading=heading,Text=text,Icon=TaskDialogIcon.Warning,
            Buttons={remove,cancel},DefaultButton=cancel,AllowCancel=true
        })!=remove || pending!=bank || !CanOrganize || Audio.Scrubbing)return;
        var patches=new Dictionary<int,PatternPatch>();
        if(tracks){
            var blank=Library.BlankPattern();
            var data=bank.Patterns[index].ToArray();
            int mask=assignedParts[index];
            foreach(int part in targets){
                int pos=Library.PartOffset(part);
                blank.AsSpan(pos,768).CopyTo(data.AsSpan(pos));
                mask&=~(1<<part);
            }
            patches[index]=new(data,mask);
        }else foreach(int i in targets)patches[i]=new(Library.BlankPattern(),0);
        StopAudio();
        ApplyPatterns(patches,index,clear:!tracks,before:new(tracks,rows,tracks?Workspace.Editor.Part:index));
    }

    internal void MovePatternRows(bool tracks,int[] rows,int direction){
        if(!CanOrganize || Audio.Scrubbing || pending is not {} bank)return;
        var swaps=ListSelection.ShiftPairs(rows,direction,tracks?10:16);
        if(swaps.Length==0)return;
        int index=Workspace.Patterns.Index;
        int focus=tracks?Workspace.Editor.Part:index;
        var patches=new Dictionary<int,PatternPatch>();
        var order=Enumerable.Range(0,tracks?10:16).ToArray();
        foreach(var (from,to) in swaps)(order[from],order[to])=(order[to],order[from]);
        if(tracks){
            var data=bank.Patterns[index].ToArray();
            int mask=0;
            for(int i=0;i<10;i++){
                bank.Patterns[index].AsSpan(Library.PartOffset(order[i]),768).CopyTo(data.AsSpan(Library.PartOffset(i)));
                if((assignedParts[index]&(1<<order[i]))!=0)mask|=1<<i;
            }
            patches[index]=new(data,mask);
        }else for(int i=0;i<16;i++){
            int old=order[i];
            if(old!=i)patches[i]=new(bank.Patterns[old],assignedParts[old]);
        }
        ApplyPatterns(patches,index,selection:new(tracks,rows.Select(i=>i+direction).ToArray(),focus+direction),
            before:new(tracks,rows,focus));
    }
}
