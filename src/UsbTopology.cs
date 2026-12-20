using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
namespace VolcaDesk;

enum PortPower { Unknown, Shared, Individual, Fixed }
record UsbNode(string Id,string Parent,uint Port,long Arrival,uint Problem,bool Started){
    public bool Volca=>Id.StartsWith(@"USB\VID_0944&PID_0147\",StringComparison.OrdinalIgnoreCase);
    public bool Healthy=>Started && Problem==0;
    public bool SamePort(UsbNode other)=>Port>0 && Port==other.Port && Parent.Length>0 && Parent==other.Parent;
    public bool Reappeared(UsbNode before)=>Id!=before.Id || Parent!=before.Parent || Port!=before.Port ||
        (Arrival!=0 && before.Arrival!=0 && Arrival!=before.Arrival);
}
record UsbPeer(UsbNode Node,string Name,string? PortPath=null);
record UsbHub(string Id,PortPower Power,UsbPeer[] Devices){
    public bool Matches(UsbHub other)=>Id==other.Id && Power==other.Power && Devices.SequenceEqual(other.Devices);
    public bool Contains(UsbNode target)=>Id==target.Parent && Devices.Count(p=>p.Node==target)==1;
    public bool HasOthers(UsbNode target)=>Devices.Any(p=>p.Node!=target);
}
record UsbView(UsbNode? Device,UsbHub? Hub,bool Multiple=false){
    public bool KnownFault=>Device is {Problem:43};
    public string? Target(bool hub){
        if(Multiple || Device==null)return null;
        if(!hub)return Device.Volca?Device.Id:null;
        return Hub!=null && Hub.Contains(Device) && Hub.Id.StartsWith(@"USB\VID_",StringComparison.OrdinalIgnoreCase)?Hub.Id:null;
    }
    public bool StillMatches(UsbView now,bool hub)=>Target(hub)!=null && Target(hub)==now.Target(hub) &&
        Device==now.Device && (!hub || Hub!.Matches(now.Hub!));
}

// Identyfikator i numer gniazda przechowujemy tylko podczas pracy programu.
static class UsbTopology {
    [StructLayout(LayoutKind.Sequential)]
    readonly record struct Key(Guid Format,uint Id);
    static readonly Guid DeviceKeys=new("A45C254E-DF1C-4EFD-8020-67D146A850E0");
    static readonly Key ArrivalKey=new(new("83da6326-97a6-4088-9453-a1923f573b29"),102);
    static readonly Key BusNameKey=new(new("540b947e-8b40-45bc-a8a2-6a0b894cbda2"),4);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_ID_ListW(string filter,[Out]char[] data,uint len,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Child(out uint child,uint node,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Sibling(out uint sibling,uint node,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_IDW(uint node,[Out]char[] data,uint len,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);
    [DllImport("cfgmgr32.dll",ExactSpelling=true)]
    static extern uint CM_Get_DevNode_PropertyW(uint node,in Key key,out uint type,[Out]byte[] data,ref uint size,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_Interface_PropertyW(string path,in Key key,out uint type,[Out]byte[] data,ref uint size,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_Interface_ListW(ref Guid kind,string instance,[Out]char[] data,uint len,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,nint security,uint disposition,uint flags,nint template);
    [DllImport("kernel32.dll")]
    static extern bool DeviceIoControl(SafeFileHandle h,uint code,byte[] input,int insize,[Out]byte[] output,int outsize,out int bytes,nint overlapped);

    static byte[] Property(uint node,Key key,uint expected,int size){
        var bytes=new byte[size];uint count=(uint)size;
        return CM_Get_DevNode_PropertyW(node,key,out var type,bytes,ref count,0)==0 && type==expected?bytes:new byte[size];
    }
    static string Name(uint node,Key key)=>Encoding.Unicode.GetString(Property(node,key,18,1024)).Split('\0')[0].Trim();
    static string Parent(uint node){
        var id=new char[256];
        return CM_Get_Parent(out var parent,node,0)==0 && CM_Get_Device_IDW(parent,id,(uint)id.Length,0)==0?
            new string(id).TrimEnd('\0').ToUpperInvariant():"";
    }
    internal static string? Endpoint(string path,UsbHub hub){
        var buffer=new byte[1024];uint len=(uint)buffer.Length;
        var key=new Key(new("78C34FC8-104A-4ACA-9EA4-524D52996E57"),256); // DEVPKEY_Device_InstanceId
        if(CM_Get_Device_Interface_PropertyW(path,key,out var type,buffer,ref len,0)!=0 || type!=18)return null;
        string id=Encoding.Unicode.GetString(buffer,0,(int)len).TrimEnd('\0');
        return Related(id,hub);
    }
    internal static string? Related(string id,UsbHub hub){
        for(int i=0;i<12 && id.Length>0;i++){
            var peer=hub.Devices.FirstOrDefault(p=>id.Equals(p.Node.Id,StringComparison.OrdinalIgnoreCase));
            if(peer!=null)return peer.Node.Id;
            if(CM_Locate_DevNodeW(out var node,id,0)!=0)break;
            id=Parent(node);
        }
        return null;
    }
    internal static string[]? Present(string enumerator="USB"){
        var data=new char[65536];
        if(CM_Get_Device_ID_ListW(enumerator,data,(uint)data.Length,0x101)!=0)return null;
        return new string(data).ToUpperInvariant().Split('\0',StringSplitOptions.RemoveEmptyEntries);
    }
    static UsbNode Read(string id,uint node){
        if(CM_Get_DevNode_Status(out var status,out var problem,node,0)!=0)problem=uint.MaxValue;
        return new(id,Parent(node),BitConverter.ToUInt32(Property(node,new(DeviceKeys,30),7,4)),
            BitConverter.ToInt64(Property(node,ArrivalKey,16,8)),problem,(status&8)!=0);
    }
    internal static UsbView? Scan(UsbNode? last=null,bool details=false){
        var ids=Present();
        if(ids==null)return null;
        var matches=ids.Where(id=>id.StartsWith(@"USB\VID_0944&PID_0147\",StringComparison.Ordinal)).ToArray();
        if(matches.Length>1)return new(null,null,true);
        UsbNode? device=null;
        if(matches.Length==1){
            if(CM_Locate_DevNodeW(out var node,matches[0],0)!=0)return null;
            device=Read(matches[0],node);
        }else if(last is {Volca:true}){
            // Kod 43 na sąsiednim gnieździe nie dotyczy Volki. Nigdy nie restartuj nieznanego urządzenia.
            foreach(var id in ids.Where(id=>id.StartsWith(@"USB\VID_0000&PID_0002\",StringComparison.Ordinal))){
                if(CM_Locate_DevNodeW(out var node,id,0)!=0)continue;
                var fault=Read(id,node);
                if(IsPortFault(last,fault)){device=fault;break;}
            }
        }
        if(!details || device==null || device.Port is 0 or >255 || !device.Parent.StartsWith(@"USB\VID_",StringComparison.Ordinal) ||
            CM_Locate_DevNodeW(out var hub,device.Parent,0)!=0 ||
            Name(hub,new(DeviceKeys,6)).ToUpperInvariant() is not ("USBHUB3" or "USBHUB"))return new(device,null);
        var peers=new List<UsbPeer>();
        if(!Children(hub,device.Parent,"",peers,0))return null;
        var direct=peers.Where(p=>p.Node.Parent==device.Parent).ToArray();
        if(direct.Count(p=>p.Node.Port==device.Port)!=1 || !direct.Any(p=>p.Node==device))return null;
        return new(device,new(device.Parent,Power(device.Parent),peers.OrderBy(p=>p.PortPath).ThenBy(p=>p.Node.Id).ToArray()));
    }
    // Odczytuj faktyczne dzieci huba, także za podłączonymi do niego kolejnymi hubami.
    // Błąd wyliczania nie może oznaczać, że wszystkie pozostałe porty są puste.
    static bool Children(uint hub,string parent,string prefix,List<UsbPeer> peers,int depth){
        if(depth>7)return false;
        const uint NoSuchDevNode=0x0d;
        uint result=CM_Get_Child(out uint node,hub,0);
        while(result==0){
            var buffer=new char[256];
            if(CM_Get_Device_IDW(node,buffer,(uint)buffer.Length,0)!=0)return false;
            string id=new string(buffer).TrimEnd('\0').ToUpperInvariant();
            var child=Read(id,node);
            if(child.Parent!=parent || child.Problem==uint.MaxValue || peers.Any(p=>p.Node.Id==id))return false;
            string name=Name(node,BusNameKey);
            if(name=="")name=Name(node,new(DeviceKeys,14));
            if(name=="")name=Name(node,new(DeviceKeys,2));
            var path=prefix+child.Port;
            peers.Add(new(child,name.Length==0?"Urządzenie USB":name,path));
            if(Name(node,new(DeviceKeys,6)).ToUpperInvariant() is "USBHUB3" or "USBHUB")
                if(!Children(node,id,path+".",peers,depth+1))return false;
            result=CM_Get_Sibling(out uint next,node,0);
            node=next;
        }
        return result==NoSuchDevNode;
    }
    internal static bool IsPortFault(UsbNode last,UsbNode now)=>last.Volca && last.SamePort(now) &&
        now.Problem==43 && now.Id.StartsWith(@"USB\VID_0000&PID_0002\",StringComparison.OrdinalIgnoreCase);

    static PortPower Power(string id){
        Guid kind=new("f18a0e88-c30c-11d0-8815-00a0c906bed8");
        char[] path=new char[4096];
        if(CM_Get_Device_Interface_ListW(ref kind,id,path,(uint)path.Length,0)!=0)return PortPower.Unknown;
        var paths=new string(path).Split('\0',StringSplitOptions.RemoveEmptyEntries);
        if(paths.Length!=1)return PortPower.Unknown;
        using var h=CreateFile(paths[0],0x40000000,3,0,3,0,0);
        const uint GetNodeInformation=0x220408;
        var info=new byte[512];
        if(h.IsInvalid || !DeviceIoControl(h,GetNodeInformation,new byte[512],512,info,512,out var n,0)
            || n<12 || info[5]!=0x29 || info[6]==0)return PortPower.Unknown;
        return (BitConverter.ToUInt16(info,7)&3) switch{0=>PortPower.Shared,1=>PortPower.Individual,_=>PortPower.Fixed};
    }
}
