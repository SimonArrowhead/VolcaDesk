namespace VolcaDesk;

sealed record BankDifference(string Position,string Description);

sealed record BankConflict(string Path,Library Local,byte[] FileHash,List<BankDifference> Items){
    internal static List<BankDifference> Differences(Library local,Library device,UiLanguage language=UiLanguage.Polish){
        string T(string key)=>UiText.Translate(language,key);
        string Caption(Slot slot)=>string.IsNullOrWhiteSpace(slot.Name)?T(slot.Caption):slot.Name;
        string Speed(Slot s)=>s.Speed==0?T("domyślna"):$"{s.SpeedRatio:0.0####}×";
        var items=new List<BankDifference>();
        for(int i=0;i<device.Slots.Count;i++){
            var a=local.Slots[i];var b=device.Slots[i];
            if(DeviceChanges.Equal(a,b))continue;
            string description;
            if(a.Pcm.Length==0)description=$"{T("Tylko na Volce")}   •   {Caption(b)} ({DeviceCapacity.Megabytes(b.Pcm.Length)} MB). {T("W pliku slot jest pusty.")}";
            else if(b.Pcm.Length==0)description=$"{T("Tylko w pliku")}   •   {Caption(a)} ({DeviceCapacity.Megabytes(a.Pcm.Length)} MB). {T("Na Volce slot jest pusty.")}";
            else{
                var changes=new List<string>();
                if(a.Name!=b.Name)changes.Add($"{T("Nazwa")} „{Caption(a)}” → „{Caption(b)}”");
                if(a.Pcm.Length!=b.Pcm.Length)
                    changes.Add($"{T("Rozmiar nagrania")} {a.Pcm.Length/1_000_000m:0.000###} → {b.Pcm.Length/1_000_000m:0.000###} MB");
                else if(!a.Pcm.AsSpan().SequenceEqual(b.Pcm)){
                    int offset=0;
                    while(a.Pcm[offset]==b.Pcm[offset])offset++;
                    changes.Add($"{T("Inny dźwięk od")} {(offset/2)*1000d/Slot.SampleRate:0.###} ms");
                }
                if(a.Level!=b.Level)changes.Add($"{T("Poziom")} {a.Level*100d/65535:0.###}% → {b.Level*100d/65535:0.###}%");
                if(a.Speed!=b.Speed)changes.Add($"{T("Prędkość")} {Speed(a)} → {Speed(b)}");
                description=(a.Name==b.Name?Caption(a)+"   •   ":"")+string.Join("   •   ",changes);
            }
            items.Add(new($"{T("Sampel")} {i:000}",description));
        }
        for(int i=0;i<device.Patterns.Count;i++){
            var a=local.Patterns[i];var b=device.Patterns[i];
            if(a.AsSpan().SequenceEqual(b))continue;
            var changes=new List<string>();
            if(Library.PatternEmpty(a))changes.Add(T("Tylko na Volce"));
            else if(Library.PatternEmpty(b))changes.Add(T("Tylko w pliku"));
            if(local.PatternName(i)!=device.PatternName(i))
                changes.Add($"{T("Nazwa")} „{local.PatternName(i)}” → „{device.PatternName(i)}”");
            if(local.ActiveSteps(i)!=device.ActiveSteps(i))changes.Add(T("Inne aktywne kroki"));
            var tracks=Enumerable.Range(0,10).Where(t=>!a.AsSpan(Library.PartOffset(t),768)
                .SequenceEqual(b.AsSpan(Library.PartOffset(t),768))).Select(t=>$"{t+1:00}").ToArray();
            if(tracks.Length>0)changes.Add(T("Zmienione tracki ")+string.Join(", ",tracks));
            if(changes.Count==0)changes.Add(T("Inne dane patternu"));
            items.Add(new($"Pattern {i+1:00}",string.Join("   •   ",changes)));
        }
        return items;
    }
}

sealed partial class Desk {
    internal Func<BankConflictDialog,DialogResult> ShowConflict;
    void ResolveConflict(Library bank,BankConflict conflict){
        string summary=$"{T("Różnice względem lokalnego pliku")} ({conflict.Items.Count})";
        Log(summary);
        UpdateInfo(info with{Detail=summary});
        using var dialog=new BankConflictDialog(conflict,Workspace.Language,Workspace.Theme);
        var choice=ShowConflict(dialog);
        if(IsDisposed || !timer.Enabled || !CanSave || pending!=bank || currentCopy!=null)return;
        if(choice==DialogResult.OK)SaveBank(true);
        else if(choice==DialogResult.Yes)SaveBank(overwrite:conflict);
    }
}
