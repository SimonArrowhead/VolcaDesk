namespace VolcaDesk;

sealed partial class ExplorerWindow {
    internal void DemoFolders(){
        Folder=@"D:\Audio\One Shots\Drums";
        nodes=[new(@"D:\",0,"D:\\"),new(@"D:\Audio",1,"Audio"),new(@"D:\Audio\One Shots",2,"One Shots"),
            new(Folder,3,"Drums"),new("Keys",3,"Keys"),new("Synths",3,"Synths"),new("Loops",2,"Loops")];
        files=new[]{"Clap","Cowbell","Crash","Finger snap","Hi-hat closed","Hi-hat open","Kick analog","Kick tape",
            "Perc 1","Perc 2","Ride","Rimshot","Shaker","Snare room","Snare soft","Tom high","Tom low","Woodblock"}
            .Select((s,i)=>new AudioEntry(Path.Combine(Folder,s+".wav"),9256+i*937%5300*6,DateTime.UnixEpoch)).ToArray();
        listing=false;failure=null;treeFirst=fileFirst=0;marks.Single(6);
    }
}

static partial class Tests {
    static void ReadmePreview(string preview){
        using var io=Example();
        // Wszystkie nazwy, dźwięki oraz ścieżki na ilustracjach są fikcyjne.
        for(int i=0;i<16;i++){
            int length=(int)(Slot.SampleRate*(.2+.013*i));
            var pcm=new byte[length*2];
            var samples=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(pcm.AsSpan());
            var noise=new Random(i);
            for(int j=0;j<length;j++){
                double t=(double)j/length;
                double signal=.74*Math.Sin((12+i*3)*Math.Tau*t+5*(1-Math.Exp(-40*t)))+.22*(2*noise.NextDouble()-1);
                samples[j]=(short)(32000*signal*Math.Exp(-4*t));
            }
            io.source.Slots[i]=io.source.Slots[i] with{Pcm=pcm};
        }
        for(int i=0;i<10;i++){
            var part=io.source.Patterns[0].AsSpan(Library.PartOffset(i),768);
            part[9]=16;part[10]=(byte)(i==0?105:65-i*3);part[11]=64;
            part[12]=192;part[14]=127;part[19]=127;
        }
        using var form=new Desk{ProbeUsb=(_,_)=>null,OpenPort=_=>io,OpenAudio=()=>new OutputStub()};
        form.Show();Application.DoEvents();
        var ws=form.Workspace;
        ws.StartLayout(new Rectangle(0,0,1920,1020),1.25f);
        var task=form.Transfer();Until(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        ws.Patterns.SelectPattern(0);
        ws.Editor.DrawSteps(3,3);
        ws.Wave.Reveal(activate:false);
        form.PlaySound();Render(form.Audio,39000);form.PauseSound();
        Application.DoEvents();
        ws.Explorer.DemoFolders();
        foreach(var theme in new[]{Appearance.Classic,Appearance.Winamp}){
            ws.ApplySettings(UiLanguage.English,theme,true,true);
            if(theme==Appearance.Winamp){
                // Dwa hi-haty w tym samym zaznaczeniu na liście i w edytorze.
                ws.Patterns.MarkTrack(3,Keys.None);
                ws.Patterns.MarkTrack(4,Keys.Control);
                ws.Samples.SelectSlots([3,4],4);
            }
            ws.Preview(preview,"readme-"+theme);
        }
        form.MarkSaved();form.Close();Until(()=>form.IsDisposed);
    }
}
