using System.IO.Compression;
namespace VolcaDesk;

sealed partial class Library {
    sealed partial class BankArchive {
        internal void UpdateEntries(ZipArchive zip,Library previous,Library next){
            void Write(string name,byte[] content){
                var entry=entries.TryGetValue(name,out var old)?old:zip.CreateEntry(name);
                using var output=entry.Open();
                output.SetLength(0);
                output.Write(content);
            }
            // Pobierz metadane PRZED zapisem, żeby zamiana dwóch pozycji nie zgubiła autora ani komentarza.
            var changed=Enumerable.Range(0,200).Where(i=>previous.Slots[i]!=next.Slots[i]).ToArray();
            var metadata=changed.ToDictionary(i=>i,i=>Metadata(samples[i],$"Smpl_{i:000}.smpl","Sample"));
            foreach(int i in changed){
                var slot=next.Slots[i];
                string key=$"Smpl_{i:000}.smpl";
                int original=previous.Slots.FindIndex(s=>s.Identity==slot.Identity);
                var meta=metadata.TryGetValue(original,out var existing)?existing:
                    new System.Xml.Linq.XElement("SampleInformation",
                        new System.Xml.Linq.XElement("Name",slot.Name),new System.Xml.Linq.XElement("Author",""),
                        new System.Xml.Linq.XElement("Comment",""));
                // Dłuższą nazwę z Librariana zachowaj, dopóki użytkownik sam jej nie zmieni.
                if(original>=0 && previous.Slots[original].Name!=slot.Name)meta.SetElementValue("Name",slot.Name);
                meta.SetElementValue("Level",slot.Level);
                meta.SetElementValue("Speed",slot.Speed);
                meta.SetElementValue("Length",slot.Pcm.Length/2);
                meta.SetElementValue("MD5",Sum(slot.Pcm));
                if(slot.Pcm.Length==0){
                    if(entries.TryGetValue(key+"_bin",out var binary))binary.Delete();
                }else if(!previous.Slots[i].Pcm.AsSpan().SequenceEqual(slot.Pcm))Write(key+"_bin",slot.Pcm);
                Write(key+"_info",Xml(meta));
            }
            for(int i=0;i<next.Patterns.Count;i++){
                var pattern=next.Patterns[i];
                if(previous.Patterns[i].AsSpan().SequenceEqual(pattern))continue;
                PatternValid(pattern);
                string key=$"Prog_{i:000}.prog";
                var meta=Metadata(patterns[i],key,"Program");
                if(previous.PatternName(i)!=next.PatternName(i))meta.SetElementValue("Name",next.PatternName(i));
                meta.SetElementValue("MD5",Sum(pattern));
                Write(key+"_bin",pattern);
                Write(key+"_info",Xml(meta));
            }
        }
    }

    // Modyfikujemy kopię archiwum, zachowując m.in. autorów, komentarze i długie nazwy z Librariana.
    internal void UpdateFile(string path,Library previous,byte[]? expectedHash=null){
        const string changed="Plik zmienił się poza VolcaDesk. Nie nadpisano biblioteki.";
        using var source=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        Check(source.Length<=32*1024*1024L+previous.Size,"Za duża biblioteka.");
        // Plik mógł się zmienić, kiedy użytkownik czytał listę różnic.
        if(expectedHash!=null){
            Check(System.Security.Cryptography.SHA256.HashData(source).AsSpan().SequenceEqual(expectedHash),changed);
            source.Position=0;
        }
        using(var archive=new ZipArchive(source,ZipArchiveMode.Read,true))
            Check(new BankArchive(archive).Difference(previous)==null,changed);
        if(SameContents(previous))return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool created=false;
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                created=true;
                source.Position=0;source.CopyTo(output);
                output.Position=0;
                using(var archive=new ZipArchive(output,ZipArchiveMode.Update,true))
                    new BankArchive(archive).UpdateEntries(archive,previous,this);
                output.Flush(true);
                output.Position=0;
                using var verify=new ZipArchive(output,ZipArchiveMode.Read,true);
                Check(new BankArchive(verify).Difference(this)==null,"Błąd weryfikacji zapisanej biblioteki.");
            }
            // Sprawdź również podmianę pliku przez inną aplikację podczas budowania archiwum.
            using var latest=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            source.Position=0;
            Check(source.Length==latest.Length && System.Security.Cryptography.SHA256.HashData(source)
                .AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(latest)),changed);
            File.Replace(temp,path,path+".vdesk.bak");
            created=false;
        }finally{if(created)File.Delete(temp);}
    }
}
