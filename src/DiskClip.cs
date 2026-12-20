using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NAudio.Wave;
namespace VolcaDesk;

sealed class DiskClip(string path,Slot original,int rate,int channels,string codec,string fingerprint) {
    internal readonly string FilePath=path;
    internal readonly Slot Original=original;
    internal readonly int Rate=rate,Channels=channels;
    internal readonly string Codec=codec;
    internal bool Compatible=>Path.GetExtension(FilePath).Equals(".wav",StringComparison.OrdinalIgnoreCase) &&
        Rate==Slot.SampleRate && Channels==1 && Codec=="pcm_s16le";
    internal SampleEdit Edit=new(original);
    internal readonly Stack<SampleEdit> Undo=new();
    internal bool Dirty=>Edit!=new SampleEdit(Original);
    internal Library Preview(SampleEdit edit)=>new(){Slots={edit.Apply(Original)}};
    internal const int Limit=130*Slot.SampleRate*2;
    const int MaxPreview=20*60*Slot.SampleRate*2;
    const string TooLong="Plik jest za duży po konwersji. Edytor otwiera do 20 minut dźwięku. Wybierz krótsze nagranie.";
    internal static bool Supports(string file)=>Path.GetExtension(file).ToLowerInvariant() is
        ".wav" or ".wave" or ".flac" or ".mp3" or ".aif" or ".aiff" or ".m4a" or ".aac" or ".ogg" or ".opus" or ".wma";
    static string SampleName(string file){
        string raw=Path.GetFileNameWithoutExtension(file).Replace('Ł','L').Replace('ł','l').Normalize(NormalizationForm.FormD);
        var name=new string(raw.Where(c=>c is >= ' ' and <= '~').Take(24).ToArray()).Trim();
        return name.Length==0?"Sample":name;
    }
    static string Fingerprint(Stream input,CancellationToken cancel){
        input.Position=0;
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer=new byte[65536];
        int n;
        while((n=input.Read(buffer))>0){cancel.ThrowIfCancellationRequested();sha.AppendData(buffer,0,n);}
        input.Position=0;
        return Convert.ToHexString(sha.GetHashAndReset());
    }
    // Wywołania w wątku roboczym. Tylko lokalne kontenery audio, bez list odtwarzania i połączeń sieciowych.
    static byte[] Run(string program,string file,CancellationToken cancel,params string[] args){
        cancel.ThrowIfCancellationRequested();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        var start=new ProcessStartInfo(program+".exe"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        bool probe=program=="ffprobe";
        if(!probe)foreach(string arg in new[]{"-nostdin","-n","-xerror"})start.ArgumentList.Add(arg);
        foreach(string arg in new[]{"-loglevel","error","-protocol_whitelist","file,pipe","-format_whitelist",
            "wav,aiff,flac,mp3,mov,aac,ogg,asf","-i",file})start.ArgumentList.Add(arg);
        foreach(var arg in args)start.ArgumentList.Add(arg);
        using var proc=new Process{StartInfo=start};
        try{proc.Start();}
        catch(System.ComponentModel.Win32Exception e){
            throw new IOException("Ten format wymaga FFmpeg i ffprobe w ścieżce PATH. Możesz otworzyć WAV mono PCM 16 bit, 31 250 Hz.",e);
        }
        void Stop(){
            try{if(!proc.HasExited)proc.Kill();}
            catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        }
        using var registration=timeout.Token.Register(Stop);
        try{
            var errors=proc.StandardError.ReadToEndAsync();
            var stream=proc.StandardOutput.BaseStream;
            using var output=new MemoryStream();
            int n;byte[] buffer=new byte[65536];
            while((n=stream.Read(buffer))>0){
                Library.Check(output.Length+n<=(probe?65536:MaxPreview),TooLong);
                output.Write(buffer,0,n);
            }
            proc.WaitForExit();
            string errorText=errors.GetAwaiter().GetResult().Trim();
            cancel.ThrowIfCancellationRequested();
            Library.Check(!timeout.IsCancellationRequested,"Przekroczono czas konwersji audio.");
            Library.Check(proc.ExitCode==0,"Nie udało się przetworzyć nagrania. "+errorText[..Math.Min(errorText.Length,300)]);
            return output.ToArray();
        }finally{Stop();proc.WaitForExit();}
    }
    internal sealed class ConversionRequired:Exception;
    internal static DiskClip Read(string file,CancellationToken cancel=default,bool allowConversion=true){
        file=Path.GetFullPath(file);
        Library.Check(Supports(file),"Wybierz plik WAV, FLAC, MP3, AIFF, M4A, AAC, OGG, Opus lub WMA.");
        using var input=File.OpenRead(file);
        Library.Check(input.Length>0,"Pusty plik audio.");
        int rate=Slot.SampleRate,channels=1;
        string codec="pcm_s16le";
        DiskClip Clip(byte[] pcm){
            Library.Check(pcm.Length>0 && pcm.Length%2==0,"Brak kompletnych próbek audio.");
            return new(file,new(SampleName(file),65535,16384,pcm),rate,channels,codec,Fingerprint(input,cancel));
        }
        if(Path.GetExtension(file).Equals(".wav",StringComparison.OrdinalIgnoreCase)){
            using var wav=new WaveFileReader(input);
            var f=wav.WaveFormat;
            if(f.Encoding==WaveFormatEncoding.Pcm && f.Channels==1 && f.SampleRate==Slot.SampleRate && f.BitsPerSample==16){
                Library.Check(wav.Length<=MaxPreview,TooLong);
                byte[] samples=new byte[wav.Length];wav.ReadExactly(samples);
                input.Position=0;
                return Clip(samples);
            }
            input.Position=0;
        }
        if(!allowConversion)throw new ConversionRequired();
        var json=Run("ffprobe",file,cancel,"-select_streams","a","-show_entries","stream=codec_name,sample_rate,channels","-of","json");
        using var doc=JsonDocument.Parse(json);
        var streams=doc.RootElement.GetProperty("streams");
        Library.Check(streams.GetArrayLength()==1,"Wybierz plik z jedną ścieżką audio.");
        var stream=streams[0];
        codec=stream.GetProperty("codec_name").GetString()!;
        rate=int.Parse(stream.GetProperty("sample_rate").GetString()!,CultureInfo.InvariantCulture);
        channels=stream.GetProperty("channels").GetInt32();
        Library.Check(rate>0 && channels>0,"Nieprawidłowy format audio.");
        return Clip(Run("ffmpeg",file,cancel,"-map","0:a:0","-ac","1","-ar","31250","-f","s16le","pipe:1"));
    }
    // Import i eksport WAV korzystają z identycznego sygnału, z wprowadzoną prędkością i poziomem.
    internal Slot Render(bool forVolca=true)=>RenderSlot(Edit.Apply(Original),forVolca);
    internal static Slot RenderSlot(Slot cut,bool forVolca=true){
        long frames=(long)Math.Ceiling(cut.Pcm.Length/(2*cut.SpeedRatio));
        if(!forVolca)Library.Check(frames*2<=MaxPreview,TooLong);
        else Library.Check(frames*2<=Limit,$"Plik po konwersji jest za duży dla Volki. {DeviceCapacity.Excess(frames*2)}. "+
            "Skróć fragment A–B lub zwiększ prędkość.");
        if(cut.Level==65535 && cut.SpeedRatio==1)return cut;
        byte[] bytes=new byte[frames*2];
        var output=MemoryMarshal.Cast<byte,short>(bytes.AsSpan());
        for(int i=0;i<output.Length;i++)
            output[i]=(short)Math.Round(PreviewEngine.Interpolate(cut.Pcm,i*cut.SpeedRatio)*cut.Level/65535d);
        return new(cut.Name,65535,16384,bytes);
    }
    internal DiskClip Save(string target,bool overwrite,CancellationToken cancel=default){
        target=Path.GetFullPath(target);
        Library.Check(overwrite?target.Equals(FilePath,StringComparison.OrdinalIgnoreCase):
            target.EndsWith(".wav",StringComparison.OrdinalIgnoreCase) && !File.Exists(target),
            "Wybierz nową nazwę pliku z rozszerzeniem .wav.");
        string temp=Path.Combine(Path.GetDirectoryName(target)!,Guid.NewGuid().ToString("N")+Path.GetExtension(target));
        using var source=overwrite?File.OpenRead(FilePath):null;
        const string changed="Oryginał zmienił się na dysku. Zapisz osobny WAV dla Volki.";
        if(source!=null)Library.Check(Fingerprint(source,cancel)==fingerprint,changed);
        try{
            if(!overwrite || Compatible){
                SampleEdit.Export(temp,Render(!overwrite).Pcm,1,Slot.SampleRate);
            }else{
                // Zachowaj kanały i częstotliwość źródła. Nie nadpisuj stereo odsłuchem mono.
                var edit=Edit;
                double ratio=edit.Speed==0?1:edit.Speed/16384d;
                string filter=FormattableString.Invariant($"atrim=start={edit.Start/(double)Slot.SampleRate:F9}:end={edit.End/(double)Slot.SampleRate:F9},asetpts=PTS-STARTPTS,asetrate={Math.Round(Rate*ratio)},aresample={Rate},volume={edit.Level/65535d:F9}");
                var args=new List<string>{"-map","0:a:0","-af",filter};
                if(Codec.StartsWith("pcm_",StringComparison.Ordinal) || Codec=="alac")args.AddRange(["-c:a",Codec]);
                if(target.EndsWith(".wave",StringComparison.OrdinalIgnoreCase))args.AddRange(["-f","wav"]);
                args.Add(temp);
                Run("ffmpeg",FilePath,cancel,args.ToArray());
            }
            var result=Read(temp,cancel);
            Library.Check(overwrite?result.Rate==Rate && result.Channels==Channels:result.Compatible,"Nie udało się potwierdzić formatu zapisu.");
            var saved=new DiskClip(target,result.Original with{Name=SampleName(target)},result.Rate,result.Channels,result.Codec,result.Hash);
            cancel.ThrowIfCancellationRequested();
            if(overwrite){
                source!.Dispose();
                using var latest=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                Library.Check(Fingerprint(latest,cancel)==fingerprint,changed);
                File.Replace(temp,target,null);
            }else File.Move(temp,target,false);
            return saved;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    string Hash=>fingerprint;
}
