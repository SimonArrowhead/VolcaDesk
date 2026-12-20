using System.Text;
namespace VolcaDesk;

sealed class RenameDialog:SkinnedDialog {
    internal readonly TextBox Input=new();
    static int Limit(bool pattern)=>pattern?32:24;
    internal static string? Error(bool pattern,string value){
        if(value.Length>Limit(pattern))return "Nazwa jest za długa.";
        if(value.Any(c=>c is < ' ' or > '~'))return "Tylko znaki ASCII, bez polskich liter.";
        if(!pattern && string.IsNullOrWhiteSpace(value))return "Wpisz nazwę sampla.";
        return null;
    }
    internal RenameDialog(Workspace ws,bool pattern,int index,string current):base(ws.Theme,ws.Language){
        string T(string key)=>ws.T(key);
        SuspendLayout();
        Text=pattern?$"{T("Nazwa patternu")} {index+1:00}":$"{T("Nazwa sampla")} {index:000}";
        ClientSize=new(430,136);
        Input.Bounds=new(16,16,398,28);
        Input.Font=HeadingFont;
        Input.Text=current;
        Input.AccessibleName=Text;
        var hint=new Label{Bounds=new(16,49,326,34)};
        var count=new Label{Bounds=new(344,49,70,23),ForeColor=Skin.Muted,TextAlign=ContentAlignment.TopRight};
        var ok=new DeckKey(Skin,true){Text=T("Zastosuj"),Font=Strong,Bounds=new(292,88,122,32),DialogResult=DialogResult.OK};
        var cancel=new DeckKey(Skin){Text=T("Anuluj"),Bounds=new(16,88,105,32),DialogResult=DialogResult.Cancel};
        Controls.AddRange([Input,hint,count,ok,cancel]);
        AcceptButton=ok;
        CancelButton=cancel;
        void ValidateName(){
            string? error=Error(pattern,Input.Text);
            count.Text=$"{Input.Text.Length} / {Limit(pattern)}";
            hint.Text=T(error??"Tylko znaki ASCII, bez polskich liter.");
            hint.ForeColor=error==null?Skin.Muted:Skin.Alert;
            ok.Enabled=error==null && Input.Text.TrimEnd()!=current;
        }
        Input.TextChanged+=(_,_)=>ValidateName();
        Shown+=(_,_)=>Input.SelectAll();
        ValidateName();
        Frame(Text);
        ResumeLayout();
    }
}

sealed partial class Desk {
    string? CurrentName(bool pattern,int index){
        if(!CanOrganize || pending==null || Audio.Scrubbing || index<0)return null;
        if(pattern)return index<pending.Patterns.Count?pending.PatternName(index):null;
        return index<pending.Slots.Count && pending.Slots[index].Pcm.Length>0?pending.Slots[index].Name:null;
    }
    internal void AskName(DeckWindow owner,bool pattern,int index){
        if(CurrentName(pattern,index) is not {} current)return;
        var original=pending;
        using var dialog=new RenameDialog(Workspace,pattern,index,current);
        if(dialog.ShowDialog(owner)==DialogResult.OK && pending==original)SetName(pattern,index,dialog.Input.Text);
    }
    internal void SetName(bool pattern,int index,string value){
        if(pending==null || CurrentName(pattern,index) is not {} current || RenameDialog.Error(pattern,value)!=null)return;
        string name=value.TrimEnd();
        if(name==current)return;
        if(pattern){
            byte[] data=pending.Patterns[index].ToArray();
            data.AsSpan(16,32).Clear();
            Encoding.ASCII.GetBytes(name,data.AsSpan(16,32));
            EditPattern(index,data);
            return;
        }
        RememberLibrary(new RenameStep(index,current));
        RenameSample(index,name);
    }
    void RenameSample(int index,string name){
        var next=pending!.Changed(index,pending.Slots[index] with{Name=name});
        Workspace.Wave.RenameSlot(index,name);
        CommitName(next,false,index);
    }
    void CommitName(Library next,bool pattern,int index){
        Audio.UpdateNames(pending!,next);
        pending=next;currentCopy=null;error=false;
        Workspace.Samples.UpdateBank(next);
        Workspace.Patterns.SetBank(next);
        RefreshChanges();
        string label=pattern?$"Pattern {index+1:00}":$"{T("Sampel")} {index:000}";
        UpdateInfo(new(216,"EDYCJA",$"{label}   •   {T("Ctrl+S zapisuje bibliotekę.")}",next.Used,next.Size));
        if(savedBank!=null && next.SameContents(savedBank))_=MatchCopy(next,workingPath);
    }
}

sealed partial class PreviewEngine {
    // Odsłuch może dotyczyć pliku z Eksploratora, niezależnego od edytowanego banku.
    internal void UpdateNames(Library previous,Library next){
        lock(gate){if(bank==previous)bank=next;}
    }
}
