using System.Buffers.Binary;
using System.Text;
namespace VolcaDesk;

// Jeden dźwięk perkusyjny rozpoznajemy po ścieżce pliku, kanale oraz numerze nuty.
readonly record struct MidiKey(int Track,int Channel,int Note);
sealed record MidiLane(MidiKey Key,string Name,ushort Mask,int Count,int Rounded){
    internal int Merged=>Count-System.Numerics.BitOperations.PopCount(Mask);
    public override string ToString()=>$"{Key.Track:00} / {Key.Channel:00} / {Key.Note:000}   {Name}";
}
sealed record MidiPage(long Start,MidiLane[] Lanes){
    public override string ToString()=>$"{Start+1} – {Start+16}";
}
sealed record MidiPattern(long Steps,MidiPage[] Pages,int Hits){
    internal const string ExportHelp="Wyeksportuj rytm jako MIDI (.mid) typu 0 lub 1 z podziałem PPQN. W FL Studio użyj Piano roll → File → Export as MIDI file.";
    internal const string Invalid="Nieprawidłowy lub niekompletny plik MIDI.";
    internal const string Large="Za duży plik MIDI. Wyeksportuj krótszy fragment.";
    internal static MidiPattern Read(string path,CancellationToken cancel){
        if(Path.GetExtension(path).ToLowerInvariant() is not (".mid" or ".midi"))throw new InvalidDataException(ExportHelp);
        using var file=File.OpenRead(path);
        Library.Check(file.Length<=8_000_000,Large);
        byte[] bytes=new byte[file.Length];
        file.ReadExactly(bytes);
        return Parse(bytes,cancel);
    }

    // Standard MIDI File. Każdy odczyt musi mieścić się w granicach bieżącego fragmentu MTrk.
    ref struct Reader(ReadOnlySpan<byte> bytes){
        ReadOnlySpan<byte> rest=bytes;
        internal bool End=>rest.IsEmpty;
        internal ReadOnlySpan<byte> Take(int length){
            Library.Check((uint)length<=rest.Length,Invalid);
            var result=rest[..length];rest=rest[length..];return result;
        }
        internal int Byte()=>Take(1)[0];
        internal int Word()=>BinaryPrimitives.ReadUInt16BigEndian(Take(2));
        internal ReadOnlySpan<byte> Chunk()=>Take(BinaryPrimitives.ReadInt32BigEndian(Take(4)));
        internal int Variable(){
            int value=0;
            for(int i=0;i<4;i++){
                int b=Byte();
                value=(value<<7)|(b&127);
                if(b<128)return value;
            }
            throw new InvalidDataException(Invalid);
        }
    }

    internal static MidiPattern Parse(ReadOnlySpan<byte> file,CancellationToken cancel=default){
        var input=new Reader(file);
        Library.Check(input.Take(4).SequenceEqual("MThd"u8),ExportHelp);
        var header=new Reader(input.Chunk());
        int format=header.Word(),tracks=header.Word(),ppq=header.Word();
        Library.Check(format<=1 && ppq is >0 and <32768,ExportHelp);
        Library.Check(tracks>0 && (format!=0 || tracks==1),Invalid);
        Library.Check(tracks<=512,Large);
        var notes=new List<(long Step,MidiKey Key,bool Rounded)>();
        var names=new string[tracks];
        long length=0;
        for(int track=0;track<tracks;track++){
            Library.Check(input.Take(4).SequenceEqual("MTrk"u8),Invalid);
            var stream=new Reader(input.Chunk());
            long ticks=0;
            int running=0;
            names[track]="";
            while(true){
                cancel.ThrowIfCancellationRequested();
                ticks+=stream.Variable();
                int first=stream.Byte();
                if(first==255){
                    running=0;
                    int type=stream.Byte();
                    var data=stream.Take(stream.Variable());
                    if(type==0x2f){
                        Library.Check(data.IsEmpty && stream.End,Invalid);
                        length=Math.Max(length,(ticks*4+ppq-1)/ppq);
                        break;
                    }
                    if(type==3){
                        string name=Encoding.UTF8.GetString(data[..Math.Min(64,data.Length)]);
                        names[track]=new string(name.Where(c=>!char.IsControl(c)).ToArray()).Trim();
                    }
                    continue;
                }
                if(first is 0xf0 or 0xf7){
                    running=0;
                    stream.Take(stream.Variable()); // Nie wykonuj poleceń SysEx z pliku.
                    continue;
                }
                if(first>=128){running=first;first=stream.Byte();}
                Library.Check(running is >=0x80 and <0xf0 && first<128,Invalid);
                int kind=running>>4;
                if(kind is 12 or 13)continue;
                int second=stream.Byte();
                Library.Check(second<128,Invalid);
                if(kind!=9 || second==0)continue;
                Library.Check(notes.Count<100_000,Large);
                long step=(ticks*4+ppq/2)/ppq;
                notes.Add((step,new(track+1,1+(running&15),first),ticks*4%ppq!=0));
                length=Math.Max(length,step+1);
            }
        }
        Library.Check(input.End,Invalid);
        Library.Check(notes.Count!=0,"Brak uderzeń w pliku MIDI.");
        var pages=new List<MidiPage>();
        foreach(var page in notes.GroupBy(n=>n.Step/16).OrderBy(g=>g.Key)){
            cancel.ThrowIfCancellationRequested();
            Library.Check(pages.Count<4096,Large);
            var lanes=new List<MidiLane>();
            foreach(var group in page.GroupBy(n=>n.Key).OrderBy(g=>g.Key.Track).ThenBy(g=>g.Key.Channel).ThenBy(g=>g.Key.Note)){
                Library.Check(lanes.Count<512,Large);
                ushort mask=0;
                foreach(var note in group)mask|=(ushort)(1<<(int)(note.Step%16));
                lanes.Add(new(group.Key,names[group.Key.Track-1],mask,group.Count(),group.Count(n=>n.Rounded)));
            }
            pages.Add(new(page.Key*16,lanes.ToArray()));
        }
        return new(length,pages.ToArray(),notes.Count);
    }
}
