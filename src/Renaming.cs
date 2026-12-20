using System.Text;
namespace VolcaDesk;

sealed class RenameDialog:Form {
    internal readonly TextBox Input=new();
    static int Limit(bool pattern)=>pattern?32:24;
    internal static string? Error(bool pattern,string value){
        if(value.Length>Limit(pattern))return "Nazwa jest za długa.";
        if(value.Any(c=>c is < ' ' or > '~'))return "Tylko znaki ASCII, bez polskich liter.";
        if(!pattern && string.IsNullOrWhiteSpace(value))return "Wpisz nazwę sampla.";
        return null;
    }
    internal RenameDialog(Workspace ws,bool pattern,int index,string current){
        string T(string key)=>ws.T(key);
        SuspendLayout();
        AutoScaleDimensions=new(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=ShowInTaskbar=ShowIcon=false;
        StartPosition=FormStartPosition.CenterParent;
        Text=pattern?$"{T("Nazwa patternu")} {index+1:00}":$"{T("Nazwa sampla")} {index:000}";
        ClientSize=new(398,118);
        Input.Bounds=new(14,14,370,24);
        Input.Text=current;
        Input.AccessibleName=Text;
        var hint=new Label{Bounds=new(14,44,300,23)};
        var count=new Label{Bounds=new(314,44,70,23),TextAlign=ContentAlignment.TopRight};
        var ok=new Button{Text=T("Zastosuj"),Bounds=new(186,74,96,30),DialogResult=DialogResult.OK};
        var cancel=new Button{Text=T("Anuluj"),Bounds=new(288,74,96,30),DialogResult=DialogResult.Cancel};
        Controls.AddRange([Input,hint,count,ok,cancel]);
        AcceptButton=ok;
        CancelButton=cancel;
        void ValidateName(){
            string? error=Error(pattern,Input.Text);
            count.Text=$"{Input.Text.Length} / {Limit(pattern)}";
            hint.Text=T(error??"Tylko znaki ASCII, bez polskich liter.");
            hint.ForeColor=error==null?SystemColors.ControlText:Color.Firebrick;
            ok.Enabled=error==null && Input.Text.TrimEnd()!=current;
        }
        Input.TextChanged+=(_,_)=>ValidateName();
        Shown+=(_,_)=>Input.SelectAll();
        ValidateName();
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
