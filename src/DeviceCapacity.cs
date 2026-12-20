namespace VolcaDesk;

readonly record struct SampleSectors(int Total,int Used) {
    internal int Free=>Total-Used;
}

// Stan z chwili odbioru. Późniejsze zmiany PCM na komputerze nie modyfikują Volki.
sealed record DeviceCapacity(int SampleCount,long PcmBytes,SampleSectors? Sectors) {
    // Dziesiętne MB danych audio. Liczniki sektorów z MIDI mają osobny pasek procentowy.
    internal static string Megabytes(long bytes)=>(bytes/1_000_000m).ToString(bytes<1000?"0.000###":"0.000");
    internal static string Usage(long bytes)=>$"{Megabytes(bytes)} / {Megabytes(DiskClip.Limit)} MB";
    internal static string Excess(long size,bool compact=false,UiLanguage language=UiLanguage.Polish){
        long diff=Math.Max(0,size-DiskClip.Limit);
        string value=Megabytes(diff)+" MB";
        return compact?$"Limit +{value}":UiText.Translate(language,"Ponad limit o ")+value;
    }
    internal double Fraction=>Sectors is {} s?s.Used/(double)s.Total:PcmBytes/(double)DiskClip.Limit;
    internal string MeterLabel=>Sectors!=null?$"VOLCA {100*Fraction:0.#}%":"VOLCA AUDIO";
    internal string Caption=>Usage(PcmBytes);
    internal string Detail=>Sectors is { } s
        ?$"Volca  /  zajęte sektory {s.Used} z {s.Total}"
        :$"Volca  /  brak odpowiedzi o sektorach. Rozmiar pobranych nagrań {Caption}.";
}

sealed partial class Desk {
    // Miernik Volki dotyczy ostatniego odczytu. Drugi pokazuje dokładny wynik edycji na PC.
    void DrawCapacity(){
        int valueColor=IsVolca?ink:IsWinamp?phosphor:pale;
        void Meter(int y,string label,double fraction,string value,bool overflow=false){
            int x=258,width=W-x-167;
            int color=overflow?(IsVolca?0x94151b:IsWinamp?gold:led):valueColor;
            Label(label,169,y,88,18,12,color,true,true);
            Box(x,y+5,width,8,IsVolca?0xa9a6a4:IsWinamp?0x132d20:0x454547);
            int fill=(int)Math.Round(width*Math.Clamp(fraction,0,1));
            if(fill>0)Box(x,y+5,fill,8,overflow?color:IsVolca?0x484747:IsWinamp?phosphor:0xc2c2c2);
            for(int j=1;j<20;j++)Box(x+width*j/20,y+5,1,8,IsVolca?0xc6c3c2:IsWinamp?0x030605:screen);
            Label(value,W-163,y,137,18,12,color,true,true,2);
        }
        Meter(91,deviceCapacity?.MeterLabel??"VOLCA",deviceCapacity?.Fraction??0,deviceCapacity?.Caption??T("brak odczytu"));
        if(pending==null)return;
        long size=pending.Size;
        Meter(110,T("BIBLIOTEKA"),size/(double)DiskClip.Limit,pending.OverLimit?DeviceCapacity.Excess(size,true):
            DeviceCapacity.Usage(size),pending.OverLimit);
    }
}
