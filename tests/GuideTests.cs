namespace VolcaDesk;

static partial class Tests {
    static void GuideTests(string? preview){
        using var form=new Desk{ProbeUsb=(_,_)=>null};
        form.Show();Application.DoEvents();
        var ws=form.Workspace;
        void Open(Action trigger,int topic){
            Exception? failure=null;
            using var timer=new System.Windows.Forms.Timer{Interval=55};
            timer.Tick+=(_,_)=>{
                var guide=Application.OpenForms.OfType<GuideDialog>().SingleOrDefault();
                if(guide==null)return;
                timer.Stop();
                try{
                    Library.Check(guide.Index==topic,"F1 opens the guide for the active window");
                    guide.Step(1);
                    Library.Check(guide.Index==(topic+1)%7,"Next help topic");
                    if(preview!=null && topic==0){
                        using var image=new Bitmap(guide.Width,guide.Height);
                        guide.DrawToBitmap(image,guide.ClientRectangle);
                        image.Save(Path.ChangeExtension(preview,"guide.png"));
                    }
                    guide.Step(-1);
                    guide.CancelButton!.PerformClick();
                }catch(Exception e){failure=e;guide.Close();}
            };
            timer.Start();
            trigger();
            if(failure!=null)throw failure;
            Library.Check(!timer.Enabled,"Guide was not opened");
        }
        foreach(var lang in Enum.GetValues<UiLanguage>()){
            var chapters=GuideTopic.All(lang);
            Library.Check(chapters.Length==7 && chapters.All(c=>c.Rows.Length==3 && c.Rows.All(l=>l.Text.Length>10)),"Guide content "+lang);
            foreach(var theme in Enum.GetValues<Appearance>()){
                ws.ApplySettings(lang,theme,true,true);
                using var guide=new GuideDialog(ws,ws.Samples);
                Library.Check(guide.Index==1 && guide.Text.Contains(ws.T("Pomoc")),"Localized guide "+lang);
                for(int i=0;i<chapters.Length;i++)guide.Step(1);
                Library.Check(guide.Index==1,"Guide wraparound");
            }
        }
        ws.ApplySettings(UiLanguage.Polish,Appearance.Classic,true,true);
        Open(()=>form.Mouse(42,16,pump:false),0);
        ws.Samples.Reveal();Open(()=>ws.Samples.Press(Keys.F1),1);
        ws.Explorer.Reveal();Open(()=>ws.Explorer.Press(Keys.F1),2);
        ws.Editor.Reveal();Open(()=>ws.Editor.Press(Keys.F1),3);
        ws.Wave.Reveal();Open(()=>ws.Wave.Press(Keys.F1),4);
        ws.Log.Reveal();Open(()=>ws.Log.Press(Keys.F1),6);
        form.Close();
        Console.WriteLine("OK help, F1 topics, skins and languages");
    }
}
