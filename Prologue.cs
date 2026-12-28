using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;

// One foreground-only scene. Time is independent of the WinForms timer rate.
internal sealed class Prologue : IDisposable {
    internal const int DurationMs=7800;
    readonly Portrait portrait;
    readonly Bitmap frame;
    readonly int[] output,column,fraction;
    readonly ParallelOptions parallel=new ParallelOptions {MaxDegreeOfParallelism=6};
    readonly GraphicsPath title=new GraphicsPath();
    readonly Font chinese=new Font("Microsoft YaHei UI",34,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font name=new Font("SimSun",32,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font small=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font hint=new Font("Microsoft YaHei UI",17,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly double[] stars=new double[144];
    static double S(double t) {return Entrance.Ease(t);}
    static double Ramp(double ms,double start,double length) {return S((ms-start)/length);}
    static Color Ink(int color,double a) {
        return Color.FromArgb((int)Math.Round(Math.Min(1,Math.Max(0,a))*255),Color.FromArgb(color));
    }
    internal static byte Opacity(double ms) {
        return (byte)Math.Round(255*Ramp(ms,0,165)*(1-Ramp(ms,7140,660)));
    }
    internal Prologue(Bitmap artwork,Size window) {
        frame=new Bitmap(window.Width,window.Height,PixelFormat.Format32bppPArgb);
        output=new int[window.Width*window.Height];
        column=new int[window.Width];fraction=new int[window.Width];
        portrait=new Portrait(artwork);
        using(var family=new FontFamily("Segoe UI"))
            title.AddString("ChatGPT",family,(int)FontStyle.Bold,127,new PointF(0,0),StringFormat.GenericTypographic);
        var random=new Random(712);
        for(int i=0;i<stars.Length;i++) stars[i]=random.NextDouble();
    }
    // Hold the smile before settling. A second, slower movement brings the
    // near eye to the same position as the one in the resting wallpaper.
    static double PoseTime(double ms) {
        if(ms<2060) return 0;
        if(ms<3870) return (ms-2060)*1370/1810;
        if(ms<5300) return 1370+90*(ms-3870)/1430;
        return Math.Min(2179,1460+(ms-5300)*719/1460);
    }
    // 8-bit fixed-point interpolation. Red and blue use separate lanes of the same integer.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Mix(int a,int b,int f) {
        return ((((a&0xff00ff)*(256-f)+(b&0xff00ff)*f)>>8)&0xff00ff)
            | ((((a&0xff00)*(256-f)+(b&0xff00)*f)>>8)&0xff00);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Sample(int[] plate,int i,int stride,int fx,int fy) {
        return Mix(Mix(plate[i],plate[i+1],fx),Mix(plate[i+stride],plate[i+stride+1],fx),fy);
    }
    // Compute the mapping once per column. A single pass handles dolly, pan
    // and the crossfade from ink, avoiding two full GDI+ resizes every tick.
    void Project(double left,double top,double scale,double alpha) {
        int w=frame.Width,h=frame.Height,W=portrait.Width,H=portrait.Height;
        int fade=(int)Math.Round(alpha*256);
        int[] primary=fade==256?portrait.ColorPlate:portrait.Lines;
        for(int x=0;x<w;x++) {
            double at=(x-left+0.5)/scale-0.5;
            column[x]=at<0 || at>=W?-1:Math.Min((int)at,W-2);
            at=Math.Min(at,W-1);
            fraction[x]=(int)((at-column[x])*256);
        }
        Parallel.For(0,h,parallel,delegate(int y) {
            double at=(y-top+0.5)/scale-0.5;
            int row=Math.Min(H-2,Math.Max(0,(int)at))*W, fy=(int)((at-(int)at)*256);
            int p=y*w;
            for(int x=0;x<w;x++,p++) {
                if(column[x]<0 || at<0 || at>=H-1) {output[p]=unchecked((int)0xfffcfaff);continue;}
                int i=row+column[x],fx=fraction[x];
                int c=Sample(primary,i,W,fx,fy);
                if(fade>0 && fade<256) c=Mix(c,Sample(portrait.ColorPlate,i,W,fx,fy),fade);
                output[p]=c|unchecked((int)0xff000000);
            }
        });
        var d=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try {Marshal.Copy(output,0,d.Scan0,output.Length);} finally {frame.UnlockBits(d);}
    }
    static void Wash(Graphics g,RectangleF r,int color,double left,double right,bool vertical=false) {
        if(left<=0 && right<=0) return;
        using(var b=new LinearGradientBrush(r,Ink(color,left),Ink(color,right),vertical?90f:0f))
            g.FillRectangle(b,r);
    }
    RectangleF Camera(double ms) {
        float w=frame.Width,h=frame.Height;
        double reveal=Ramp(ms,1640,1120), settle=Ramp(ms,5430,1900);
        double drift=1-Ramp(ms,60,5390);
        double scale=h/941.0*(1.015+0.089*drift);
        double left=w-scale*1672;
        double top=0.40*h-scale*374;
        if(w/h<1.65) {
            scale=Math.Min(scale,w/1320.0);
            left=0.708*w-scale*1185;
            top=h*0.396-scale*374;
        }
        if(w/h<1.0) {
            scale=Math.Min(h/941.0,w/805.0)*(1+0.06*drift);
            left=w*0.5-scale*1185;
            top=h*0.337-scale*374;
        }
        if(portrait.Front) {
            double endScale=1.275*h/992;
            scale+=(endScale-scale)*settle;
            left+=(w-h*176/992.0-endScale*1055-left)*settle;
            top+=(h*370/992.0-endScale*374-top)*settle;
        } else {
            scale=h/992.0*(1+0.145*(1-settle)+0.07*drift);
            left=w-scale*1586;
            top=h*0.38-scale*371;
        }
        portrait.Pose(PoseTime(ms));
        Project(left,top,scale,reveal);
        return new RectangleF((float)left,(float)top,(float)(scale*portrait.Width),(float)(scale*portrait.Height));
    }
    void Background(Graphics g,RectangleF rect,double ms) {
        float w=frame.Width,h=frame.Height;
        // Blend the plate into the background beyond the edges of a wide or tall viewport.
        if(rect.Left>=-3) Wash(g,new RectangleF(rect.Left-2,0,Math.Min(w*0.25f,rect.Width*0.2f),h),0xfcfaff,1,0);
        if(rect.Bottom<h+3) Wash(g,new RectangleF(0,rect.Bottom-h*0.17f,w,h*0.17f+3),0xfcfaff,0,1,true);
        if(rect.Top>=-3) Wash(g,new RectangleF(0,rect.Top-2,w,h*0.11f),0xfcfaff,1,0,true);
        if(w/h<1.0) Wash(g,new RectangleF(0,h*0.45f,w,h*0.32f),0xfcfaff,0,1,true);
        if(w<h) using(var b=new SolidBrush(Color.FromArgb(252,250,255))) g.FillRectangle(b,0,h*0.77f,w,h*0.23f+1);
        double veil=(1-Ramp(ms,80,930))*0.93+Ramp(ms,6660,950)*0.56;
        if(veil>0) using(var b=new SolidBrush(Ink(0xfdfbff,veil))) g.FillRectangle(b,0,0,w,h);
        if(w>=h) Wash(g,new RectangleF(0,0,w*0.52f,h),0xfaf6ff,0.83,0);
    }
    void Particles(Graphics g,double ms) {
        double life=Ramp(ms,155,720)*(1-Ramp(ms,6700,640));
        for(int i=0;i<stars.Length;i+=3) {
            double speed=stars[i+2], phase=i*13+ms*(0.0017+speed*0.0012);
            float x=(float)(1600*stars[i]+28*Math.Sin(phase*0.28));
            float y=(float)((900*stars[i+1]+940-ms*(0.008+0.013*speed))%940-20);
            if(x>830 && y>215 && y<630) continue;
            if(x<663 && y>315 && y<634) continue;
            float r=(float)(0.65+speed*2);
            double a=life*(0.42+0.30*Math.Cos(phase));
            using(var brush=new SolidBrush(Ink(0xa775d7,a))) {
                if(i%12==0) {
                    r*=2.3f;
                    g.FillPolygon(brush,new[]{new PointF(x,y-r),new PointF(x+1,y-1),new PointF(x+r*0.74f,y),new PointF(x+1,y+1),
                        new PointF(x,y+r),new PointF(x-1,y+1),new PointF(x-r*0.74f,y),new PointF(x-1,y-1)});
                } else g.FillEllipse(brush,x-r/2,y-r/2,r,r);
            }
        }
        double wave=Ramp(ms,1470,1590);
        if(wave>0 && wave<1)
            Awakening.Light(g,(float)(1750-wave*2050),386,303,731,0xffffff,0.72*Math.Sin(wave*Math.PI));
        double light=Ramp(ms,2900,3450);
        if(light>0 && light<1)
            Awakening.Light(g,(float)(758+120*light),266,158,255,0xfff5ff,0.38*Math.Sin(light*Math.PI));
    }
    static void Text(Graphics g,string value,Font font,int rgb,double a,float x,float y) {
        if(a<=0) return;
        using(var brush=new SolidBrush(Ink(rgb,a))) g.DrawString(value,font,brush,x,y,StringFormat.GenericTypographic);
    }
    static void Seal(Graphics g,double a,double t) {
        if(a<=0) return;
        var state=g.Save();
        g.TranslateTransform(158,194);
        g.RotateTransform((float)(20*(1-t)));
        using(var outline=new Pen(Ink(0x8963bc,a),1.75f))
        using(var glass=new SolidBrush(Ink(0xe7d6ff,a*0.44))) {
            for(int i=0;i<6;i++) {
                using(var path=new GraphicsPath()) {
                    path.AddBezier(1,-7,-9,-18,-4,-31,0,-37);
                    path.AddBezier(0,-37,11,-30,18,-13,1,-7);
                    g.FillPath(glass,path);g.DrawPath(outline,path);
                }
                g.RotateTransform(60);
            }
        }
        using(var line=new Pen(Ink(0xc29bda,a),1)) {
            g.DrawPolygon(line,new[]{new Point(0,-47),new Point(42,0),new Point(0,47),new Point(-42,0)});
        }
        using(var b=new SolidBrush(Ink(0x744497,a))) g.FillPolygon(b,new[]{new Point(0,-10),new Point(6,0),new Point(0,10),new Point(-6,0)});
        g.Restore(state);
    }
    void Lettering(Graphics g,double ms,bool narrow) {
        double outTime=1-Ramp(ms,6040,940);
        double intro=Ramp(ms,490,870), head=Ramp(ms,2130,1050)*outTime;
        double titleAlpha=intro*outTime;
        if(!narrow) {
            Seal(g,head,head);
            Text(g,"白发紫瞳 · 龙娘",name,0x5a396e,head,224,159);
            Text(g,"D R A G O N   M A I D E N",small,0x916da6,head,226,210);
        }
        var state=g.Save();
        g.TranslateTransform(115,(float)(325+(1-intro)*21));
        using(var ink=new LinearGradientBrush(new Point(0,0),new Point(541,94),Ink(0x503660,titleAlpha),Ink(0xa475ce,titleAlpha)))
            g.FillPath(ink,title);
        g.Restore(state);
        float length=(float)(506*Ramp(ms,835,1130)*outTime);
        if(length>1) {
            using(var line=new Pen(Ink(0xaf86c8,titleAlpha*0.76),1.3f)) g.DrawLine(line,122,500,122+length,500);
            float x=122+length;
            using(var b=new SolidBrush(Ink(0xa379c3,titleAlpha))) g.FillPolygon(b,new[]{new PointF(x,495),new PointF(x+5,500),
                new PointF(x,505),new PointF(x-5,500)});
        }
        double wake=Ramp(ms,1060,570)*(1-Ramp(ms,2320,485));
        double back=Ramp(ms,3010,600)*outTime;
        Text(g,"龙娘正在苏醒…",chinese,0x664784,wake,120,523);
        Text(g,"欢迎回来，搭档。",chinese,0x60427c,back,120,(float)(523+9*(1-back)));
        Text(g,"A W A K E N I N G",small,0x9473ab,wake,123,586);
        Text(g,"W E L C O M E   B A C K",small,0x9473ab,back,123,586);
    }
    internal Bitmap Draw(double ms) {
        float w=frame.Width,h=frame.Height;
        var bounds=Camera(ms);
        using(var g=Graphics.FromImage(frame)) {
            Background(g,bounds,ms);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var normal=g.Save();
            g.ScaleTransform(w/1600,h/900);
            Particles(g,ms);
            g.Restore(normal);
            bool narrow=w<h;
            float scale=Math.Min(w/1600,h/900);
            if(narrow) scale=w/875;
            normal=g.Save();
            g.TranslateTransform(narrow?0:Math.Max(0,(w-1600*scale)*0.16f),narrow?h*0.74f-scale*465:0.5f*(h-900*scale));
            g.ScaleTransform(scale,scale);
            Lettering(g,ms,narrow);
            if(!narrow) Flight.Draw(g,ms);
            g.Restore(normal);
            double hintAlpha=Ramp(ms,350,640)*(1-Ramp(ms,6710,520));
            float fs=Math.Max(0.73f,Math.Min(w/910,h/900));
            g.TranslateTransform(narrow?0.13f*w:0.075f*w,h-68*fs);
            g.ScaleTransform(fs,fs);
            Text(g,"C O D E X",small,0x735887,hintAlpha,0,0);
            using(var p=new Pen(Ink(0xad8dc1,hintAlpha),1))g.DrawLine(p,99,11,141,11);
            Text(g,"按 Esc 或单击跳过",hint,0x725783,hintAlpha,160,-2);
        }
        return frame;
    }
    public void Dispose() {
        frame.Dispose();portrait.Dispose();title.Dispose();
        chinese.Dispose();name.Dispose();small.Dispose();hint.Dispose();
    }
}
