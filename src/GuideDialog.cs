namespace VolcaDesk;

sealed class GuideDialog:SkinnedDialog {
    readonly DeckList topics;
    readonly Panel page;
    readonly GuideTopic[] content;
    internal int Index=>topics.SelectedIndex;

    internal GuideDialog(Workspace ws,DeckWindow owner):base(ws.Theme,ws.Language){
        SuspendLayout();
        content=GuideTopic.All(ws.Language);
        ClientSize=new(540,372);
        var body=new Panel{AutoScroll=true,Dock=DockStyle.Fill,BackColor=Skin.Body};
        Controls.Add(body);
        topics=new DeckList(Skin){Bounds=new(14,14,442,28),AccessibleName=ws.T("Pomoc")};
        topics.Items.AddRange(content.Select(t=>t.Title).ToArray());
        var back=new DeckKey(Skin){Text="◀",Bounds=new(462,13,30,26)};
        var next=new DeckKey(Skin){Text="▶",Bounds=new(496,13,30,26)};
        var close=new DeckKey(Skin,true){Text=ws.T("Zamknij"),Bounds=new(402,328,124,32),DialogResult=DialogResult.Cancel};
        CancelButton=close;
        page=new Panel{Bounds=new(14,51,512,265),BackColor=Skin.Body,AutoScroll=true};
        body.Controls.AddRange([topics,back,next,page,close]);
        back.Click+=(_,_)=>Step(-1);
        next.Click+=(_,_)=>Step(1);
        topics.SelectedIndexChanged+=(_,_)=>ShowTopic();
        Frame("VolcaDesk   •   "+ws.T("Pomoc"));
        ResumeLayout(true);
        topics.SelectedIndex=owner switch{
            SampleWindow=>1, ExplorerWindow=>2, PatternWindow or PatternEditor=>3,
            WaveWindow=>4, LogWindow=>6, _=>0
        };
        ActiveControl=topics;
    }
    internal void Step(int delta)=>topics.SelectedIndex=(Index+delta+content.Length)%content.Length;
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(!topics.DroppedDown && key is Keys.Left or Keys.Right){
            Step(key==Keys.Left?-1:1);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    void ShowTopic(){
        page.SuspendLayout();
        page.AutoScrollPosition=Point.Empty;
        while(page.Controls.Count>0)page.Controls[0].Dispose();
        int y=0;
        foreach(var (key,text) in content[Index].Rows){
            var row=new Panel{BackColor=Skin.Stripe};
            var label=new Label{Font=Strong,ForeColor=Skin.Accent,Text=key,UseMnemonic=false};
            var description=new Label{Text=text,UseMnemonic=false};
            int Measure(Label l,int w)=>TextRenderer.MeasureText(l.Text,l.Font,new(w,int.MaxValue),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
            row.Controls.AddRange([label,description]);
            int h=Math.Max(U(76),Math.Max(Measure(label,U(124)),Measure(description,U(338)))+U(20));
            row.Bounds=new(0,y,U(490),h);
            label.Bounds=new(U(10),U(10),U(124),h-U(12));
            description.Bounds=new(U(142),U(10),U(338),h-U(12));
            page.Controls.Add(row);
            y+=h+U(6);
        }
        page.ResumeLayout(true);
    }
}
