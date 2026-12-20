using System.Text.Json;
using System.Text.Json.Serialization;

namespace VolcaDesk;

sealed record Settings(Settings.Diagnostics? Debug=null) {
    public sealed record Diagnostics(bool VerifySampleReads=false,bool EnableMidiReleaseShortcut=false);
    const string FileName="VolcaDesk.config.json";
    static readonly JsonSerializerOptions Options=new(){
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
    };

    // Odczytaj raz na pobranie, żeby wszystkie sloty miały ten sam tryb.
    public static Diagnostics ReadDebug(string? path=null){
        try{
            using var file=File.OpenRead(path??Path.Combine(AppContext.BaseDirectory,FileName));
            var settings=JsonSerializer.Deserialize<Settings>(file,Options)??throw new JsonException();
            return settings.Debug??new();
        }catch(FileNotFoundException){
            return new();
        }catch(JsonException ex){
            throw new InvalidDataException($"Sprawdź {FileName}. Opcje debug.verifySampleReads i debug.enableMidiReleaseShortcut przyjmują true lub false.",ex);
        }
    }
}
