namespace VolcaDesk;

static class SaveTests {
    // Rzeczywisty plik, ale błąd zapisu po pierwszych kilku kilobajtach ZIP.
    sealed class FullDisk(string path):FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None) {
        void CheckSpace(){
            if(Position>=4096)throw new IOException("ERROR_DISK_FULL",unchecked((int)0x80070070));
        }
        public override void Write(byte[] buffer,int offset,int count){
            CheckSpace();base.Write(buffer,offset,count);
        }
        public override void Write(ReadOnlySpan<byte> buffer){
            CheckSpace();base.Write(buffer);
        }
    }

    public static void Run(Library bank){
        var dir=Directory.CreateTempSubdirectory("VolcaDesk-");
        string target=Path.Combine(dir.FullName,"test.vlcspllib");
        string retry=Path.Combine(dir.FullName,"retry.vlcspllib");
        try{
            try{
                bank.Save(target,tmp=>new FullDisk(tmp));
                throw new Exception("Oczekiwano błędu braku miejsca.");
            }catch(IOException ex) when(ex.InnerException?.Message=="ERROR_DISK_FULL"){
                Library.Check(ex.Message.Contains("Brak miejsca"),"Komunikat o braku miejsca");
            }
            Library.Check(!dir.EnumerateFiles().Any(),"Po błędzie pozostał niepełny zapis.");
            Console.WriteLine("OK simulated disk full during ZIP write, no partial files");

            try{
                bank.Save(target,tmp=>{
                    using var taken=new FileStream(target,FileMode.CreateNew);
                    taken.Write("existing"u8);
                    return new FileStream(tmp,FileMode.CreateNew);
                });
                throw new Exception("Nadpisano plik utworzony podczas zapisu.");
            }catch(IOException){
                Library.Check(File.ReadAllText(target)=="existing","Zmieniono zajęty plik.");
                Library.Check(!dir.EnumerateFiles("*.tmp").Any(),"Pozostał plik tymczasowy.");
            }
            bank.Save(retry);
            using var restored=new Fixture(retry);
            Library.Check(restored.source.Used==bank.Used && restored.source.Size==bank.Size,"Ponowny zapis banku");
            Console.WriteLine("OK concurrent file creation, preserved existing file, retry from memory");
        }finally{
            File.Delete(target);File.Delete(retry);
            dir.Delete();
        }
    }
}
