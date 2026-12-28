using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Time is measured from the first visible frame, never from process launch.
internal static class Entrance {
    internal const int FadeMs=440, PortraitMs=2180;
    internal static double Ease(double t) {
        t=Math.Max(0,Math.Min(1,t));
        return t*t*(3-2*t);
    }
    internal static byte Alpha(byte strength, double ms) {
        return (byte)Math.Round(strength*Ease(ms/FadeMs));
    }
    internal static double Open(double ms) {
        double t=Ease((ms-465)/720.0);
        return t+0.65*t*(1-t);
    }
    internal static double Smile(double ms) {
        // Relaxed lips, a smile just after eye contact, then the original expression.
        return -0.38+1.38*Ease((ms-725)/645.0)-Ease((ms-1460)/720.0);
    }
}

// A rig for the right-aligned 1586 x 992 portrait only. The iris stays fixed
// behind the rising lid. All coordinates refer to the original illustration.
internal sealed class Awakening : IDisposable {
    internal static readonly Rectangle Region=new Rectangle(1012,262,574,422);
    readonly Bitmap patch=new Bitmap(Region.Width,Region.Height,PixelFormat.Format32bppArgb);
    readonly int[] original=new int[Region.Width*Region.Height];
    readonly int[] pixels=new int[Region.Width*Region.Height];
    readonly int[] skin=new int[Region.Width*Region.Height];
    readonly PointF[] ribbon=new PointF[2*141];

    static int Index(int x,int y) {return (y-Region.Y)*Region.Width+x-Region.X;}
    static double Ease(double t) {return Entrance.Ease(t);}
    static double Bell(double t) {return Math.Exp(-t*t);}
    internal static int Mix(int a,int b,double t) {
        if(t<=0) return a | unchecked((int)0xff000000);
        if(t>=1) return b | unchecked((int)0xff000000);
        int k=(int)(256*t+0.5), j=256-k;
        return unchecked((int)0xff000000)
            | ((((a&0xff00ff)*j+(b&0xff00ff)*k)>>8)&0xff00ff)
            | ((((a&0xff00)*j+(b&0xff00)*k)>>8)&0xff00);
    }
    // Subpixel sample along a contour, clamped at the right edge of the portrait.
    int Sample(double x,double y) {
        int u=Math.Min((int)x,Region.Right-2), v=(int)y, i=Index(u,v);
        return Mix(Mix(original[i],original[i+1],x-u),
                   Mix(original[i+Region.Width],original[i+Region.Width+1],x-u),y-v);
    }

    // Eyelid guides sampled every 10 pixels from x=1230.
    static readonly int[] Upper={382,385,387,388,388,387,385,382,379,373,367,362,357,352,349,347,345,343,340,338,337,336,337,339,343,348,353,358,363,367};
    static readonly int[] Shut ={393,394,395,395,395,394,394,395,398,401,404,407,409,410,410,409,408,406,404,401,398,394,390,386,382,378,374,371,368,367};
    static double Guide(int[] heights,double x) {
        double p=Math.Max(0,Math.Min(heights.Length-1.001,(x-1230)/10.0));
        int i=(int)p;
        double t=p-i, a=heights[i], b=heights[i+1];
        double slope0=0.5*(b-heights[Math.Max(0,i-1)]);
        double slope1=0.5*(heights[Math.Min(heights.Length-1,i+2)]-a);
        return a+(b-a)*Ease(t)+t*(1-t)*(slope0*(1-t)-slope1*t);
    }
    static float Lid(double x,double open) {
        return (float)(Guide(Shut,x)*(1-open)+Guide(Upper,x)*open);
    }

