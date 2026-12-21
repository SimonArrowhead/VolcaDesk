using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace VolcaDesk;

abstract partial class DeckWindow {
    Graphics g=null!;
    protected Graphics Canvas=>g;
    protected const int edge=0x535456,hilite=0xffffff,red=0xc7232e,led=0xff514b,ink=0x292a2b,white=0xfafaf8;
    protected const int muted=0xaaaaac,selected=0xb7222a,pale=0xe6e5e3,screen=0x1d1d1f;
    protected Appearance Theme=>Workspace.Theme;
    protected bool IsVolca=>Theme==Appearance.Volca;
    protected bool Classic=>Theme==Appearance.Classic;
    protected bool IsWinamp=>Theme==Appearance.Winamp;
    protected const int phosphor=0x40ff58,gold=0xffce68;
    protected int FrameText=>IsWinamp?0xf0f0f7:ink;
    protected int FrameDetail=>IsWinamp?0xc1c4d7:edge;
    protected int Signal=>IsWinamp?phosphor:led;
    internal sealed record TableColors(int Background,int Stripe,int Hover,int Selection,int Text,int Number,int Muted,int Highlight){
        public static readonly TableColors Dark=new(screen,0x252527,0x434345,selected,pale,led,muted,white);
        public static readonly TableColors Pearl=new(0xedecea,0xdedcda,0xfdfcfb,0xfff9f6,0x232122,0x393638,0x565354,0x971c22);
        public static readonly TableColors Silver=new(0xc3c0bf,0xb9b6b5,0xe3e0de,0xfff9f6,0x191818,0x191818,0x393737,0x971c22);
        public static readonly TableColors Steel=new(0xf4f5f6,0xe3e6e8,0xc9d0d5,0x353a40,0x24282c,0x40464c,0x545a60,white);
        public static readonly TableColors Graphite=new(0x282c30,0x32373b,0x484e54,0x454c51,0xf3f4f4,0xd2d8dc,0xb7bec3,white);
        public static readonly TableColors Winamp=new(0x030605,0x080e0c,0x15312a,0x142099,0x54f76a,0x91ff6c,0x95ac99,white);
    }
    protected TableColors ListColors=>ListPalette(Theme);
    internal static TableColors ListPalette(Appearance theme)=>theme switch {
        Appearance.Volca=>TableColors.Pearl,Appearance.Studio=>TableColors.Steel,Appearance.Winamp=>TableColors.Winamp,_=>TableColors.Dark
    };
    protected TableColors TrackColors=>Theme switch {
        Appearance.Volca=>TableColors.Silver,Appearance.Studio=>TableColors.Graphite,_=>ListColors
    };
    protected void RowBackground(TableColors colors,int x,int y,int w,int h,int index,bool active,bool over){
        if(active || over || index%2!=0)
            Box(x,y,w,h,active?colors.Selection:over?colors.Hover:colors.Stripe);
        if(active && !Classic)Box(x,y,3,h,IsVolca?red:IsWinamp?gold:led);
    }
    protected static Color C(int rgb)=>Color.FromArgb(255,Color.FromArgb(rgb));
    protected void Box(int x,int y,int w,int h,int color){using var b=new SolidBrush(C(color));g.FillRectangle(b,x,y,w,h);}
    protected void Gradient(int x,int y,int w,int h,int top,int bottom){
        using var b=new LinearGradientBrush(new Rectangle(x,y,w,h),C(top),C(bottom),90f);g.FillRectangle(b,x,y,w,h);
    }
    protected void Rim(int x,int y,int w,int h,int a,int b){
        Box(x,y,w,1,a);Box(x,y,1,h,a);Box(x,y+h-1,w,1,b);Box(x+w-1,y,1,h,b);
    }
    protected void Label(string s,int x,int y,int w,int h,int size,int color,bool bold=false,bool mono=false,int align=0){
        using var brush=new SolidBrush(C(color));
        string font=Workspace.Language==UiLanguage.ChineseSimplified && s.Any(c=>c is >= '\u3400' and <= '\u9fff')?
            "Microsoft YaHei UI":mono?"Consolas":"Tahoma";
        using var f=new Font(font,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        using var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=(StringAlignment)align,
            Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(s,f,brush,new RectangleF(x,y,w,h),fmt);
    }
    protected void Panel(int x,int y,int w,int h,int fill=screen){
        if(IsWinamp){
            Rim(x,y,w,h,0x10101c,0x898ba8);Rim(x+1,y+1,w-2,h-2,0x05050d,0x46485e);
            Box(x+2,y+2,w-4,h-4,fill==screen?0x030605:fill);
            return;
        }
        Rim(x,y,w,h,edge,hilite);Rim(x+1,y+1,w-2,h-2,fill==screen?0x101010:0x858585,0x767676);Box(x+2,y+2,w-4,h-4,fill);
    }
    protected void Button(int id,int x,int y,int w,int h){
        bool pushed=down==id && hover==id;
        if(IsWinamp){
            Box(x,y,w,h,0x10101a);
            Gradient(x+2,y+2,w-4,h-4,pushed?0x818a94:hover==id?0xf8faff:0xd9e1eb,pushed?0xbcc4cc:0x9ca6b1);
            Rim(x+1,y+1,w-2,h-2,pushed?0x424859:white,pushed?white:0x424859);
            Rim(x+2,y+2,w-4,h-4,pushed?0x68707c:0xe4e8f0,pushed?0xe4e8f0:0x68707c);
            return;
        }
        Box(x,y,w,h,edge);
        Gradient(x+2,y+2,w-4,h-4,pushed?0xaaa9a8:hover==id?0xffffff:0xf9f9f8,pushed?0xe6e5e4:hover==id?0xe1e0de:0xbebebb);
        Rim(x+1,y+1,w-2,h-2,pushed?ink:0xffffff,pushed?white:0x969595);
    }
    protected void Stripe(int x,int y,int w){
        if(IsWinamp){
            for(int i=0;i<4;i++){Box(x,y+i*3,w,1,i==0?0xffe6a3:gold);Box(x,y+1+i*3,w,1,0x9e702e);}
            return;
        }
        for(int i=0;i<4;i++){Box(x,y+i*3,w,1,0xa4a4a2);Box(x,y+1+i*3,w,1,0xffffff);}
    }

    protected void ScrollBar(int top,int height,int first,int max,TableColors colors){
        Box(W-38,top,20,height,IsWinamp?0x292a40:colors==TableColors.Dark || colors==TableColors.Graphite?0x444444:0xb0b0af);
        int y=top+(max==0?0:(height-20)*first/max);
        Button(ScrollId,W-37,y,18,20);
        for(int i=6;i<=14;i+=4)Box(W-33,y+i,10,1,edge);
    }
    protected void EmptyBank(string heading){
        Panel(13,36,W-26,H-66,ListColors.Background);
        var r=ReceiveButton;
        Label(T(heading),18,r.Top-32,W-36,26,17,ListColors.Number,true,true,1);
        Button(ReceiveAction,r.X,r.Y,r.Width,r.Height);
        Label(T(Workspace.Main.ReceiveLabel),r.X,r.Y,r.Width,r.Height,13,ink,true,false,1);
    }
    internal static (int Top,int Bottom,int Title) FramePalette(Appearance theme)=>theme switch{
            Appearance.Volca=>(0xfaf9f8,0xe5e2e0,0xf0edeb),
            Appearance.Studio=>(0xe6e9eb,0xb5babf,0xd0d5d9),
            Appearance.Winamp=>(0x434462,0x222236,0x1d1e30),
            _=>(0xf7f7f5,0xcececb,0xe0e0de)
        };
    protected override void OnPaint(PaintEventArgs e){
        if(ClientSize.Width<=0 || ClientSize.Height<=0)return;
        g=e.Graphics;g.ScaleTransform(ScaleUI,ScaleUI);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        var (topColor,bottomColor,titleColor)=FramePalette(Theme);
        int frameHeight=RolledUp?BarHeight:H;
        Gradient(0,0,W,frameHeight,topColor,bottomColor);
        if(IsWinamp){
            Rim(0,0,W,frameHeight,0x9899b7,0x090914);
            Rim(1,1,W-2,frameHeight-2,0x67698d,0x161624);
            Rim(4,4,W-8,24,0x131320,0x666988);
        }else{
            Rim(0,0,W,frameHeight,hilite,edge);Rim(2,2,W-4,frameHeight-4,0xeaeae7,0xa0a09c);
        }
        Box(5,5,W-10,22,titleColor);
        int middle=W/2;
        int titleLeft=IsMain?GuideButton.Right+7:HasMenu?MenuButton.Right+7:10;
        Stripe(titleLeft,11,middle-TitleWidth/2-titleLeft);
        Stripe(middle+TitleWidth/2,11,W-59-middle-TitleWidth/2);
        if(HasMenu){
            var button=MenuButton;
            Button(MenuId,button.X,button.Y,button.Width,button.Height);
            for(int i=0;i<5;i++)Box(button.X+5+i,button.Y+7+i,10-2*i,1,ink);
        }
        if(IsMain){
            var help=GuideButton;
            Button(GuideId,help.X,help.Y,help.Width,help.Height);
            Label("?",help.Left,help.Top-1,help.Width,help.Height,14,ink,true,false,1);
            Wordmark.Draw(g,new RectangleF(W/2f-32,8,64,16));
        }
        else{
            if(IsWinamp)Label(T(Title),middle-TitleWidth/2+1,5,TitleWidth,23,13,0x000000,true,false,1);
            Label(T(Title),middle-TitleWidth/2,4,TitleWidth,23,13,FrameText,true,false,1);
        }
        Button(IsMain?MinimizeId:RollId,W-52,7,20,18);
        if(RolledUp){
            Box(W-47,15,10,2,ink);
            Box(W-43,11,2,10,ink);
        }else Box(W-47,IsMain?19:11,10,2,ink);
        Button(CloseId,W-29,7,20,18);Label("×",W-29,5,20,20,17,Classic || hover==CloseId?red:ink,true,false,1);
        if(RolledUp)return;
        DrawBody();
        for(int i=0;i<3;i++)for(int j=0;j<=i;j++)Box(W-9-j*4,H-17+i*4,2,2,FrameDetail);
    }
    protected abstract void DrawBody();
}
