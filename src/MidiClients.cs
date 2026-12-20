using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace VolcaDesk;

// Windows MIDI Services, WindowsMidiServices.idl. Pytamy tylko o raport sesji.
// Wywołanie odbywa się w tle, niezależnie od zablokowanego WinMM.
static class MidiClients {
    [ComImport,Guid("EA264200-3328-49E5-8815-73649A8748BE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITransport {
        void Activate(in Guid iid,[MarshalAs(UnmanagedType.Interface)] out ITracker tracker);
    }
    [ComImport,Guid("194C2746-3AE5-419A-94D9-20416C7DBEFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITracker {
        void Initialize();
        void AddClientSession(Guid id,[MarshalAs(UnmanagedType.LPWStr)] string name);
        void UpdateClientSessionName(Guid id,[MarshalAs(UnmanagedType.LPWStr)] string name);
        void RemoveClientSession(Guid id);
        void GetSessionList([MarshalAs(UnmanagedType.LPWStr)] out string json);
        void Shutdown();
    }
    internal static void Read(UsbHub hub,HubUsage report){
        var softwareDevices=UsbTopology.Present("SWD");
        if(softwareDevices==null)report.Incomplete=true;
        foreach(var id in softwareDevices??[]){
            if(!id.StartsWith(@"SWD\MMDEVAPI\MIDI") && !id.StartsWith(@"SWD\MIDISRV\"))continue;
            if(UsbTopology.Related(id,hub) is string device)report.MidiDevices.Add(device);
        }
        var type=Type.GetTypeFromCLSID(new("2BA15E4E-5417-4A66-85B8-2B2260EFBC84"))!;
        var transport=(ITransport)Activator.CreateInstance(type)!;
        transport.Activate(typeof(ITracker).GUID,out var tracker);
        tracker.Initialize();
        try{
            tracker.GetSessionList(out var json);
            Parse(json,path=>UsbTopology.Endpoint(path,hub),report);
        }finally{tracker.Shutdown();}
    }
    internal static void Parse(string json,Func<string,string?> resolve,HubUsage report){
        using var data=JsonDocument.Parse(json);
        foreach(var session in data.RootElement.GetProperty("sessions").EnumerateArray()){
            if(!session.TryGetProperty("processName",out var process) || process.ValueKind!=JsonValueKind.String)continue;
            var name=Path.GetFileName(process.GetString());
            if(string.IsNullOrWhiteSpace(name) || name.Equals("MidiSrv.exe",StringComparison.OrdinalIgnoreCase))continue;
            if(!session.TryGetProperty("connections",out var connections) || connections.ValueKind!=JsonValueKind.Array)continue;
            foreach(var connection in connections.EnumerateArray()){
                if(!connection.TryGetProperty("endpointId",out var id) || id.ValueKind!=JsonValueKind.String || id.GetString() is not string path)continue;
                if(resolve(path) is string device)report.Add(device,name,true);
            }
        }
    }
}

sealed class HubUsage {
    internal readonly HashSet<string> MidiDevices=new(StringComparer.OrdinalIgnoreCase);
    readonly List<(string Device,string Name,bool Midi)> uses=[];
    internal bool Incomplete;
    internal void Add(string id,string name,bool midi){
        if(midi)MidiDevices.Add(id);
        var clean=new string(name.Where(c=>!char.IsControl(c)).Take(64).ToArray()).Trim();
        if(clean.Length>0)uses.Add((id,clean,midi));
    }
    internal static HubUsage ReadMidi(UsbHub hub){
        var report=new HubUsage();
        try{MidiClients.Read(hub,report);}
        catch(Exception){report.Incomplete=true;}
        return report;
    }
    internal static HubUsage ReadAudio(UsbHub hub){
        var report=new HubUsage();
        try{
            using var enumerator=new MMDeviceEnumerator();
            foreach(var endpoint in enumerator.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Active)){
                using(endpoint){
                    try{
                        string? id=UsbTopology.Related(@"SWD\MMDEVAPI\"+endpoint.ID,hub);
                        if(id==null)continue;
                        var sessions=endpoint.AudioSessionManager.Sessions;
                        for(int i=0;i<sessions.Count;i++){
                            using var session=sessions[i];
                            if(session.State!=AudioSessionState.AudioSessionStateActive || session.IsSystemSoundsSession)continue;
                            try{
                                using var process=Process.GetProcessById((int)session.GetProcessID);
                                report.Add(id,process.ProcessName+".exe",false);
                            }catch(ArgumentException){report.Incomplete=true;}
                        }
                    }catch(COMException){report.Incomplete=true;}
                }
            }
        }catch(Exception){report.Incomplete=true;}
        return report;
    }
    internal void Merge(HubUsage other){
        Incomplete|=other.Incomplete;
        MidiDevices.UnionWith(other.MidiDevices);
        uses.AddRange(other.uses);
    }
    internal string Apps(string id,bool midi)=>string.Join(", ",uses.Where(u=>u.Device==id && u.Midi==midi)
        .Select(u=>u.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase));
    internal string Describe(UsbHub hub,UiLanguage language=UiLanguage.Polish){
        string T(string key)=>UiText.Translate(language,key);
        var lines=new List<string>();
        foreach(var peer in hub.Devices){
            var node=peer.Node;
            string midiApps=Apps(node.Id,true),audioApps=Apps(node.Id,false);
            string label=node.Problem==43?(node.Volca?T("Volca (kod 43)"):T("Nieznane urządzenie USB (kod 43)")):peer.Name;
            lines.Add($"Port {peer.PortPath??node.Port.ToString()}  •  {label}");
            if(midiApps.Length!=0)lines.Add(T("Przerwa w MIDI  •  ")+midiApps);
            else if(node.Volca || MidiDevices.Contains(node.Id))lines.Add(T("Przerwa w MIDI. Windows nie wskazał programu."));
            if(audioApps.Length!=0)lines.Add(T("Przerwa w dźwięku  •  ")+audioApps);
            if(midiApps.Length==0 && audioApps.Length==0 && !node.Volca && !MidiDevices.Contains(node.Id))
                lines.Add(T("Brak potwierdzonego przypisania programu."));
            lines.Add("");
        }
        lines.Add(Incomplete?T("Część raportu sesji MIDI lub audio jest niedostępna."):
            T("Lista obejmuje potwierdzone sesje MIDI i audio. Windows może nie pokazać wszystkich programów."));
        return string.Join("\n",lines);
    }
}
