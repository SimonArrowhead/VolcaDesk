# Draw the classic VDESK panel at 3x scale for high-DPI wizard pages. No external assets.
param([string]$Folder, [string]$Version)
Add-Type -AssemblyName System.Drawing
if (-not ('VolcaSetupArt' -as [type])) {
    $drawing = @([System.Drawing.Graphics].Assembly.Location)
    if ($PSVersionTable.PSEdition -eq 'Core') {
        $drawing += @([System.Drawing.Color].Assembly.Location, 'System.Drawing.dll', 'System.ComponentModel.Primitives.dll')
    }
    Add-Type -ReferencedAssemblies $drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

public static class VolcaSetupArt {
    const int Ink=0x292a2b, Led=0xff514b, Panel=0x1d1d1f, White=0xfafaf8;
    static Color C(int rgb) { return Color.FromArgb(255,Color.FromArgb(rgb)); }
    static void Box(Graphics g,int color,float x,float y,float w,float h) {
        using(var b=new SolidBrush(C(color))) g.FillRectangle(b,x,y,w,h);
    }
    static void Fade(Graphics g,int top,int bottom,int x,int y,int w,int h) {
        var r=new Rectangle(x,y,w,h);
        using(var b=new LinearGradientBrush(r,C(top),C(bottom),90f)) g.FillRectangle(b,r);
    }
    static void Label(Graphics g,string value,int color,float x,float y,float size,bool logo=false) {
        using(var font=new Font(logo?"Arial Black":"Consolas",size,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(C(color)))
        using(var f=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center })
            g.DrawString(value,font,b,x,y,f);
    }
    static void Digit(Graphics g,int x,int mask) {
        for(int i=0;i<7;i++) {
            int color=(mask&(1<<i))!=0?Led:0x402725;
            if(i%3==0) Box(g,color,x+2,i==0?54:i==3?81:67.5f,13,2.5f);
            else Box(g,color,x+(i<3?15:0),i==1||i==5?56.5f:70,2.5f,11);
        }
    }
    public static void Paint(string folder,string version,string icon) {
        using(var image=new Bitmap(492,942,PixelFormat.Format24bppRgb)) {
            using(var g=Graphics.FromImage(image)) {
                g.ScaleTransform(3,3);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Fade(g,0xf7f7f5,0xcececb,0,0,164,314);
                for(int y=15;y<=27;y+=3) {
                    Box(g,0xb0b0ad,10,y,28,1);Box(g,White,10,y+1,28,1);
                    Box(g,0xb0b0ad,126,y,28,1);Box(g,White,126,y+1,28,1);
                }
                Label(g,"VDESK",0x787879,82,21,19,true);
                Box(g,White,10,42,144,111);Box(g,0x535456,10,41,144,111);
                Box(g,Panel,11,42,142,109);
                Digit(g,23,6);Digit(g,45,91);Digit(g,67,63);
                Label(g,"BPM",White,123,62,11);
                for(int j=0;j<7;j++) Box(g,j<5?Led:0x493435,103+j*6,75,5,5);
                for(int x=18;x<147;x+=16)Box(g,0x3c3d40,x,94,0.5f,46);
                for(int y=94;y<=140;y+=23)Box(g,0x3c3d40,18,y,128,0.5f);
                var rand=new Random(16);
                for(int i=0;i<256;i++){
                    double t=i%64;
                    double amp=(i/64%2==0?21:15)*Math.Exp(-t/21)*(0.35+0.65*rand.NextDouble());
                    Box(g,White,18+i*0.5f,117-(float)amp,0.5f,Math.Max(1f,2*(float)amp));
                }
                Box(g,Led,82,94,1,46);
                for(int k=0;k<4;k++)Box(g,Led,79+k,94+k,7-2*k,1);
                for(int i=0;i<16;i++){
                    int x=11+i%4*36,y=165+i/4*29;
                    bool lit=i==0 || i==4 || i==7 || i==10 || i==12;
                    Box(g,0x747476,x,y,34,26);
                    Box(g,White,x,y,33,25);
                    Fade(g,lit?0xda4442:0xffffff,lit?0xa51f28:0xc2c2bf,x+1,y+1,32,24);
                    Label(g,(i+1).ToString("00"),lit?White:Ink,x+17,y+14,11);
                }
                Box(g,0xb0b0ae,11,288,142,1);Box(g,White,11,289,142,1);
                Label(g,version+"   BETA",Ink,82,301,9);
            }
            image.Save(System.IO.Path.Combine(folder,"Panel.bmp"),ImageFormat.Bmp);
        }
        using(var image=new Bitmap(165,165,PixelFormat.Format24bppRgb)) {
            // The .ico holds PNG images. Read the 128 px frame directly on .NET Framework too.
            byte[] data=System.IO.File.ReadAllBytes(icon);
            int entry=6;
            while(entry<6+16*BitConverter.ToUInt16(data,4) && data[entry]!=128)entry+=16;
            using(var g=Graphics.FromImage(image))
            using(var png=new System.IO.MemoryStream(data,BitConverter.ToInt32(data,entry+12),BitConverter.ToInt32(data,entry+8)))
            using(var mark=Image.FromStream(png)){
                g.Clear(C(Panel));g.DrawImage(mark,new Rectangle(19,19,128,128));
            }
            image.Save(System.IO.Path.Combine(folder,"Mark.bmp"),ImageFormat.Bmp);
        }
    }
}
'@
}
[VolcaSetupArt]::Paint($Folder,$Version,(Join-Path $PSScriptRoot '..\src\VD.ico'))