    internal Awakening(Bitmap art) {
        if(art.Size!=new Size(1586,992)) throw new ArgumentException("Portrait size mismatch.");
        var data=art.LockBits(Region,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            for(int y=0;y<Region.Height;y++)
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),original,y*Region.Width,Region.Width);
        } finally {art.UnlockBits(data);}
        // Soft shadow from the fringe and warm reflected light above the lash line.
        for(int x=1220;x<1530;x++) {
            double top=Guide(Upper,x), side=Ease((x-1222)/19.0)*Ease((1524-x)/37.0);
            for(int y=291;y<451;y++) {
                int i=Index(x,y);
                double left=1276+(390-y)*0.52;
                double edge=Ease((x-left+16)/23.0);
                double weight=side*Ease((y-top+51)/18.0)*Ease((450-y)/12.0);
                double shadow=0.51*Bell((x-1300)/52.0)+0.16*Bell((x-1478)/36.0);
                int tone=Mix(0xfff6f6,0xf2bfd1,shadow+0.16*Bell((y-402)/26.0));
                tone=Mix(tone,0xc77899,0.50*Bell((x-1293)/25.0)*Bell((y-394)/38.0));
                tone=Mix(tone,0xfffaff,0.44*Bell((x-1410)/49.0)*Bell((y-347)/24.0));
                int hair=Mix(0xf9f5ff,0xe6d8f4,0.8*Bell((x-left+18)/15.0));
                if(x<1300) {
                    double border=394+Math.Max(0,x-1264)*1.35;
                    weight*=Ease((border+9-y)/8.0)*Ease((y-366+Math.Max(0,x-1260)*0.72)/13.0);
                }
                skin[i]=Mix(original[i],Mix(hair,tone,edge),weight);
            }
        }
    }

    void Eye(double open) {
        double ink=1-Ease((open-0.83)/0.17);
        double iris=Ease(open/0.19), corner=Ease((open-0.48)/0.47);
        for(int x=1220;x<1530;x++) {
            double line=Lid(x,open);
            double inner=Ease((x-1290)/26.0)*Ease((1508-x)/28.0);
            double width=Ease((x-1250)/50.0)*Ease((1516-x)/47.0);
            double crease=22+5*Math.Sin((x-1350)/41.0);
            double visible=Math.Max(iris*inner,corner);
            for(int y=291;y<451;y++) {
                int i=Index(x,y);
                double d=y-line;
                double reveal=Ease((d-1)/5.0)*visible;
                int lid=skin[i];
                if(d<25 && d>-60) {
                    double tint=width*Ease((d+60)/38.0)*Ease((25-d)/18.0);
                    double v=(d+4)/14;
                    lid=Mix(lid,0xbd6886,tint*0.29/(1+v*v));
                    v=(d+crease)/1.7;
                    lid=Mix(lid,0xc7768c,tint*0.29/(1+v*v));
                    v=(d+1)/6;
                    lid=Mix(lid,0x63193b,tint*0.53/(1+v*v));
                }
                // The top of the iris is shaded by the moving eyelid.
                int eye=original[i];
                if(d>0 && d<18) eye=Mix(eye,0x582a53,inner*0.46*Ease((18-d)/17.0));
                pixels[i]=Mix(original[i],Mix(lid,eye,reveal),ink);
            }
        }
    }

    static void Stroke(Graphics g, int rgb,double opacity,float w,
                       float x,float y,float x1,float y1,float x2,float y2,float u,float v) {
        if(opacity<=0) return;
        using(var pen=new Pen(Color.FromArgb((int)(Math.Min(1,opacity)*255),Color.FromArgb(rgb)),w))
            g.DrawBezier(pen,x,y,x1,y1,x2,y2,u,v);
    }
    static readonly int[] Lashes={1260,1276,1285,1290,1298,1303,1312,1318,1326,1336,1346,1354,1363,1375,1388,1393,1405,1418,1431,1446,1450,1463,1476,1481};
    static readonly int[] Lengths={19,21,29,18,33,23,34,15,23,18,14,22,11,17,12,18,11,15,9,15,10,13,10,7};
    void Lids(Graphics g,double open) {
        double alpha=1-Ease((open-0.83)/0.17);
        float o=(float)open;
        // Tapered, softly inked lid. The tips of the lashes turn up as it opens.
        for(int n=0;n<=140;n++) {
            int x=1230+n*2;
            float y=Lid(x,open);
            float w=(float)((3.8+2.6*Bell((x-1310)/51.0)+2.2*o)*Ease((x-1230)/61.0)*Ease((1509-x)/69.0));
            ribbon[n]=new PointF(x,y-w);
            ribbon[ribbon.Length-1-n]=new PointF(x,y+w*0.68f);
        }
        using(var brush=new LinearGradientBrush(new Point(1230,0),new Point(1510,0),
                Color.FromArgb((int)(242*alpha),61,35,68),Color.FromArgb((int)(227*alpha),126,63,89))) {
            brush.InterpolationColors=new ColorBlend {
                Colors=new[]{Color.FromArgb((int)(215*alpha),107,67,98),Color.FromArgb((int)(255*alpha),68,37,65),
                    Color.FromArgb((int)(250*alpha),83,44,75),Color.FromArgb((int)(245*alpha),83,53,83),
                    Color.FromArgb((int)(181*alpha),190,104,123)},
                Positions=new[]{0f,0.24f,0.39f,0.67f,1f}
            };
            g.FillPolygon(brush,ribbon);
        }
        for(int i=0;i<Lashes.Length;i++) {
            float x=Lashes[i], y=Lid(x,open), length=Lengths[i];
            float sweep=(x-1431)/142f;
            float u=x+length*sweep, v=y+length*(0.93f-2.15f*o)*(1-0.43f*Math.Abs(sweep));
            if(i<4) v-=length*(0.63f-0.81f*o);
            float w=length*0.078f;
            float curve=length*(0.38f-0.72f*o);
            using(var path=new GraphicsPath()) {
                path.AddBezier(x+w,y,x+length*sweep*0.42f+w,y+(v-y)*0.56f+curve*0.29f,
                               u+length*0.16f,v-(v-y)*0.08f,u,v);
                path.AddBezier(u,v,u+length*0.22f,v-(v-y)*0.14f,x+length*sweep*0.52f-w,y+(v-y)*0.44f,x-w,y);
                using(var fill=new SolidBrush(Color.FromArgb((int)(alpha*(i%3==0?153:220)),82,37,66)))
                    g.FillPath(fill,path);
            }
            Stroke(g,0x5c2f48,alpha*0.53,0.72f,x,y,x+length*sweep*0.36f,y+curve,
                u+2,v-curve*0.11f,u,v);
        }
        for(int i=0;i<3;i++) {
            float offset=i==0?-4:i==1?1:4;
            for(int x=1262+i*10;x<1447;x+=36) {
                float y=Lid(x,open)+offset;
                Stroke(g,i==0?0xf6bbca:i==1?0x200f38:0xe78898,alpha*(i==1?0.53:0.42),i==1?1.5f:0.9f,
                    x,y,x+12,Lid(x+12,open)+offset+2,x+24,Lid(x+24,open)+offset,x+36,Lid(x+36,open)+offset-1);
            }
        }
        foreach(int x in new[]{1313,1317,1341,1377,1404,1427,1431,1457}) {
            float y=Lid(x,open);
            Stroke(g,0xffebfa,alpha*0.55f,1.4f,x-2,y-4,x-1,y-4,x+4,y-3,x+2,y+1);
        }
        foreach(int x in new[]{1308,1340,1368,1399,1431}) {
            float y=Lid(x,open);
            Light(g,x,y-2,13,6,0xffebfa,alpha*0.34);
            Light(g,x-3,y-3,3.3f,2.4f,0xfffafa,alpha*0.94);
        }
        // The fine strands in front of the upper lid remain in front as it moves.
        Stroke(g,0x885373,alpha*0.40,2.3f,1386,293,1394,325,1406,342,1425,348);
        Stroke(g,0xfffcff,alpha,1.8f,1385,293,1393,325,1405,342,1425,348);
        Stroke(g,0xfffcff,alpha*0.82,1f,1424,348,1432,351,1439,354,1445,354);
        Stroke(g,0xfffaff,alpha*0.84,1.45f,1311,322,1300,358,1291,389,1280,408);
        Stroke(g,0x936196,alpha*0.52,1.3f,1255,363,1267,385,1277,401,1296,419);
        Stroke(g,0xfffcff,alpha*0.90,2.1f,1253,363,1265,385,1276,401,1296,419);
        Stroke(g,0xfffbff,alpha*0.94,1.3f,1460,302,1472,337,1494,357,1521,378);
    }

    void Expression(double smile) {
        // The lower lash line lifts with the cheek, leaving the pupil in place.
        if(smile>0) for(int x=1300;x<1490;x++) {
            double line=416-0.00165*(x-1350)*(x-1350);
            double rise=4.6*smile*Ease((x-1300)/51.0)*Ease((1490-x)/80.0);
            for(int y=(int)line-9;y<line+43;y++) {
                double lift=rise*Ease((y-line+9)/7.0)*Ease((line+43-y)/25.0);
                pixels[Index(x,y)]=Sample(x,y+lift);
            }
        }
        for(int x=1490;x<1586;x++) {
            double corner=Ease((1586-x)/52.0)*Ease((x-1490)/38.0);
            for(int y=570;y<663;y++) {
                int i=Index(x,y);
                double move=smile*Ease((y-570)/28.0)*Ease((663-y)/32.0);
                double sx=x+move*corner*9;
                double sy=y+move*(corner*19-3);
                pixels[i]=Sample(sx,sy);
            }
        }
    }

    internal static void Light(Graphics g,float x,float y,float rx,float ry,int rgb,double intensity) {
        if(intensity<0.005) return;
        using(var path=new GraphicsPath()) {
            path.AddEllipse(x-rx,y-ry,2*rx,2*ry);
            using(var brush=new PathGradientBrush(path)) {
                brush.CenterColor=Color.FromArgb((int)(255*intensity),Color.FromArgb(rgb));
                brush.SurroundColors=new[]{Color.FromArgb(0,Color.FromArgb(rgb))};
                g.FillPath(brush,path);
            }
        }
    }
    internal static void Glint(Graphics g,float x,float y,float size,double power) {
        if(power<0.01) return;
        Light(g,x,y,2*size,2*size,0xfff7ff,power*0.64);
        float h=(float)(size*Math.Sqrt(power)), w=h*0.72f, r=h*0.12f;
        using(var b=new SolidBrush(Color.FromArgb((int)(255*power),255,255,255)))
            g.FillPolygon(b,new[]{new PointF(x,y-h),new PointF(x+r,y-r),new PointF(x+w,y),new PointF(x+r,y+r),
                new PointF(x,y+h),new PointF(x-r,y+r),new PointF(x-w,y),new PointF(x-r,y-r)});
    }
    internal Bitmap Draw(double ms) {
        if(ms>=Entrance.PortraitMs) return null;
        double open=Entrance.Open(ms), smile=Entrance.Smile(ms);
        Array.Copy(original,pixels,original.Length);
        if(open<1) Eye(open);
        Expression(smile);
        var data=patch.LockBits(new Rectangle(Point.Empty,patch.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
        finally {patch.UnlockBits(data);}
        using(Graphics g=Graphics.FromImage(patch)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(-Region.X,-Region.Y);
            if(open<1) Lids(g,open);
            Light(g,1384,458,99,40,0xf4849c,Math.Max(0,smile)*0.20);
            Light(g,1421,392,50,26,0xffe8ff,0.43*Bell((ms-1130)/183.0));
            Glint(g,1401,352,13,Bell((ms-1110)/131.0));
            Glint(g,1430,395,9,Bell((ms-1270)/120.0));
            Glint(g,1073,425,13,Bell((ms-1490)/162.0));
        }
        return patch;
    }
    public void Dispose() {patch.Dispose();}
}
