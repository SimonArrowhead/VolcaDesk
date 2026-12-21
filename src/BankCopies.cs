using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
namespace VolcaDesk;

sealed partial class Library {
    // Klucz wybiera lokalną ścieżkę. O zgodności decyduje osobny odczyt archiwum.
    internal string CopyKey(){
        using var sha=SHA256.Create();
        using var stream=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write);
        using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
        foreach(var s in Slots){
            writer.Write(s.Name);writer.Write(s.Level);writer.Write(s.Speed);
            writer.Write(s.Pcm.Length);writer.Write(s.Pcm);
        }
        foreach(var pattern in Patterns)writer.Write(pattern);
        writer.Flush();stream.FlushFinalBlock();
        return Convert.ToHexStringLower(sha.Hash!);
    }

    // Weryfikacja i aktualizacja pliku używają tego samego spisu KORG.
    sealed partial class BankArchive {
        readonly Dictionary<string,ZipArchiveEntry> entries;
        readonly XElement[] samples,patterns;
        internal BankArchive(ZipArchive zip){
            Check(zip.Entries.Count is >=233 and <=433,"Niepełna biblioteka.");
            entries=zip.Entries.ToDictionary(e=>e.FullName,StringComparer.Ordinal);
            var manifest=Info("FileInformation.xml","KorgMSLibrarian_Data");
            var index=manifest.Element("Contents");
            Check((string?)manifest.Element("Product")=="volca sample 2" && index!=null &&
                (int?)index.Attribute("NumProgramData")==16 && (int?)index.Attribute("NumSampleData")==200,
                "To nie jest pełna biblioteka volca sample 2.");
            samples=index!.Elements("SampleData").ToArray();
            patterns=index.Elements("ProgramData").ToArray();
            Check(samples.Length==200 && patterns.Length==16,"Brak pozycji w spisie biblioteki.");
        }
        byte[] Bytes(string name,int max){
            Check(entries.TryGetValue(name,out var entry) && entry.Length<=max,"Brak lub błędny rozmiar elementu.");
            byte[] data=new byte[entry!.Length];
            using var source=entry.Open();
            source.ReadExactly(data);
            Check(source.ReadByte()==-1,"Niepoprawna długość danych.");
            return data;
        }
        XElement Info(string name,string root){
            using var input=new MemoryStream(Bytes(name,128*1024),false);
            using var reader=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
            var info=XElement.Load(reader);
            Check(info.Name==root,"Niepoprawne metadane.");
            return info;
        }
        XElement Metadata(XElement item,string prefix,string type){
            Check((string?)item.Element("Information")==prefix+"_info" &&
                (string?)item.Element(type+"Binary")==prefix+"_bin","Niepoprawny spis plików.");
            return Info(prefix+"_info",type+"Information");
        }
        static bool ValidSum(XElement info,byte[] data)=>
            string.Equals((string?)info.Element("MD5"),Sum(data),StringComparison.OrdinalIgnoreCase);
        // Sprawdź również elementy po pierwszej różnicy. Uszkodzony plik nie może być
        // przedstawiony jako druga wersja, którą można nadpisać.
        internal Library Read(Library? bank){
            var local=new Library();
            long remaining=bank==null?MaxLocalBytes:32*1024*1024L+bank.Size;
            for(int i=0;i<200;i++){
                string key=$"Smpl_{i:000}.smpl";
                var meta=Metadata(samples[i],key,"Sample");
                int frames=(int?)meta.Element("Length")??-1;
                Check(frames>=0 && frames*2L<=remaining && frames<=int.MaxValue/2,"Niepoprawna długość sampla.");
                int length=frames*2;
                remaining-=length;
                string binary=key+"_bin";
                if(length==0)Check(!entries.ContainsKey(binary),"Pusty slot zawiera dane.");
                byte[] audio=length==0?[]:Bytes(binary,length);
                Check(audio.Length==length && ValidSum(meta,audio),"Błędna długość lub suma kontrolna sampla.");
                string name=(string?)meta.Element("Name")??throw new InvalidDataException("Brak nazwy sampla.");
                // Tabela 4 KORG. Instrument przekazuje tylko 24 znaki ASCII.
                name=name[..Math.Min(name.Length,24)].TrimEnd(' ');
                var received=bank?.Slots[i]??EmptySlot();
                Slot slot;
                if(length==0)slot=EmptySlot();
                else{
                    int level=(int?)meta.Element("Level")??-1,speed=(int?)meta.Element("Speed")??-1;
                    Check(level is >=0 and <=65535 && speed is >=0 and <=65535,"Niepoprawne ustawienia sampla.");
                    // Ta sama nazwa w tym samym slocie pozwala zachować opis z Librariana przy aktualizacji.
                    slot=name==received.Name?received with{Level=level,Speed=speed,Pcm=audio}:new(name,level,speed,audio);
                }
                local.Slots.Add(DeviceChanges.Equal(received,slot)?received:slot);
            }
            for(int i=0;i<16;i++){
                string key=$"Prog_{i:000}.prog";
                var meta=Metadata(patterns[i],key,"Program");
                var pattern=Bytes(key+"_bin",7936);
                PatternValid(pattern);
                Check(ValidSum(meta,pattern),"Błędna suma kontrolna patternu.");
                local.Patterns.Add(pattern);
            }
            Check(entries.Count==233+local.Used,"Niespójna zawartość biblioteki.");
            return local;
        }
        internal string? Difference(Library bank)=>Read(bank).SameContents(bank)?null:"Inna zawartość biblioteki.";
    }
    // Biblioteka robocza może przekroczyć pojemność instrumentu. Ogranicz też rozmiar po rozpakowaniu.
    const long MaxLocalBytes=256L*1024*1024;
    internal static Library OpenFile(string path){
        Check(path.EndsWith(".vlcspllib",StringComparison.OrdinalIgnoreCase),"Niepoprawne rozszerzenie biblioteki.");
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        Check(file.Length<=MaxLocalBytes+1024*1024,"Za duża biblioteka.");
        using var zip=new ZipArchive(file,ZipArchiveMode.Read);
        return new BankArchive(zip).Read(null);
    }
    internal BankConflict? CompareFile(string path,UiLanguage language=UiLanguage.Polish){
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        Check(file.Length<=32*1024*1024L+Size,"Za duża biblioteka.");
        Library local;
        using(var zip=new ZipArchive(file,ZipArchiveMode.Read,true))local=new BankArchive(zip).Read(this);
        if(local.SameContents(this))return null;
        file.Position=0;
        return new(path,local,SHA256.HashData(file),BankConflict.Differences(local,this,language));
    }
    internal string? Difference(string path)=>CompareFile(path)?.Items[0].Position;
}

