namespace VolcaDesk;

enum SlotConflict { FirstFree, Overwrite, Skip }

readonly record struct Placement(int File,int Slot){
    // Po dojściu do 199 dalsze pliki mogą trafić wyłącznie w wolne miejsca.
    internal static Placement[] Plan(Library bank,int count,int start,SlotConflict choice){
        int size=bank.Slots.Count;
        if(start<0 || start>=size)return [];
        var result=new List<Placement>();
        int cursor=start;
        for(int file=0;file<count && cursor<start+size;file++){
            if(choice==SlotConflict.FirstFree || cursor>=size){
                while(cursor<start+size && bank.Slots[cursor%size].Pcm.Length!=0)cursor++;
                if(cursor==start+size)break;
            }
            int slot=cursor++%size;
            if(choice==SlotConflict.Skip && bank.Slots[slot].Pcm.Length!=0)continue;
            result.Add(new(file,slot));
        }
        return result.ToArray();
    }
}

sealed partial class Desk {
    CancellationTokenSource? importCancel;
    internal string ImportProgress {get;private set;}="";
    static string SlotNumbers(int[] slots)=>Upload.Positions(slots.Order().ToArray(),false);
    Placement[] PlanImport(Library bank,int count,int start){
        bool insert=start<0;
        if(insert)start=0;
        var normal=Placement.Plan(bank,count,start,insert?SlotConflict.FirstFree:SlotConflict.Overwrite);
        var occupied=normal.Where(p=>bank.Slots[p.Slot].Pcm.Length!=0).Select(p=>p.Slot).ToArray();
        var result=normal;
        bool skipConflicts=false;
        if(occupied.Length>0){
            var free=Placement.Plan(bank,count,start,SlotConflict.FirstFree);
            var skip=Placement.Plan(bank,count,start,SlotConflict.Skip);
            string affected=bank.References(normal.Concat(free).Select(p=>p.Slot));
            var first=new TaskDialogButton(T("Pierwszy wolny slot"));
            var overwrite=new TaskDialogButton(T("Nadpisz sloty"));
            var ignore=new TaskDialogButton(T("Pomiń"));
            var cancel=new TaskDialogButton(T("Anuluj"));
            var choice=ShowPrompt(new TaskDialogPage{
                Caption="VolcaDesk",Heading=$"{T("Zajęte sloty")}  •  {occupied.Length}",
                Text=$"{T("PLIKI")}  {count}    •    START  {start:000}\n{T("Zajęte sloty")}  {SlotNumbers(occupied)}\n\n"+
                    $"{first.Text} ({free.Length})  —  {T("Szukaj dalej, po 199 od 000.")}\n"+
                    $"{overwrite.Text} ({normal.Length})  —  {T("Zastąp zajęte pozycje od miejsca upuszczenia.")}\n"+
                    $"{ignore.Text} ({skip.Length})  —  {T("Pomiń pliki przypadające na zajęte pozycje.")}"+
                    (affected==""?"":$"\n\n{T("Z tych slotów korzystają patterny")} {affected}. {T("Ich tracki zagrają nowym dźwiękiem.")}"),
                Buttons={first,overwrite,ignore,cancel},DefaultButton=cancel,AllowCancel=true,Icon=TaskDialogIcon.Warning
            });
            if(choice==first)result=free;
            else if(choice==ignore){result=skip;skipConflicts=true;}
            else if(choice!=overwrite)return [];
        }else if(normal.Length>0 && !ConfirmSlots(bank,normal.Select(p=>p.Slot).ToArray(),false))return [];
        if(result.Length==0){
            if(!skipConflicts)AudioNotice("Wszystkie sloty są zajęte","Przeciągnij plik na slot, który chcesz zastąpić.");
            return [];
        }
        if((skipConflicts?normal.Length:result.Length)<count){
            var add=new TaskDialogButton(T("Dodaj"));
            var cancel=new TaskDialogButton(T("Anuluj"));
            if(ShowPrompt(new TaskDialogPage{
                Caption="VolcaDesk",Heading=T("Brak miejsca na wszystkie pliki"),
                Text=$"{T("Do dodania")}  {result.Length} / {count}\n{T("Pominięte pliki")}  {count-result.Length}",
                Buttons={add,cancel},DefaultButton=cancel,AllowCancel=true,Icon=TaskDialogIcon.Warning
            })!=add)return [];
        }
        return result;
    }
    internal async Task ImportSounds(string[] paths,int destination=-1,bool edited=true){
        if(!CanOrganize || paths.Length==0)return;
        var original=pending;
        var bank=original??Library.Empty();
        var plan=PlanImport(bank,paths.Length,destination);
        if(plan.Length==0 || pending!=original || !CanOrganize)return;
        CancelOpen();
        using var cts=importCancel=new();
        var explorer=Workspace.Explorer;
        var next=bank.CopyForSlots();
        string path="";
        try{
            int done=0;
            foreach(var p in plan){
                path=paths[p.File];
                var current=edited && Clip is {Dirty:true} clip &&
                    string.Equals(clip.FilePath,path,StringComparison.OrdinalIgnoreCase)?clip:null;
                ImportProgress=$"{T("Import")}  {++done}/{plan.Length}   •   Esc";
                explorer.Invalidate();Workspace.Samples.Invalidate();
                var slot=await Task.Run(()=>(current??DiskClip.Read(path,cts.Token)).Render(false),cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                if(IsDisposed || Disposing || !timer.Enabled || pending!=original)return;
                next.Slots[p.Slot]=slot;
            }
            if(original==null)Workspace.SetBank(bank,true);
            ReplaceSlots(next,plan.Select(p=>p.Slot).ToArray());
            Workspace.Samples.Reveal();
            if(plan.Length<paths.Length)Log($"{T("Pominięte pliki")}  {paths.Length-plan.Length}");
        }catch(OperationCanceledException) when(cts.IsCancellationRequested){}
        catch(Exception e){AudioNotice("Nie dodano sampla",Path.GetFileName(path)+"\n"+e.Message);}
        finally{
            importCancel=null;ImportProgress="";
            if(!IsDisposed){
                explorer.Invalidate();Workspace.Samples.Invalidate();Workspace.Patterns.Invalidate();
                Workspace.Wave.Invalidate();Workspace.Editor.Invalidate();Invalidate();
            }
        }
    }
}
