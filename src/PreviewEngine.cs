using System.Runtime.InteropServices;
using NAudio.Wave;
namespace VolcaDesk;

enum PlayMode { Once,ToEnd,RepeatOne,RepeatAll,Shuffle,ShuffleRepeat }
enum Transport { Stopped,Playing,Paused }
readonly record struct Playhead(bool Pattern,int Index,Transport State,double Position,double Seconds,double Duration,int Step,bool Pulse){
    internal string CycleLabel=>Duration>0?$"CYKL {Duration:0.000} s":"BRAK KROKÓW";
}

// Zegar sekwencera korzysta z ramek wyjścia audio. Odświeżanie okien nie ustala rytmu.
sealed partial class PreviewEngine:IWaveProvider {
    internal const int Rate=48000;
    // Jeden krok to 1/4 ćwierćnuty. Ramka przesuwa zegar o BPM jednostek.
    const int StepUnits=Rate*60/4;
    const double PcmRate=Slot.SampleRate;
    public WaveFormat WaveFormat {get;}=new(Rate,16,2);
    readonly object gate=new();
    Library? bank;
    int[] occupied=[],order=[],steps=[];
    int index=-1,ordinal;
    double position,beat;
    bool pattern;
    Transport state;
    PlayMode mode;
    volatile int tempo=120,volume=60;
    internal int Tempo {get=>tempo;set{lock(gate)tempo=Math.Clamp(value,40,240);}}
    internal int Volume {get=>volume;set=>volume=Math.Clamp(value,0,100);}
    internal volatile bool LoopPattern=true;
    internal PlayMode Mode {
        get=>mode;
        set{lock(gate){mode=value;BuildOrder();}}
    }
    readonly Voice[] voices=Enumerable.Range(0,10).Select(_=>new Voice()).ToArray();
    bool RandomOrder=>mode is PlayMode.Shuffle or PlayMode.ShuffleRepeat;
    int Frames=>index<0 || bank==null?0:bank.Slots[index].Pcm.Length/2;
    int CycleUnits=>steps.Length*StepUnits;
    int CycleFrames=>(CycleUnits+tempo-1)/tempo;
    double Length=>pattern?CycleUnits:Frames;
    internal Playhead Head {
        get{
            lock(gate){
                double length=Length,ratio=length==0?0:Math.Min(1,position/length);
                double duration=pattern?CycleFrames/(double)Rate:index<0?0:bank!.Slots[index].Duration;
                int step=pattern && steps.Length!=0 && (state!=Transport.Stopped || Scrubbing)
                    ?steps[Math.Min(steps.Length-1,(int)(position/StepUnits))]:-1;
                return new(pattern,index,state,ratio,ratio*duration,duration,step,
                    pattern && state==Transport.Playing && beat%(4*StepUnits)<.65*StepUnits);
            }
        }
    }
    internal void SetBank(Library data){
        lock(gate){
            bank=data;
            occupied=Enumerable.Range(0,data.Slots.Count).Where(i=>data.Slots[i].Pcm.Length>=2).ToArray();
            pattern=false;index=occupied.FirstOrDefault(-1);state=Transport.Stopped;
            BuildOrder();Rewind();
        }
    }
    void BuildOrder(){
        if(pattern)return;
        order=occupied;
        if(RandomOrder && occupied.Length>0){
            order=(int[])occupied.Clone();
            int first=Array.IndexOf(order,index);
            if(first>=0)(order[0],order[first])=(order[first],order[0]);
            Random.Shared.Shuffle(order.AsSpan(first>=0?1:0));
        }
    }
    void Rewind(){
        drag=null;
        position=beat=0;ordinal=-1;
        foreach(var voice in voices)voice.Silence();
    }
    void PreparePattern(){
        int mask=bank!.ActiveSteps(index);
        steps=Enumerable.Range(0,16).Where(s=>(mask&(1<<s))!=0).ToArray();
    }
    internal void Select(bool isPattern,int selected){
        lock(gate){
            if(bank==null || selected<0 || selected>=(isPattern?bank.Patterns.Count:bank.Slots.Count))return;
            pattern=isPattern;index=selected;
            if(pattern)PreparePattern();else BuildOrder();
            Rewind();
            if(Length==0)state=Transport.Stopped;
        }
    }
    internal bool Play(){
        lock(gate){
            if(Length==0 || Scrubbing)return false;
            drag=null;
            if(position>=Length && RandomOrder)BuildOrder();
            if(state==Transport.Playing || position>=Length)Rewind();
            state=Transport.Playing;
            return true;
        }
    }
    internal void Pause(){lock(gate)if(state==Transport.Playing)state=Transport.Paused;}
    internal void Stop(){lock(gate){state=Transport.Stopped;Rewind();}}
    internal void Seek(double fraction){
        lock(gate){
            Rewind();
            double target=Math.Clamp(fraction,0,1)*Length;
            if(target==Length && Length>0 && state==Transport.Playing)target=Math.BitDecrement(target);
            if(pattern && target>0){
                // Odtwórz stan głosów od początku, również dla wybrzmień z wcześniejszych kroków.
                int frames=(int)Math.Floor(target/tempo);
                for(int i=0;i<frames;i++)MixPattern(out _,out _);
                beat=target;
            }
            position=target;
        }
    }
    internal void Move(int direction){
        lock(gate){
            if(bank==null)return;
            if(pattern)Select(true,(index+direction+16)%16);
            else if(order.Length!=0){
                int current=Array.IndexOf(order,index);
                if(current<0){
                    index=direction>0?occupied.FirstOrDefault(i=>i>index,occupied[0]):occupied.LastOrDefault(i=>i<index,occupied[^1]);
                    BuildOrder();
                }else index=order[(current+direction+order.Length)%order.Length];
                Rewind();
            }
        }
    }
    void EndSample(){
        if(mode==PlayMode.Once){state=Transport.Stopped;return;}
        if(mode!=PlayMode.RepeatOne){
            int next=Array.IndexOf(order,index)+1;
            if(next>=order.Length){
                if(mode is PlayMode.ToEnd or PlayMode.Shuffle){state=Transport.Stopped;return;}
                next=0;
                if(mode==PlayMode.ShuffleRepeat && order.Length>1){
                    Random.Shared.Shuffle(order);
                    if(order[0]==index)(order[0],order[1])=(order[1],order[0]);
                }
            }
            index=order[next];
        }
    }
    internal static double Interpolate(byte[] pcm,double offset){
        var samples=MemoryMarshal.Cast<byte,short>(pcm);
        int i=(int)offset;
        int a=samples[i],b=samples[Math.Min(i+1,samples.Length-1)];
        return a+(b-a)*(offset-i);
    }
    void Trigger(int step){
        var sequence=bank!.Patterns[index];
        for(int p=0;p<10;p++){
            int start=Library.PartOffset(p);
            if((bank.GetTrack(index,p).Steps&(1<<step))==0)continue;
            voices[p].Start(bank.Slots[sequence[start]],sequence.AsSpan(start,768),step,tempo);
        }
    }
    void MixPattern(out double left,out double right){
        left=right=0;
        int current=(int)(position/StepUnits);
        if(ordinal!=current){
            ordinal=current;
            Trigger(steps[current]);
        }
        foreach(var voice in voices)voice.Mix(ref left,ref right);
        left*=.48;right*=.48;
        position+=tempo;beat+=tempo;
        if(position>=CycleUnits){
            if(LoopPattern){position-=CycleUnits;ordinal=-1;}
            else{position=CycleUnits;state=Transport.Stopped;}
        }
    }
    static short Output(double value)=> (short)Math.Clamp(Math.Round(value),short.MinValue,short.MaxValue);
    public int Read(byte[] buffer,int offset,int count){
        var bytes=buffer.AsSpan(offset,count);
        bytes.Clear();
        var output=MemoryMarshal.Cast<byte,short>(bytes);
        lock(gate){
            double gain=volume/100d;
            for(int i=0;i+1<output.Length;i+=2){
                double left,right;
                if(drag!=null){
                    if(drag.Next(out left,out right)){
                        output[i]=Output(left*gain);
                        output[i+1]=Output(right*gain);
                        continue;
                    }
                    drag=null;
                }
                if(state!=Transport.Playing)break;
                if(pattern)MixPattern(out left,out right);
                else{
                    var slot=bank!.Slots[index];
                    var pcm=slot.Pcm;
                    left=right=Interpolate(pcm,position)*slot.Level/65535d;
                    position+=PcmRate/Rate*slot.SpeedRatio;
                    if(position+1e-8>=pcm.Length/2){
                        position=Math.Max(0,position-pcm.Length/2);
                        EndSample();
                        if(state==Transport.Stopped)position=pcm.Length/2;
                        else if(position>=Frames)position=0;
                    }
                }
                output[i]=Output(left*gain);
                output[i+1]=Output(right*gain);
            }
        }
        return count;
    }