sealed record CopyResult(string? Path,string? Message,BankConflict? Conflict=null);

sealed class BankCopies {
    internal static string DefaultFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VolcaDesk","banks");
    internal string? Folder;
    readonly System.Collections.Concurrent.ConcurrentDictionary<string,string> recent=new();
    internal static bool FileError(Exception e)=>e is IOException or InvalidDataException or UnauthorizedAccessException or
        ArgumentException or NotSupportedException or XmlException or FormatException or OverflowException or
        InvalidOperationException or CryptographicException or System.Security.SecurityException;

    internal bool Remember(Library bank,string path){
        string key=bank.CopyKey();
        recent[key]=path;
        if(Folder==null)return true;
        try{
            string link=Path.Combine(Folder,key+".txt");
            string temp=link+"."+Guid.NewGuid().ToString("N")+".tmp";
            Directory.CreateDirectory(Folder);
            try{
                File.WriteAllText(temp,path);
                File.Move(temp,link,true);
                return true;
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }catch(Exception e) when(FileError(e)){return false;}
    }

    CopyResult CheckFile(Library bank,string? selected,UiLanguage language){
        try{
            string? path=selected;
            if(path==null){
                string key=bank.CopyKey();
                if(!recent.TryGetValue(key,out path)){
                    if(Folder==null)return new(null,null);
                    string link=Path.Combine(Folder,key+".txt");
                    if(!File.Exists(link))return new(null,null);
                    using var file=new FileStream(link,FileMode.Open,FileAccess.Read,FileShare.Read);
                    Library.Check(file.Length is >0 and <=131072,"Błędna ścieżka kopii.");
                    using var reader=new StreamReader(file);
                    path=reader.ReadToEnd();
                }
            }
            Library.Check(Path.IsPathFullyQualified(path) && path.EndsWith(".vlcspllib",StringComparison.OrdinalIgnoreCase),
                "Błędna ścieżka kopii.");
            var conflict=bank.CompareFile(path,language);
            return conflict==null?new(path,null):new(null,"Lokalna biblioteka różni się od pobranej.",conflict);
        }catch(Exception e) when(e is FileNotFoundException or DirectoryNotFoundException){
            return new(null,"Nie znaleziono zapisanej kopii.");
        }catch(Exception e) when(FileError(e)){
            return new(null,"Nie można potwierdzić zgodności pliku.");
        }
    }

    internal async Task<CopyResult> Compare(Library bank,string? selected=null,UiLanguage language=UiLanguage.Polish){
        if(selected==null && Folder==null && recent.IsEmpty)return new(null,null);
        try{
            return await Task.Run(()=>CheckFile(bank,selected,language)).WaitAsync(TimeSpan.FromSeconds(4));
        }catch(TimeoutException){
            return new(null,"Dysk nie odpowiedział na czas.");
        }
    }
}

sealed partial class Desk {
    // Po edycji currentCopy traci zgodność, ale Zapisz ma nadal trafiać do tej samej biblioteki.
    string? workingPath;
    Library? savedBank;
    void AttachFile(Library? bank,string? path){
        savedBank=bank;
        workingPath=currentCopy=path;
        if(path!=null)RememberLibraryPath(path);
    }
    Library? checkingCopy;
    bool comparing=>checkingCopy!=null && checkingCopy==pending;

    void RememberCopy(Library bank,string path){
        AttachFile(bank,path);
        if(!Copies.Remember(bank,path))
            Log("Plik jest zgodny, ale nie udało się zapamiętać ścieżki na następne uruchomienie.");
    }

    async Task MatchCopy(Library bank,string? selected=null){
        var prior=currentCopy;
        var report=info;
        checkingCopy=bank;
        try{
            var result=await Copies.Compare(bank,selected,Workspace.Language);
            if(IsDisposed || !timer.Enabled || Busy || pending!=bank || currentCopy!=prior)return;
            if(selected==null && result.Conflict is {} conflict){
                ResolveConflict(bank,conflict);
                return;
            }
            string? message=result.Message;
            if(result.Path is string path){
                if(selected!=null)RememberCopy(bank,path);
                else AttachFile(bank,path);
                message=null;
            }else if(selected!=null && string.Equals(prior,selected,StringComparison.OrdinalIgnoreCase))
                AttachFile(null,null);
            if(message!=null)Log(message);
            // Nie zastępuj późniejszego komunikatu o zapisie ani widoku trwającego odsłuchu.
            if(ReferenceEquals(info,report) && (message!=null || report.Operation!="EDYCJA")){
                if(selected!=null && Audio.Head.State==Transport.Stopped)preview=false;
                UpdateInfo(info with{Detail=message??""});
            }else Invalidate();
        }finally{if(checkingCopy==bank)checkingCopy=null;}
    }
}
