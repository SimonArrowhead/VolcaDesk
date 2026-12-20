using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace VolcaDesk;

sealed record DeskRelease(Version Number,string Body) {
    internal const string Releases="https://github.com/SimonArrowhead/VolcaDesk/releases";
    internal string Page=>Releases+"/tag/v"+Number;
    internal static readonly Version Installed=Version.Parse(Desk.VersionNumber);
    internal static string BundledNotes(UiLanguage language){
        using var stream=typeof(DeskRelease).Assembly.GetManifestResourceStream("VolcaDesk.RELEASES.md")!;
        using var reader=new StreamReader(stream);
        string text=reader.ReadToEnd().ReplaceLineEndings("\n");
        string section=text.Split("\n## "+Installed+"\n",2).ElementAtOrDefault(1)?.Split("\n## ",2)[0]??"";
        return Notes(section,language);
    }
    // Render only plain text. A release body can never choose the URL or run a command.
    internal static string Notes(string body,UiLanguage language){
        string[] lines=body.ReplaceLineEndings("\n").Split('\n');
        string Section(string heading){
            int start=Array.FindIndex(lines,s=>s.Trim()=="### "+heading);
            if(start<0)return "";
            return string.Join("\n",lines.Skip(start+1).TakeWhile(s=>!s.StartsWith('#'))).Trim();
        }
        string text=language==UiLanguage.Polish?Section("Zmiany"):"";
        if(text=="")text=Section("Changes");
        if(text=="")text=body;
        var list=new List<string>();
        int length=0;
        foreach(string raw in text.ReplaceLineEndings("\n").Split('\n')){
            string s=raw.Trim();
            if(s=="" || s.StartsWith("## VolcaDesk") || s.Contains("](") || s.StartsWith("<!--"))continue;
            s=s.TrimStart('#',' ').Replace("**","").Replace("`","");
            if(s.StartsWith("- ") || s.StartsWith("* "))s="• "+s[2..];
            if((length+=s.Length)>3500){list.Add("…");break;}
            list.Add(s);
        }
        return string.Join("\n\n",list);
    }
    internal static DeskRelease? Parse(byte[] data){
        using var json=JsonDocument.Parse(data);
        if(json.RootElement.ValueKind!=JsonValueKind.Array)throw new InvalidDataException();
        DeskRelease? latest=null;
        foreach(var entry in json.RootElement.EnumerateArray()){
            if(entry.ValueKind!=JsonValueKind.Object || !entry.TryGetProperty("draft",out var draft) ||
                draft.ValueKind!=JsonValueKind.False || !entry.TryGetProperty("tag_name",out var tag) ||
                tag.ValueKind!=JsonValueKind.String)continue;
            string name=tag.GetString()!;
            if(!name.StartsWith('v') || !Version.TryParse(name.AsSpan(1),out var version) ||
                version.Build<0 || version.Revision>=0 || name!="v"+version || latest?.Number>=version)continue;
            string body=entry.TryGetProperty("body",out var notes) && notes.ValueKind==JsonValueKind.String?notes.GetString()!:"";
            latest=new(version,body);
        }
        return latest;
    }
    internal static async Task<DeskRelease?> Fetch(CancellationToken token){
        // Wydania beta są oznaczone jako prerelease, więc endpoint /latest je pomija.
        using var client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){
            Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=1024*1024
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("VolcaDesk");
        var data=await client.GetByteArrayAsync("https://api.github.com/repos/SimonArrowhead/VolcaDesk/releases?per_page=20",token)
            .ConfigureAwait(false);
        return Parse(data);
    }
}

sealed partial class Desk {
    internal Func<CancellationToken,Task<DeskRelease?>>? ReleaseSource;
    readonly CancellationTokenSource updatesStop=new();
    Task<DeskRelease?>? lookup;
    int updateRequest;
    internal Action<string> OpenReleasePage=uri=>Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
    internal async Task CheckForUpdates(DeskDialog? about=null){
        bool automatic=about==null;
        var token=updatesStop.Token;
        int request=++updateRequest;
        DeskRelease? latest=null;
        var job=lookup??=Task.Run(()=> (ReleaseSource??DeskRelease.Fetch)(token),token);
        try{latest=await job;}
        catch(Exception e) when(e is HttpRequestException or OperationCanceledException or JsonException or IOException or InvalidDataException or InvalidOperationException){}
        finally{if(lookup==job)lookup=null;}
        if(request!=updateRequest || token.IsCancellationRequested || IsDisposed || about?.IsDisposed==true)return;
        bool newer=latest!=null && latest.Number>DeskRelease.Installed;
        if(automatic){
            if(!newer)return;
            // Przy starcie z dwukliku pierwszeństwo ma pytanie o otwarcie pliku.
            while(!IsDisposed && !token.IsCancellationRequested && request==updateRequest &&
                (!Enabled || checkingRequests || requestedLibraries.Count!=0 || InProgress || Importing ||
                WindowState==FormWindowState.Minimized || Application.OpenForms.Cast<Form>().Any(f=>f.Modal)))
                await Task.Delay(200);
            if(IsDisposed || token.IsCancellationRequested || request!=updateRequest)return;
        }
        var language=Workspace.Language;
        string notes=newer?DeskRelease.Notes(latest!.Body,language):DeskRelease.BundledNotes(language);
        string title=newer?T("Dostępna wersja")+" "+latest!.Number:
            latest==null?T("Nie udało się sprawdzić aktualizacji"):T("Brak nowszej wersji");
        var visit=new PromptButton(T("Wydania na GitHubie"));
        var cancel=new PromptButton(T(newer?"Później":"Zamknij"));
        var page=new PromptPage{
            Caption="VolcaDesk",Heading=title,Information=true,
            Text=T("Zainstalowano")+"   "+DeskDialog.Release+"\n\n"+T("Lista zmian")+"   "+
                (newer?latest!.Number:DeskRelease.Installed)+"\n\n"+(notes==""?T("Zobacz opis wydania na GitHubie."):notes),
            Buttons={visit,cancel},DefaultButton=cancel,Primary=visit
        };
        if((about==null?ShowPrompt(page):PromptDialog.Ask(about,Workspace,page))!=visit)return;
        string url=newer?latest!.Page:DeskRelease.Releases;
        try{OpenReleasePage(url);}
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException){
            PromptDialog.Ask(about as Form??this,Workspace,new PromptPage{
                Heading=T("Wydania na GitHubie"),Text=url,Buttons={PromptButton.OK}
            });
        }
    }
}
