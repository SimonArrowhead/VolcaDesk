namespace VolcaDesk;

sealed class PromptButton(string text){
    internal readonly string Text=text;
    internal static readonly PromptButton OK=new("OK");
}
sealed class PromptDetails {
    internal required string Text,CollapsedButtonText,ExpandedButtonText;
}
sealed record PromptRow(string Caption,string Value,bool Pattern,bool Clear);
sealed class PromptPage {
    internal string Caption="VolcaDesk";
    internal bool Information;
    internal required string Heading;
    internal readonly List<PromptButton> Buttons=[];
    // W każdym pytaniu ostatnią pozycją jest anulowanie. Jedyny przycisk komunikatu to OK.
    internal PromptButton Cancel=>Buttons[^1];
    internal PromptButton? DefaultButton,Primary;
    internal PromptDetails? Expander;
    internal readonly List<PromptRow> Rows=[];
    internal string Notice="";
    internal string Body {get;private set;}="";
    internal string Text {
        init=>Body=value;
        get=>string.Join("\n\n",Rows.Select(r=>r.Caption+"\n"+r.Value).Append(Body).Append(Notice).Where(s=>s.Length>0));
    }
}

sealed partial class PromptDialog:SkinnedDialog {
    readonly PromptPage page;
    readonly Panel content=new(){AutoScroll=true,TabStop=false};
    readonly Dictionary<PromptButton,DeckKey> keys=[];
    readonly Font numbers;
    readonly DeckKey? more;
    PromptButton answer;
    bool expanded;
    protected override Rectangle DisplayBody=>content.Bounds;
    internal PromptDialog(Workspace ws,PromptPage page):base(ws.Theme,ws.Language){
        this.page=page;
        answer=page.Cancel;
        numbers=new("Consolas",11,FontStyle.Bold);
        SuspendLayout();
        SetTitle(page.Caption);
        AccessibleName=page.Heading;
        content.BackColor=Skin.Body;
        Controls.Add(content);
        if(page.Expander is {} details){
            more=new(Skin){Text="▸  "+details.CollapsedButtonText,TabIndex=page.Buttons.Count};
            more.Click+=(_,_)=>{
                expanded=!expanded;
                more.Text=expanded?"▾  "+details.ExpandedButtonText:"▸  "+details.CollapsedButtonText;
                ArrangePage(false);
                if(expanded)content.AutoScrollPosition=new(0,content.VerticalScroll.Maximum);
                more.Focus();
            };
            content.Controls.Add(more);
        }
        var primary=page.Primary??page.DefaultButton;
        foreach(var choice in page.Buttons){
            var key=new DeckKey(Skin,choice==primary && choice!=page.Cancel){
                Text=choice.Text,Tag=choice,Font=Strong,TabIndex=choice==page.Cancel?0:keys.Count+1
            };
            key.Click+=(_,_)=>{
                answer=choice;
                DialogResult=choice==page.Cancel?DialogResult.Cancel:DialogResult.OK;
            };
            Controls.Add(key);
            keys.Add(choice,key);
        }
        CancelButton=keys[page.Cancel];
        AcceptButton=keys[page.DefaultButton??page.Cancel];
        ActiveControl=(Control)AcceptButton;
        ResumeLayout();
    }
    internal static PromptButton Ask(Form owner,Workspace ws,PromptPage page){
        using var dialog=new PromptDialog(ws,page);
        return dialog.ShowDialog(owner)==DialogResult.OK?dialog.answer:page.Cancel;
    }
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        ArrangePage(true);
        ActiveControl=keys[page.DefaultButton??page.Cancel];
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e){
        base.OnDpiChanged(e);
        if(Visible)ArrangePage(false);
    }
    void ArrangePage(bool initial){
        var parent=initial && Owner!=null?Owner.Bounds:Bounds;
        var area=Screen.FromRectangle(parent).WorkingArea;
        int pad=U(12),gap=U(7),h=U(34);
        int LabelWidth(string text)=>TextRenderer.MeasureText(text,Strong).Width+U(24);
        var widths=page.Buttons.Select(b=>Math.Max(U(92),LabelWidth(b.Text))).ToArray();
        int needed=widths.Sum()+gap*(widths.Length-1)+2*pad+U(36);
        int width=Math.Min(area.Width-U(20),Math.Max(needed,U(page.Rows.Count>0?604:page.Buttons.Count>2?548:478)));
        int right=width-pad;
        int rows=1;
        for(int i=page.Buttons.Count-2;i>=0;i--){
            int size=Math.Min(widths[i],width-2*pad);
            if(right-size<pad+(rows==1?widths[^1]+gap:0)){right=width-pad;rows++;}
            right-=size;
            keys[page.Buttons[i]].Bounds=new(right,-rows*(h+gap),size,h);
            right-=gap;
        }
        int last=page.Buttons.Count-1;
        keys[page.Cancel].Bounds=new(last==0?width-pad-widths[last]:pad,-h-gap,widths[last],h);
        int footer=rows*(h+gap)+U(15);
        int limit=Math.Max(U(82),area.Height-U(Bar+26)-footer);
        content.SuspendLayout();
        content.AutoScrollPosition=Point.Empty;
        int LayoutAt(int width){
            foreach(var control in content.Controls.Cast<Control>().Where(c=>c!=more).ToArray())control.Dispose();
            return LayoutText(width);
        }
        int w=width-2*pad;
        // Podczas pomiaru długich komunikatów zostaw miejsce na pionowy pasek przewijania.
        int full=LayoutAt(w);
        if(full>limit)full=LayoutAt(w-SystemInformation.VerticalScrollBarWidth);
        int height=U(Bar+3)+Math.Min(limit,full)+footer;
        ClientSize=new(width,height);
        foreach(var key in keys.Values)key.Top+=height-U(5);
        content.Bounds=new(pad,U(Bar+3),w,Math.Min(limit,full));
        content.AutoScrollMinSize=new(0,full);
        content.ResumeLayout(true);
        int x=initial?parent.Left+(parent.Width-Width)/2:Left;
        int y=initial?parent.Top+(parent.Height-Height)/2:Top;
        Location=new(Math.Clamp(x,area.Left,Math.Max(area.Left,area.Right-Width)),Math.Clamp(y,area.Top,Math.Max(area.Top,area.Bottom-Height)));
        Invalidate();
    }
    int LayoutText(int width){
        int pad=U(17),available=width-2*pad,y=U(16);
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl;
        int HeightFor(string text,Font font,int w)=>TextRenderer.MeasureText(text,font,new(w,int.MaxValue),flags).Height+U(4);
        void Line(string text,Font font,Color color,int x,int top,int w,int h,Control? parent=null,bool right=false){
            var label=new Label{UseMnemonic=false,Text=text,Font=font,ForeColor=color,Bounds=new(x,top,w,h),
                TextAlign=right?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft};
            (parent??content).Controls.Add(label);
        }
        int titleHeight=Math.Max(U(26),HeightFor(page.Heading,HeadingFont,available-U(36)));
        Mark(pad,y+(titleHeight-U(24))/2,24,page.Information?"info":page.Rows.Count>0?"send":"warning",Skin.Accent);
        Line(page.Heading,HeadingFont,Skin.Text,pad+U(35),y,available-U(35),titleHeight);
        y+=titleHeight+U(13);
        foreach(var row in page.Rows){
            int x=U(37),captionWidth=available*3/5-x;
            int valueWidth=available-captionWidth-x-U(22);
            bool wrap=TextRenderer.MeasureText(row.Value,numbers).Width>valueWidth ||
                TextRenderer.MeasureText(row.Caption,Strong).Width>captionWidth;
            if(wrap)captionWidth=valueWidth=available-x-U(12);
            int ch=HeightFor(row.Caption,Strong,captionWidth),vh=HeightFor(row.Value,numbers,valueWidth);
            int rh=wrap?ch+vh+U(16):Math.Max(U(39),Math.Max(ch,vh)+U(12));
            var strip=new Panel{Bounds=new(pad,y,available,rh),BackColor=Skin.Stripe};
            content.Controls.Add(strip);
            var color=row.Clear?Skin.Alert:Skin.Accent;
            Mark(U(10),wrap?U(8):(rh-U(18))/2,18,row.Clear?"clear":row.Pattern?"pattern":"sample",color,strip);
            Line(row.Caption,Strong,row.Clear?color:Skin.Text,x,wrap?U(7):0,captionWidth,wrap?ch:rh,strip);
            Line(row.Value,numbers,color,wrap?x:available-U(12)-valueWidth,wrap?ch+U(8):0,valueWidth,wrap?vh:rh,strip,!wrap);
            y+=rh+U(4);
        }
        if(page.Rows.Count>0)y+=U(7);
        void Paragraph(string text,Color color,int offset=0){
            int h=HeightFor(text,Font,available-offset);
            Line(text,Font,color,pad+offset,y,available-offset,h);
            y+=h+U(8);
        }
        foreach(string part in page.Body.Split("\n\n",StringSplitOptions.RemoveEmptyEntries))
            Paragraph(part.TrimEnd(),Skin.Text);
        if(page.Notice.Length>0){
            content.Controls.Add(new Panel{BackColor=Skin.Line,Bounds=new(pad,y+U(2),available,U(1))});
            y+=U(13);
            Mark(pad,y+U(1),17,"warning",Skin.Alert);
            Paragraph(page.Notice,Skin.Muted,U(25));
        }
        if(more!=null && page.Expander is {} details){
            more.Bounds=new(pad,y+U(3),Math.Min(available,TextRenderer.MeasureText(more.Text,Font).Width+U(28)),U(29));
            y+=U(40);
            if(expanded)Paragraph(details.Text,Skin.Muted);
        }
        return y+U(10);
    }
    void Mark(int x,int y,int size,string icon,Color color,Control? parent=null){
        var box=new Panel{Bounds=new(x,y,U(size),U(size))};
        (parent??content).Controls.Add(box);
        box.Paint+=(_,e)=>{
            var g=e.Graphics;
            g.ScaleTransform(box.Width/24f,box.Height/24f);
            using var brush=new SolidBrush(color);
            using var pen=new Pen(color,2);
            switch(icon){
                case "info":
                    g.DrawEllipse(pen,2,2,20,20);
                    g.FillRectangle(brush,11,6,2,2);g.FillRectangle(brush,11,10,2,8);
                    break;
                case "sample":
                    int[] heights=[6,14,22,10,16,6];
                    for(int i=0;i<heights.Length;i++)g.FillRectangle(brush,i*4,12-heights[i]/2,2,heights[i]);
                    break;
                case "pattern":
                    for(int i=0;i<12;i++){
                        if(i is 0 or 3 or 5 or 10)g.FillRectangle(brush,i%4*6,4+i/4*6,4,4);
                        else g.DrawRectangle(pen,i%4*6+1,5+i/4*6,2,2);
                    }
                    break;
                case "clear":
                    g.DrawLine(pen,5,5,19,19);g.DrawLine(pen,5,19,19,5);
                    break;
                case "send":
                    g.DrawLines(pen,new Point[]{new(3,14),new(3,20),new(21,20),new(21,14)});
                    g.DrawLine(pen,12,3,12,15);
                    g.DrawLines(pen,new Point[]{new(5,10),new(12,3),new(19,10)});
                    break;
                default:
                    g.DrawPolygon(pen,new Point[]{new(12,2),new(1,21),new(23,21)});
                    g.FillRectangle(brush,11,9,2,6);g.FillRectangle(brush,11,17,2,2);
                    break;
            }
        };
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==(Keys.Control|Keys.C)){
            try{Clipboard.SetText(page.Heading+"\r\n\r\n"+page.Text+(expanded?"\n\n"+page.Expander?.Text:""));}
            catch(System.Runtime.InteropServices.ExternalException){}
            return true;
        }
        if(keyData is Keys.PageDown or Keys.PageUp or Keys.Home or Keys.End){
            int h=content.ClientSize.Height;
            int y=keyData switch{Keys.Home=>0,Keys.End=>content.VerticalScroll.Maximum,
                _=>-content.AutoScrollPosition.Y+(keyData==Keys.PageUp?-h:h)};
            content.AutoScrollPosition=new(0,Math.Max(0,y));
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void Dispose(bool disposing){
        if(disposing)numbers?.Dispose();
        base.Dispose(disposing);
    }
}
