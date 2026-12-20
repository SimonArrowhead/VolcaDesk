namespace VolcaDesk;

sealed partial class PatternEditor:DeckWindow {
    const int Previous=1,Next=2,Rename=3,Play=4,Choose=5;
    const int Level=6,Pan=7,Speed=8,Flags=9,Parts=Flags+5,Hits=Parts+10;
    static readonly (string Name,int Bit)[] features=[("Mute",16),("Loop",2),("Reverse",8),("Motion",1),("Reverb",4)];
    Desk Player=>Workspace.Main;
    PatternWindow Patterns=>Workspace.Patterns;
    Library Bank=>Patterns.Bank!;
    int Index=>Patterns.Index;
    internal int Part;
    int Offset=>Library.PartOffset(Part);
    byte[] Data=>Bank.Patterns[Index];
    int SlotNo=>Data[Offset];
    bool HasSample=>Bank.Slots[SlotNo].Pcm.Length>0;
    bool Running=>Player.Audio.Head is {Pattern:true,State:Transport.Playing};
    readonly ContextMenuStrip slots=new(),actions=new();
    byte[]? draft;
    int lastPad;
    bool paintOn,editActive;

    internal PatternEditor():base("PATTERN EDITOR",146,626,312){
        EnableSampleDrops(EditorDropTarget);
        VisibleChanged+=(_,_)=>Workspace.Patterns.Invalidate();
        Disposed+=(_,_)=>{slots.Dispose();actions.Dispose();};
    }
    protected override void ShowPanelMenu()=>ShowActions(MenuAnchor);
    void ShowActions(Point location){
        while(actions.Items.Count>0)actions.Items[0].Dispose();
        int index=Index;
        var bank=Patterns.Bank;
        void Add(string name,Action action,bool enabled,string? hint=null){
            var item=actions.Items.Add(name,null,(_,_)=>{
                if(Patterns.Bank==bank && Index==index)action();
            });
            item.Enabled=enabled && Player.CanOrganize;
            if(hint!=null)item.ToolTipText=hint;
        }
        Add(T("Importuj pattern… (beta)"),()=>Player.ImportPattern(this,index),true);
        Add(T("Eksportuj do WAV…"),()=>Patterns.ExportPattern(index),Patterns.CanExport(index),T("Eksportuj jeden przebieg miksu stereo."));
        Add(T("Zmień nazwę")+"…",()=>Player.AskName(this,true,index),bank!=null);
        if(bank!=null){
            int slot=SlotNo;
            Add(string.Format(T("Otwórz sampel {0:000} w Waveform"),slot),()=>{
                if(!Player.CanListen || SlotNo!=slot || !HasSample)return;
                var head=Player.Audio.Head;
                if(Player.Disk!=null || head.Pattern || head.Index!=slot)Player.SelectSound(false,slot);
                Workspace.Wave.Reveal();
            },HasSample,T("Edycja sampla zmienia go we wszystkich trackach"));
        }
        actions.Show(this,location);
    }
    internal void Sync(){
        draft=null;
        if(slots.Visible)slots.Close();
        Invalidate();
    }
    internal void OpenTrack(int part,bool activate=true){
        Part=part;
        Sync();
        int slot=SlotNo;
        if(Player.Audio.Head is {Pattern:true,State:not Transport.Stopped}){
            if(!Workspace.Samples.Visible || Workspace.Samples.RolledUp)Workspace.Samples.Reveal();
            Workspace.Samples.Follow(slot);
        }else Workspace.Samples.ShowSlot(slot);
        Patterns.Invalidate();
        Reveal(activate);
    }
    void Change(Action<byte[],int> edit,bool assign=false){
        Player.EditTracks(Patterns.SelectedPatterns,Patterns.SelectedParts,edit,assign);
    }
    void ChangeFlag(int bit){
        bool on=(Data[Offset+9]&bit)==0;
        Change((p,pos)=>p[pos+9]=(byte)(on?p[pos+9]|bit:p[pos+9]&~bit));
    }
    void TogglePlayback(){
        if(!Player.CanListen)return;
        if(Running){Player.StopAudio();return;}
        if(!Player.Audio.Head.Pattern)Player.SelectSound(true,Index);
        Player.PlaySound();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(!RolledUp && Patterns.SelectionCommand(key,editor:true))return true;
        if(Patterns.Bank!=null && !RolledUp)switch(key){
            case Keys.Control|Keys.Z:Player.UndoPattern(Index);return true;
            case Keys.Left:Patterns.SelectPattern(Index-1);return true;
            case Keys.Right:Patterns.SelectPattern(Index+1);return true;
            case Keys.Space:case Keys.Enter:TogglePlayback();return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    void ChooseSlot(){
        int slot=SlotNo;
        var sequence=Data;
        int part=Part;
        while(slots.Items.Count!=0)slots.Items[0].Dispose();
        for(int start=0;start<200;start+=20){
            var group=new ToolStripMenuItem($"{start:000} – {start+19:000}"){Checked=slot/20==start/20};
            slots.Items.Add(group);
            for(int i=start;i<start+20;i++){
                int n=i;
                string name=SampleCaption(Bank.Slots[n]).Replace("&","&&");
                group.DropDownItems.Add(new ToolStripMenuItem($"{n:000}    {name}",null,(_,_)=>{
                    if(Part!=part || Data!=sequence || !Player.CanOrganize)return;
                    Change((p,pos)=>p[pos]=(byte)n,assign:true);
                }){Checked=n==slot});
            }
        }
        var r=RegionFor(Choose);
        slots.Show(this,new Point((int)(r.Left*ScaleUI),(int)(r.Bottom*ScaleUI)));
    }
    protected override void RunAction(int id){
        if(Patterns.Bank==null || !Player.CanOrganize)return;
        switch(id){
            case Previous:Patterns.SelectPattern(Index-1);break;
            case Next:Patterns.SelectPattern(Index+1);break;
            case Play:TogglePlayback();break;
            case Rename:Player.AskName(this,true,Index);break;
            case Choose:ChooseSlot();break;
            case >=Flags and <Parts:ChangeFlag(features[id-Flags].Bit);break;
            case >=Parts and <Hits:Patterns.MarkTrack(id-Parts,SelectionKeys(),editor:true);break;
        }
    }
    bool Available(int id)=>Player.CanOrganize && id switch{
        Previous=>Index>0,Next=>Index<15,Play=>Bank.ActiveSteps(Index)!=0,
        _=>true
    };
    protected override int HitBody(int x,int y){
        if(Patterns.Bank==null || !Player.CanOrganize)return 0;
        for(int id=Previous;id<Hits+16;id++)
            if(RegionFor(id).Contains(x,y))return Available(id)?id:0;
        return 0;
    }
    int Value(byte[] data,int id)=>data[Offset+10+id-Level]&127;
    void AdjustGroup(int id,int delta){
        if(delta==0)return;
        Change((p,pos)=>SetValue(p,id,(p[pos+10+id-Level]&127)+delta,pos));
    }
    static void SetValue(byte[] data,int id,int value,int offset){
        int pos=offset+10+id-Level;
        // Zachowaj bit 7 poziomu/panoramy oraz tryb chromatyczny lub ciągły SPEED.
        int high=data[pos]&128;
        int number=id==Speed && high==0?Math.Clamp(value,40,88):Math.Clamp(value,0,127);
        data[pos]=(byte)(high|number);
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        if(RolledUp || down!=0)return;
        int id=HitBody((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI));
        if(id is >=Level and <=Speed)
            AdjustGroup(id,Math.Sign(e.Delta)*(FineAdjustment()?1:5));
    }
    // Jeden pad obsługuje dwie niezależne maski. Przycisk wybiera maskę na cały gest.
    int StepByte(int id,bool active)=>(active?8:Offset+2)+(id-Hits)/8;
    static int Bit(int id)=>1<<((id-Hits)%8);
    bool IsOn(byte[] data,int id,bool active=false)=>(data[StepByte(id,active)]&Bit(id))!=0;
    int painted;
    void Mark(int id){
        painted|=1<<(id-Hits);
        int pos=StepByte(id,editActive);
        draft![pos]=(byte)(paintOn?draft[pos]|Bit(id):draft[pos]&~Bit(id));
        lastPad=id;
    }
    double PointerAt(MouseEventArgs e)=>(e.X-e.Y)/ScaleUI;
    protected override void OnMouseDown(MouseEventArgs e){
        if(down!=0)return;
        if(e.Button==MouseButtons.Right && !RolledUp){
            int id=HitBody((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI));
            if(id<Hits || id>=Hits+16)return;
            down=hover=id;Capture=true;
        }else if(e.Button==MouseButtons.Left)base.OnMouseDown(e);
        else return;
        if(down is >=Hits and <Hits+16){
            editActive=e.Button==MouseButtons.Right;
            draft=Data.ToArray();
            painted=0;
            paintOn=!IsOn(draft,down,editActive);
            Mark(down);Invalidate();
        }else if(down is >=Level and <=Speed){
            draft=Data.ToArray();
            BeginAdjustment(PointerAt(e),Value(draft,down));
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(hover is >=Level and <=Speed)Cursor=Cursors.SizeWE;
        if(draft==null)return;
        if(down>=Hits){
            if(hover<Hits || hover>=Hits+16)return;
            while(lastPad!=hover)Mark(lastPad+Math.Sign(hover-lastPad));
        }else SetValue(draft,down,(int)Math.Round(AdjustTo(PointerAt(e))),Offset);
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){draft=null;editActive=false;}
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Right && !editActive){
            if(!RolledUp && down==0 && Patterns.Bank!=null &&
                NameArea.Contains((int)(e.X/ScaleUI),(int)(e.Y/ScaleUI)))ShowActions(e.Location);
            return;
        }
        if(e.Button!=(editActive?MouseButtons.Right:MouseButtons.Left))return;
        var edit=draft;
        int id=down;
        bool global=editActive;
        draft=null;
        if(editActive){
            editActive=false;down=0;Capture=false;Invalidate();
        }else base.OnMouseUp(e);
        if(edit==null)return;
        if(id>=Hits){
            // Prawy przycisk zmienia maskę całego patternu, niezależnie od liczby tracków.
            Change((p,pos)=>{
                int at=global?8:pos+2;
                for(int i=0;i<2;i++){
                    int mask=(painted>>(8*i))&255;
                    p[at+i]=(byte)(paintOn?p[at+i]|mask:p[at+i]&~mask);
                }
            });
        }else if(id is >=Level and <=Speed)AdjustGroup(id,Value(edit,id)-Value(Data,id));
    }
}
