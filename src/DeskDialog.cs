using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VolcaDesk;

enum DialogPage { Options, Report, About }

sealed class DeskDialog:SkinnedDialog {
    internal const string Email="szymon.groth@gmail.com";
    internal const string Release="VolcaDesk "+Desk.VersionNumber+" beta";
    readonly Workspace workspace;
    readonly ComboBox language,theme;
    readonly CheckBox loop,editor;
    readonly TextBox details=new();
    readonly Label status=new();
    string T(string key)=>workspace.T(key);
    internal Action<string> OpenMail=uri=>Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
    internal Action<string> CopyText=Clipboard.SetText;

    internal DeskDialog(Workspace ws,DialogPage page):base(ws.Theme,ws.Language){
        SuspendLayout();
        workspace=ws;
        language=new DeckList(Skin);theme=new DeckList(Skin);
        loop=new DeckCheck(Skin);editor=new DeckCheck(Skin);
        string title=T(page switch{DialogPage.Options=>"Ustawienia",DialogPage.Report=>"Zgłoś błąd",_=>"O programie"});
        int height=page switch{DialogPage.Options=>334,DialogPage.About=>283,_=>424};
        ClientSize=new(484,height);
        var header=Line(title,0,0,234,60);
        header.BackColor=Skin.Stripe;
        header.ForeColor=Skin.Text;header.Font=HeadingFont;
        header.Padding=new(18,0,0,0);
        var version=Line(Release,234,0,250,60);
        version.Padding=new(0,0,20,0);
        version.Font=Strong;version.TextAlign=ContentAlignment.MiddleRight;
        version.ForeColor=Skin.Accent;
        version.BackColor=header.BackColor;
        Line("",0,60,484,2).BackColor=Skin.Accent;

        int bottom=height-56;
        Line("",20,bottom,444,1).BackColor=Skin.Line;
        var close=ActionButton(T(page==DialogPage.Options?"Anuluj":"Zamknij"),page==DialogPage.About?356:20,bottom+12,108);
        close.DialogResult=DialogResult.Cancel;
        CancelButton=close;
        switch(page){
            case DialogPage.Options:
                Options(bottom);
                break;
            case DialogPage.About:
                Line(T("Edytor sampli i patternów dla KORG volca sample 2"),20,74,444,29).Font=Strong;
                Line(T("Cały kod VolcaDesk powstał metodą vibe coding z pomocą AI."),20,105,444,44);
                Contact(154,false);
                var check=ActionButton(T("Sprawdź aktualizacje"),20,bottom+12,300,true);
                check.Click+=async (_,_)=>{
                    check.Enabled=false;check.Text=T("Sprawdzam…");
                    try{await workspace.Main.CheckForUpdates(this);}
                    finally{if(!IsDisposed){check.Text=T("Sprawdź aktualizacje");check.Enabled=true;}}
                };
                ActiveControl=close;
                break;
            case DialogPage.Report:
                Contact(72,true);
                Line(T("Opisz problem i kroki, które do niego prowadzą."),20,126,444,26).Font=Strong;
                details.Bounds=new(20,155,444,115);
                details.Multiline=details.AcceptsReturn=true;
                details.ScrollBars=ScrollBars.Vertical;
                details.AccessibleName=T("Opis błędu");
                Controls.Add(details);
                Line(T("Windows otworzy szkic w programie pocztowym. Wyślesz go samodzielnie. Program nie dodaje plików ani logów."),20,274,444,44);
                ActionButton(T("Kopiuj opis"),150,bottom+12,130).Click+=(_,_)=>Copy(ReportBody());
                var mail=ActionButton(T("Otwórz pocztę"),288,bottom+12,176,true);
                mail.Click+=(_,_)=>Compose(true);
                ActiveControl=details;
                break;
        }
        Frame("VolcaDesk");
        Text="VolcaDesk  •  "+title;
        ResumeLayout(true);
    }
    Label Line(string text,int x,int y,int width,int height){
        var line=new Label{Text=text,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,Bounds=new(x,y,width,height)};
        Controls.Add(line);
        return line;
    }
    Button ActionButton(string caption,int x,int y,int width,bool primary=false){
        var button=new DeckKey(Skin,primary){Text=caption,Bounds=new(x,y,width,32),Font=primary?Strong:Font};
        Controls.Add(button);
        return button;
    }
    void Options(int bottom){
        void List(ComboBox box,string caption,int y,string[] choices,int selection){
            Line(caption,20,y,175,29).Font=Strong;
            box.AccessibleName=caption;
            box.Items.AddRange(choices);
            box.SelectedIndex=selection;
            box.Bounds=new(202,y+3,262,25);
            Controls.Add(box);
        }
        List(language,T("Język"),81,["Polski","English","Deutsch","Español","简体中文"],(int)workspace.Language);
        List(theme,T("Kolorystyka"),123,[T("Klasyczna"),T("Jasna Volca"),"Studio","Winamp"],(int)workspace.Theme);
        void Option(CheckBox box,string caption,int y,bool value){
            box.Text=T(caption);box.Checked=value;
            box.Bounds=new(21,y,442,30);
            Controls.Add(box);
        }
        Option(loop,"Zapętlaj odsłuch patternów",168,workspace.Main.Audio.LoopPattern);
        Option(editor,"Otwieraj edytor po wyborze patternu lub tracku",202,workspace.AutoEditor);
        Line(T("Zmiany obowiązują po zastosowaniu, bez restartu programu."),20,237,444,36).ForeColor=Skin.Muted;
        var ok=ActionButton(T("Zastosuj"),334,bottom+12,130,true);
        ok.DialogResult=DialogResult.OK;AcceptButton=ok;
        ActiveControl=language;
    }
    internal void Apply()=>workspace.ApplySettings((UiLanguage)language.SelectedIndex,(Appearance)theme.SelectedIndex,loop.Checked,editor.Checked);
    void Contact(int y,bool report){
        var link=new LinkLabel{Text=Email,Bounds=new(20,y,276,36),TextAlign=ContentAlignment.MiddleLeft,
            Font=Strong,LinkColor=Skin.Accent,ActiveLinkColor=Skin.Text,VisitedLinkColor=Skin.Accent};
        link.LinkClicked+=(_,_)=>Compose(report);
        Controls.Add(link);
        ActionButton(T("Kopiuj adres"),310,y+2,154).Click+=(_,_)=>Copy(Email);
        status.Bounds=new(20,report?320:192,444,report?44:32);
        status.TextAlign=ContentAlignment.MiddleLeft;
        status.UseMnemonic=false;
        Controls.Add(status);
    }
    string ReportBody()=>Release+"\r\n\r\n"+details.Text.Trim();
    void Copy(string text){
        try{
            CopyText(text);
            status.Text=T("Skopiowano do schowka.");
        }catch(ExternalException){status.Text=T("Schowek jest zajęty. Spróbuj ponownie.");}
    }
    void Compose(bool report){
        string uri="mailto:"+Email;
        bool tooLong=false;
        if(report){
            uri+="?subject="+Uri.EscapeDataString(Release+" – "+T("Zgłoś błąd"));
            // Zachowaj temat i pełny opis w oknie, jeśli klient mógłby obciąć długi adres mailto.
            string body="&body="+Uri.EscapeDataString(ReportBody());
            tooLong=uri.Length+body.Length>1900;
            if(!tooLong)uri+=body;
        }
        try{
            OpenMail(uri);
            status.Text=tooLong?T("Długi opis skopiuj przyciskiem „Kopiuj opis” i wklej do wiadomości."):
                T("Jeśli poczta się nie otworzyła, skopiuj adres do swojej poczty.");
        }catch(Exception e) when(e is Win32Exception or InvalidOperationException or NotSupportedException or ExternalException){
            status.Text=T("Nie udało się otworzyć poczty. Skopiuj adres i użyj swojej poczty.");
        }
    }
}