    // Jedna partia może wyzwolić ponownie tę samą próbkę. Pozostałe partie brzmią niezależnie.
    sealed class Voice {
        byte[] pcm=[];
        double cursor,end,start,rate,l,r,attack,decay;
        int delay,age;
        bool loop,reverse;
        internal void Silence()=>pcm=[];
        internal void Start(Slot slot,ReadOnlySpan<byte> part,int step,int bpm){
            Silence();
            int flags=part[9],frames=slot.Pcm.Length/2;
            if((flags&16)==0 || frames==0)return;
            pcm=slot.Pcm;
            loop=(flags&2)!=0;reverse=(flags&8)!=0;
            // Dane parametrów w bankach występują również z ustawionym bitem 7.
            bool motion=(flags&1)!=0;
            int Param(int n,ReadOnlySpan<byte> data){
                int auto=motion?data[64*(n-9)+step*4]:0;
                return auto!=0?auto:data[n];
            }
            double Unit(int n,ReadOnlySpan<byte> data)=>(Param(n,data)&127)/127d;
            double level=Unit(10,part)*slot.Level/65535d;
            double pan=((Param(11,part)&127)-64)/64d;
            l=level*Math.Min(1,1-pan);r=level*Math.Min(1,1+pan);
            int speed=Param(12,part);
            double octaves=speed<128?(speed-64)/12d:((speed&127)-64)/32d;
            rate=PcmRate/Rate*Math.Pow(2,Math.Clamp(octaves,-3,3))*slot.SpeedRatio;
            start=Math.Min(frames-1,Math.Floor(Unit(18,part)*frames));
            end=start+Math.Max(1,Math.Floor(Unit(19,part)*(frames-start)));
            cursor=0;age=0;
            attack=Math.Pow(Unit(13,part),2)*Rate;
            double sustain=Unit(14,part);
            decay=sustain==1?double.PositiveInfinity:Math.Max(1,Math.Pow(sustain,2)*Rate*2);
            int trigger=motion && part[48+step]!=0?part[48+step]:part[21];
            delay=(int)((trigger&127)/127d*15*Rate/bpm);
        }
        internal void Mix(ref double left,ref double right){
            if(pcm.Length==0)return;
            if(delay>0){delay--;return;}
            double env=age<attack?age/attack:1-(age-attack)/decay;
            if(env<=0 && age>0){Silence();return;}
            double offset=reverse?Math.Max(start,end-1-cursor):start+cursor;
            double value=Interpolate(pcm,offset)*env;
            left+=l*value;right+=r*value;age++;
            cursor+=rate;
            if(cursor>=end-start){
                if(loop)cursor%=end-start;
                else Silence();
            }
        }
    }
}
