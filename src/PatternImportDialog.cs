namespace VolcaDesk;

sealed partial class PatternImportDialog:Form {
    readonly Workspace ws;
    readonly PatternDraft draft;
    readonly Font strong;
    readonly Color accent;
    readonly Label file,summary,stats,usage,notice;
    readonly ComboBox pages;
    readonly ComboBox[] sources=new ComboBox[10],sounds=new ComboBox[10];
    readonly Button[] files=new Button[10];
    readonly Panel[] pads=new Panel[10];
    readonly Button choose,apply,demo;
    readonly CheckBox accept=new();
    MidiPattern? midi;
    bool updating;
    CancellationTokenSource? loading;
    internal PatternTake? Result {get;private set;}
    internal Func<TaskDialogPage,TaskDialogButton> Confirm;
    internal Func<OpenFileDialog,DialogResult> Pick;
    string T(string key)=>ws.T(key);
    string F(string key,params object[] args)=>string.Format(T(key),args);
    internal PatternImportDialog(Workspace workspace,Library bank,int index){
        ws=workspace;
        draft=new(bank,index);
        Confirm=p=>TaskDialog.ShowDialog(this,p);
        Pick=d=>d.ShowDialog(this);
        SuspendLayout();
        AutoScaleDimensions=new(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        Font=SystemFonts.MessageBoxFont!;
        strong=new(Font,FontStyle.Bold);
        ShowInTaskbar=ShowIcon=MaximizeBox=MinimizeBox=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        AutoScroll=true;
        BackColor=SystemColors.Window;
        ForeColor=SystemColors.WindowText;
        ClientSize=new(784,600);
        Text="VolcaDesk   •   "+T("Importuj pattern… (beta)");
        bool winamp=ws.Theme==Appearance.Winamp;
        accent=winamp?Color.FromArgb(146,235,112):Color.FromArgb(205,54,57);
        string name=bank.PatternName(index);
        var title=Line($"   PTN {index+1:00}   •   {(name==""?T("(bez nazwy)"):name)}",0,0,500,43,true);
        title.BackColor=winamp?Color.FromArgb(35,37,62):Color.FromArgb(39,40,43);
        title.ForeColor=Color.White;
        var badge=Line("MIDI    /    16 × 10    /    BETA     ",500,0,284,43,true);
        badge.TextAlign=ContentAlignment.MiddleRight;
        badge.BackColor=title.BackColor;
        badge.ForeColor=winamp?accent:Color.White;
        Line("",0,43,784,3).BackColor=accent;
        choose=Key(T("Wybierz MIDI…"),16,55,138);
        choose.Click+=async (_,_)=>await Browse(true);
        file=Line(T("Plik .mid lub .midi"),162,55,355,29,true);
        Line(T("Kroki"),532,55,72,29);
        pages=List(604,58,164,T("Kroki"));
        pages.SelectedIndexChanged+=(_,_)=>{
            if(!updating && pages.SelectedItem is MidiPage page)SelectPage(page);
        };
        summary=Line("",16,88,752,23);
        Line("TR",16,117,34,22,true);
        Line(T("Ścieżka / kanał / nuta"),51,117,202,22,true);
        Line(T("Kroki") + "   01 – 16",265,117,183,22,true);
        Line(T("Sampel"),464,117,296,22,true);
        for(int i=0;i<10;i++){
            int y=143+i*29,row=i;
            Line($"{i+1:00}",16,y,32,23,true);
            var source=sources[i]=List(51,y,202,$"{i+1:00}  "+T("Ścieżka / kanał / nuta"));
            source.DropDownWidth=350;
            source.SelectedIndexChanged+=(_,_)=>{
                if(updating)return;
                draft.Map(row,source.SelectedItem as MidiLane);
                UpdateView(true);
            };
            var strip=pads[i]=new Panel{Bounds=new(265,y+1,186,21),BackColor=title.BackColor};
            strip.Paint+=(_,e)=>DrawSteps(e.Graphics,strip.ClientSize,draft.Rows[row]?.Mask??0);
            Controls.Add(strip);
            var sound=sounds[i]=List(464,y,216,$"{i+1:00}  "+T("Sampel"));
            sound.DropDownWidth=325;
            sound.SelectedIndexChanged+=(_,_)=>{
                if(updating)return;
                draft.Sounds[row]=sound.SelectedItem as PatternSound;
                UpdateView();
            };
            var add=files[i]=Key(T("+ Plik…"),687,y-2,81,27);
            add.AccessibleName=$"{i+1:00}  "+T("+ Plik…");
            add.Click+=async (_,_)=>await Browse(false,row);
        }
        stats=Line("",16,435,752,22);
        usage=Line("",16,459,752,22,true);
        accept.Bounds=new(16,484,752,23);
        accept.Text=T("Akceptuję zaznaczony fragment, pominięcia i wyrównanie uderzeń do siatki 1/16.");
        accept.CheckedChanged+=(_,_)=>UpdateView();
        Controls.Add(accept);
        demo=Key(T("Wczytaj przykład MIDI"),16,482,208,27);
        demo.Click+=async (_,_)=>await Browse(true,example:true);
        notice=Line("",16,510,752,25,true);
        Line("",0,540,784,1).BackColor=SystemColors.ControlDark;
        Line(T("Tylko rytm. Bez tempa, dynamiki i długości nut."),16,551,412,35);
        apply=Key(F("Zastąp pattern {0:00}",index+1),440,551,201,35);
        apply.Click+=(_,_)=>{
            if(!apply.Enabled || !draft.Ready)return;
            Result=draft.Build();
            DialogResult=DialogResult.OK;
        };
        var cancel=Key(T("Anuluj"),648,551,120,35);
        cancel.DialogResult=DialogResult.Cancel;
        CancelButton=cancel;
        UpdateView();
        ResumeLayout();
    }
    protected override void Dispose(bool disposing){
        if(disposing){loading?.Cancel();strong.Dispose();}
        base.Dispose(disposing);
    }
    Label Line(string text,int x,int y,int width,int height,bool bold=false){
        var line=new Label{Bounds=new(x,y,width,height),Text=text,UseMnemonic=false,AutoEllipsis=true,
            TextAlign=ContentAlignment.MiddleLeft,Font=bold?strong:Font};
        Controls.Add(line);return line;
    }
    Button Key(string text,int x,int y,int width,int height=29){
        var key=new Button{Bounds=new(x,y,width,height),Text=text,UseVisualStyleBackColor=true};
        Controls.Add(key);return key;
    }
    ComboBox List(int x,int y,int width,string name){
        var list=new ComboBox{Bounds=new(x,y,width,24),DropDownStyle=ComboBoxStyle.DropDownList,
            AccessibleName=name,MaxDropDownItems=14,IntegralHeight=false};
        Controls.Add(list);return list;
    }
    void DrawSteps(Graphics g,Size size,int mask){
        using var on=new SolidBrush(accent);
        using var off=new SolidBrush(Color.FromArgb(79,80,85));
        int unit=size.Width-18;
        for(int i=0;i<16;i++){
            int x=3+4*(i/4);
            g.FillRectangle((mask&(1<<i))==0?off:on,x+i*unit/16,3,(i+1)*unit/16-i*unit/16-2,size.Height-6);
        }
    }

    void SelectPage(MidiPage page){
        draft.Select(page);
        updating=true;
        foreach(var list in sources){
            list.BeginUpdate();list.Items.Clear();
            list.Items.Add("—");
            list.Items.AddRange(page.Lanes);
            list.EndUpdate();
        }
        updating=false;
        UpdateView(true);
    }
    void UpdateView(bool reset=false){
        if(updating)return;
        updating=true;
        if(reset)accept.Checked=false;
        bool busy=loading!=null;
        choose.Enabled=!busy;
        pages.Enabled=!busy && pages.Items.Count>1;
        for(int i=0;i<10;i++){
            var source=sources[i];
            var sound=sounds[i];
            if(reset){
                source.SelectedIndex=draft.Rows[i]==null?0:source.Items.IndexOf(draft.Rows[i]!);
                sound.BeginUpdate();sound.Items.Clear();
                sound.Items.Add(T("Wybierz sampel…"));
                sound.Items.AddRange(draft.Existing);
                if(draft.Sounds[i] is {File:not null} extra)sound.Items.Add(extra);
                sound.SelectedIndex=draft.Rows[i]==null?-1:draft.Sounds[i]==null?0:sound.Items.IndexOf(draft.Sounds[i]!);
                sound.EndUpdate();
            }
            source.Enabled=!busy && midi!=null;
            files[i].Enabled=sound.Enabled=!busy && draft.Rows[i]!=null;
            pads[i].Invalidate();
        }
        var rows=draft.Selected;
        int rounded=rows.Sum(r=>r.Rounded),merged=rows.Sum(r=>r.Merged);
        int omitted=(midi?.Hits??0)-rows.Sum(r=>r.Count);
        int lanes=draft.Page?.Lanes.Length??0;
        long steps=midi?.Steps??0;
        string Count(long n,int max)=>n>max?$"{n} / {max}  (+{n-max})":$"{n} / {max}";
        summary.Text=midi==null?T(MidiPattern.ExportHelp):
            F("Kroki w pliku   {0}      •      Partie we fragmencie   {1}      •      Wybrano   {2}",Count(steps,16),Count(lanes,10),rows.Length);
        stats.Text=midi==null?T("Wybierz MIDI, a potem przypisz dźwięki z biblioteki lub z dysku."):
            F("Uderzenia poza wyborem   {0}      •      Wyrównane do 1/16   {1}      •      Połączone   {2}",omitted,rounded,merged);
        int added=draft.Files.Length;
        long size=draft.Size;
        bool over=size>DiskClip.Limit || added>draft.Free.Length;
        usage.Text=F("Biblioteka po konwersji   {0}     •     Nowe / wolne sloty   {1}",DeviceCapacity.Usage(size),Count(added,draft.Free.Length));
        if(size>DiskClip.Limit)usage.Text+="     •     "+DeviceCapacity.Excess(size,false,ws.Language);
        usage.ForeColor=over?Color.Firebrick:SystemColors.WindowText;
        bool warn=steps>16 || omitted>0 || rounded>0 || merged>0;
        demo.Visible=midi==null;
        demo.Enabled=!busy;
        accept.Visible=warn;
        accept.Enabled=!busy;
        notice.Text=busy?T("Odczytuję plik…"):over?T("Za mało miejsca. Wybierz krótsze nagranie lub sampel z biblioteki."):
            midi==null?T("Pliki projektu DAW wymagają eksportu do MIDI."):
            rows.Length==0?T("Wybierz przynajmniej jedną partię MIDI."):
            draft.Missing?T("Przypisz sampel do każdego wybranego tracku."):
            T("Import zastąpi 10 tracków i ich ustawienia w pamięci. Nazwa patternu zostanie zachowana.");
        notice.ForeColor=over?Color.Firebrick:SystemColors.ControlText;
        apply.Enabled=!busy && draft.Ready && (!warn || accept.Checked);
        updating=false;
    }

    async Task Browse(bool sequence,int row=0,bool example=false){
        if(loading!=null)return;
        using var picker=new OpenFileDialog{
            RestoreDirectory=true,CheckFileExists=true,
            Title=T(sequence?"Wybierz MIDI…":"Wybierz sampel…"),
            Filter=(sequence?"MIDI|*.mid;*.midi":"Audio|*.wav;*.wave;*.aif;*.aiff;*.flac;*.mp3;*.m4a;*.ogg;*.opus;*.wma;*.aac")+"|*.*|*.*"
        };
        if(!example && Pick(picker)!=DialogResult.OK)return;
        string path=example?Path.Combine(AppContext.BaseDirectory,"VDESK-Beat.mid"):picker.FileName;
        using var cts=loading=new();
        var token=cts.Token;
        UpdateView();
        try{
            if(sequence){
                var parsed=await Task.Run(()=>MidiPattern.Read(path,token),token);
                token.ThrowIfCancellationRequested();
                midi=parsed;
                file.Text=Path.GetFileName(path);
                updating=true;
                pages.BeginUpdate();pages.Items.Clear();pages.Items.AddRange(parsed.Pages);
                pages.SelectedIndex=0;pages.EndUpdate();
                updating=false;
                SelectPage(parsed.Pages[0]);
            }else{
                var known=draft.Sounds.FirstOrDefault(x=>string.Equals(x?.File,path,StringComparison.OrdinalIgnoreCase));
                if(known==null){
                    Slot sample;
                    try{
                        sample=await Task.Run(()=>DiskClip.Read(path,token,allowConversion:false).Original,token);
                    }catch(DiskClip.ConversionRequired){
                        token.ThrowIfCancellationRequested();
                        var convert=new TaskDialogButton(T("Konwertuj"));
                        var cancel=new TaskDialogButton(T("Anuluj"));
                        if(Confirm(new TaskDialogPage{
                            Caption="VolcaDesk",Heading=T("Przekonwertować nagranie dla Volki?"),
                            Text=Path.GetFileName(path)+"\n"+T("Mono, 31 250 Hz, PCM 16 bit. Oryginał pozostanie bez zmian."),
                            Buttons={convert,cancel},DefaultButton=cancel,AllowCancel=true
                        })!=convert)return;
                        sample=await Task.Run(()=>DiskClip.Read(path,token).Original,token);
                    }
                    token.ThrowIfCancellationRequested();
                    known=new(-1,sample,path);
                }
                draft.Sounds[row]=known;
                UpdateView(true);
            }
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception ex){
            if(!token.IsCancellationRequested){
                string message=T(ex.Message);
                if(sequence && ex.Message!=MidiPattern.ExportHelp)message+="\n\n"+T(MidiPattern.ExportHelp);
                Confirm(new TaskDialogPage{Caption="VolcaDesk",Heading=T("Nie można zaimportować pliku"),Text=message,
                    Icon=TaskDialogIcon.Warning,Buttons={TaskDialogButton.OK}});
            }
        }finally{
            loading=null;
            if(!IsDisposed && !Disposing)UpdateView();
        }
    }
}
