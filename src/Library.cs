using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
namespace VolcaDesk;

record Slot(string Name, int Level, int Speed, byte[] Pcm) {
    // Obiekt pozostaje ten sam przy edycji przez „with” i przenoszeniu między slotami.
    internal object Identity {get;}=new();
    internal const int SampleRate=31250;
    internal double SpeedRatio=>Speed==0?1:Speed/16384d;
    internal double Duration=>Pcm.Length/(2d*SampleRate*SpeedRatio);
    public string Caption=>Pcm.Length==0?"— pusty":string.IsNullOrWhiteSpace(Name)?"(bez nazwy)":Name;
}
readonly record struct Track(int Slot,ushort Steps);
record Report(int Step, string Operation, string Detail, int Used, long Bytes);
sealed partial class Library {
    public readonly List<byte[]> Patterns=[];
    public readonly List<Slot> Slots=[];
    public int Used=>Slots.Count(s=>s.Pcm.Length!=0);
    public long Size=>Slots.Sum(s=>(long)s.Pcm.Length);
    public bool SameContents(Library other){
        if(Slots.Count!=other.Slots.Count || Patterns.Count!=other.Patterns.Count)return false;
        for(int i=0;i<Slots.Count;i++){
            var a=Slots[i];var b=other.Slots[i];
            if(a.Name!=b.Name || a.Level!=b.Level || a.Speed!=b.Speed || !a.Pcm.AsSpan().SequenceEqual(b.Pcm))return false;
        }
        for(int i=0;i<Patterns.Count;i++)
            if(!Patterns[i].AsSpan().SequenceEqual(other.Patterns[i]))return false;
        return true;
    }
    public static void Check(bool ok,string error) { if(!ok) throw new InvalidDataException(error); }
    public static string Name(byte[] raw,int from,int length) {
        var t=Encoding.ASCII.GetString(raw,from,length).Split('\0')[0].TrimEnd();
        return new(t.Select(c=>c<' '?' ':c).ToArray());
    }
    // KORG MIDI Implementation, tabele 1 i 2. Kolejne bity odpowiadają krokom 1–16.
    internal static int PartOffset(int part)=>128+768*part;
    public string PatternName(int index)=>Name(Patterns[index],16,32);
    public ushort ActiveSteps(int index)=>System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(Patterns[index].AsSpan(8));
    public Track GetTrack(int index,int part){
        int pos=PartOffset(part);
        var data=Patterns[index];
        return new(data[pos],System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(pos+2)));
    }
    public static void PatternValid(byte[] d){
        Check(d.Length==7936 && d.AsSpan(0,4).SequenceEqual("PTST"u8) &&
            d.AsSpan(7932).SequenceEqual("PTED"u8),"Nierozpoznany format patternu.");
        for(int i=0;i<10;i++) Check(d[PartOffset(i)]<200,"Błędny numer sampla w patternie.");
    }
    // Pole kontrolne stosowane w formacie pliku KORG.
    static string Sum(byte[] b)=>b.Length==0?"":Convert.ToHexStringLower(MD5.HashData(b));
    static byte[] Xml(XElement node)=>Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\r\n"+node+"\r\n");
    Dictionary<string,byte[]> Entries(){
        Check(Patterns.Count==16 && Slots.Count==200,"Biblioteka jest niepełna.");
        var files=new Dictionary<string,byte[]>();
        var index=new XElement("Contents",new XAttribute("NumProgramData",16),new XAttribute("NumSampleData",200),new XAttribute("NumPresetInformation",0));
        for(int i=0;i<16;i++){
            byte[] data=Patterns[i];PatternValid(data);
            string key=$"Prog_{i:000}.prog";
            files[key+"_bin"]=data;
            files[key+"_info"]=Xml(new XElement("ProgramInformation",
                new XElement("Name",Name(data,16,32)),new XElement("Comment",""),new XElement("MD5",Sum(data))));
            index.Add(new XElement("ProgramData",new XElement("Information",key+"_info"),new XElement("ProgramBinary",key+"_bin")));
        }
        for(int i=0;i<200;i++){
            var s=Slots[i];string key=$"Smpl_{i:000}.smpl";
            if(s.Pcm.Length>0)files[key+"_bin"]=s.Pcm;
            files[key+"_info"]=Xml(new XElement("SampleInformation",
                new XElement("Name",s.Name),new XElement("Author",""),new XElement("Comment",""),
                new XElement("MD5",Sum(s.Pcm)),new XElement("Length",s.Pcm.Length/2),
                new XElement("Level",s.Level),new XElement("Speed",s.Speed)));
            index.Add(new XElement("SampleData",new XElement("Information",key+"_info"),new XElement("SampleBinary",key+"_bin")));
        }
        files["FileInformation.xml"]=Xml(new XElement("KorgMSLibrarian_Data",new XElement("Product","volca sample 2"),index));
        return files;
    }
    public void Save(string path)=>Save(path,tmp=>new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None));

    internal void Save(string path,Func<string,FileStream> create) {
        const int DiskFull=unchecked((int)0x80070070),HandleDiskFull=unchecked((int)0x80070027);
        Check(!File.Exists(path),"Wybierz nową nazwę. Plik już istnieje.");
        var files=Entries();string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool created=false;
        try {
            using(var file=create(tmp)){
                created=true;
                using(var zip=new ZipArchive(file,ZipArchiveMode.Create,leaveOpen:true)){
                    foreach(var (name,bytes) in files){using var stream=zip.CreateEntry(name).Open();stream.Write(bytes);}
                }
                file.Flush(flushToDisk:true);
                file.Position=0;
                using var copy=new ZipArchive(file,ZipArchiveMode.Read,leaveOpen:true);
                Check(copy.Entries.Count==files.Count,"Niepełne archiwum.");
                foreach(var (name,bytes) in files){
                    var e=copy.GetEntry(name)??throw new InvalidDataException("Brakuje "+name);
                    Check(e.Length==bytes.Length,"Błędny rozmiar elementu "+name);
                    using var s=e.Open(); byte[] check=new byte[bytes.Length];s.ReadExactly(check);
                    Check(check.AsSpan().SequenceEqual(bytes),"Weryfikacja kopii nie powiodła się.");
                }
            }
            File.Move(tmp,path,overwrite:false);
            created=false;
        }catch(IOException ex) when(ex.HResult is DiskFull or HandleDiskFull){
            throw new IOException("Brak miejsca na dysku. Zwolnij miejsce lub wybierz inny dysk. Biblioteka jest w pamięci.",ex);
        }finally{if(created)File.Delete(tmp);}
    }
}
