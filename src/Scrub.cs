using System.Runtime.InteropServices;
namespace VolcaDesk;

sealed partial class PreviewEngine {
    // Miks jednego przebiegu, przed regulacją VOL. Wykres i odsłuch korzystają z tych samych głosów.
    internal static byte[] PatternAudio(Library library,int selected,int bpm){
        var engine=new PreviewEngine{LoopPattern=false,Volume=100,Tempo=bpm};
        engine.SetBank(library);
        engine.Select(true,selected);
        if(!engine.Play())return [];
        var bytes=new byte[4*engine.CycleFrames];
        engine.Read(bytes,0,bytes.Length);
        return bytes;
    }

    // Każdy odcinek ruchu ma własny czas. Kursor może się cofnąć również między buforami audio.
    sealed class DragAudio(byte[] samples,int channels,double gain,double start){
        readonly Queue<(double Target,int Count)> moves=new();
        double source=start,delta,destination=start;
        int remaining,queued;
        internal bool Held=true;
        internal void Move(double fraction,double seconds){
            double target=fraction*(samples.Length/(2*channels));
            if(target==destination)return;
            destination=target;
            int frames=(int)Math.Round(Math.Clamp(seconds,0.001,0.080)*Rate);
            if(queued+remaining>Rate/16){
                moves.Clear();queued=remaining=0;
            }
            moves.Enqueue((target,frames));queued+=frames;
        }
        internal bool Next(out double left,out double right){
            left=right=0;
            if(remaining==0){
                if(!moves.TryDequeue(out var move))return Held;
                remaining=move.Count;queued-=remaining;
                delta=(move.Target-source)/remaining;
            }
            var pcm=MemoryMarshal.Cast<byte,short>(samples);
            int last=pcm.Length/channels-1;
            double frame=Math.Clamp(source,0,last);
            int i=(int)frame;
            int a=i*channels,b=Math.Min(i+1,last)*channels;
            left=(pcm[a]+(pcm[b]-pcm[a])*(frame-i))*gain;
            right=channels==1?left:(pcm[a+1]+(pcm[b+1]-pcm[a+1])*(frame-i))*gain;
            source+=delta;remaining--;
            return true;
        }
    }

    DragAudio? drag;
    internal bool Scrubbing {get{lock(gate)return drag is {Held:true};}}
    internal bool BeginDrag(Playhead selected,double fraction,byte[]? mix){
        lock(gate){
            if(bank==null || selected.Index!=index || selected.Pattern!=pattern || Length<=0)return false;
            if(pattern && (mix==null || mix.Length<4))return false;
            fraction=Math.Clamp(fraction,0,1);
            position=fraction*Length;
            drag=pattern?new(mix!,2,1,fraction*(mix!.Length/4)):
                new(bank.Slots[index].Pcm,1,bank.Slots[index].Level/65535d,position);
            return true;
        }
    }
    internal void DragTo(double fraction,double seconds){
        lock(gate){
            if(drag is not {Held:true})return;
            fraction=Math.Clamp(fraction,0,1);
            position=fraction*Length;
            drag.Move(fraction,seconds);
        }
    }
    internal void EndDrag(){
        lock(gate){
            if(drag is not {Held:true} tail)return;
            tail.Held=false;
            Seek(position/Length);
            drag=tail;
        }
    }
    internal bool ReplaceSlot(Library data,int slot,int shift){
        lock(gate){
            if(pattern || index!=slot || Scrubbing)return false;
            drag=null;
            bank=data;
            position=Math.Clamp(position+shift,0,Frames);
            if(position>=Frames && state==Transport.Playing)position=0;
            return true;
        }
    }
}
