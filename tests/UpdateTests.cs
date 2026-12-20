using System.Net.Http;
namespace VolcaDesk;

static partial class Tests {
    static void UpdateTests(){
        var data="""
            [
              {"tag_name":"v9.9.9","draft":true},
              {"tag_name":"v0.2.9","draft":false},
              {"tag_name":"v0.2.100","draft":false,"prerelease":true,"body":"### Changes\n- Sound\n\n### Zmiany\n- Brzmienie\n[link](file:///no)"},
              {"tag_name":"v0.2.101/other","draft":false},
              {"tag_name":"v0.2.99","draft":false}
            ]
            """u8.ToArray();
        var release=DeskRelease.Parse(data)!;
        Library.Check(release.Page==DeskRelease.Releases+"/tag/v0.2.100" &&
            DeskRelease.Notes(release.Body,UiLanguage.Polish)=="• Brzmienie" &&
            DeskRelease.Notes(release.Body,UiLanguage.German)=="• Sound","Beta, sortowanie wersji, filtr odnośników");
        foreach(var language in Enum.GetValues<UiLanguage>())
            Library.Check(DeskRelease.BundledNotes(language).Contains("• "),"Uzupełnij RELEASES.md dla bieżącej wersji");
        release=release with{Number=new Version(999,0,0)};
        int calls=0,prompts=0;
        string? link=null;
        using var form=new Desk{
            ProbeUsb=(_,_)=>null,
            ReleaseSource=_=>{Interlocked.Increment(ref calls);return Task.FromResult<DeskRelease?>(release);},
            OpenReleasePage=url=>link=url,
            ShowPrompt=page=>{
                prompts++;
                Library.Check(page.Text.Contains("Brzmienie") && page.DefaultButton==page.Cancel && page.Information,"Informacja o wersji");
                return page.Primary!;
            }
        };
        form.Show();Until(()=>link!=null);
        Library.Check(link==release.Page && calls==1 && prompts==1,"Kontrola po uruchomieniu");
        void Check(){
            var task=form.CheckForUpdates();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        }
        form.ReleaseSource=_=>Task.FromResult<DeskRelease?>(new(DeskRelease.Installed,""));
        Check();
        form.ReleaseSource=_=>Task.FromResult<DeskRelease?>(new(new Version(0,1,1),""));
        Check();
        form.ReleaseSource=_=>Task.FromException<DeskRelease?>(new HttpRequestException());
        Check();
        Library.Check(prompts==1,"Starsze lub bieżące wydanie i brak sieci mają nie przerywać pracy");
        // Ręczne sprawdzenie musi pokazać wynik także bez dostępu do GitHuba.
        bool sawOffline=false;
        using var close=new System.Windows.Forms.Timer{Interval=35};
        close.Tick+=(_,_)=>{
            if(Application.OpenForms.OfType<PromptDialog>().FirstOrDefault() is not {} p)return;
            sawOffline=p.AccessibleName=="Nie udało się sprawdzić aktualizacji";
            p.Close();close.Stop();
        };
        form.Workspace.DialogFromMenu("O programie…",about=>{
            close.Start();
            var button=about.Controls.OfType<Button>().Single(b=>b.Text=="Sprawdź aktualizacje");
            button.PerformClick();Until(()=>button.Enabled);
        });
        Library.Check(sawOffline,"Ręczne sprawdzanie z okna O programie");
        form.Close();Until(()=>form.IsDisposed);
        Console.WriteLine("OK version ordering, GitHub prereleases, bundled notes, startup, offline and About button");
    }
}
