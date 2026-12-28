using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

// Source coordinates for the two compositions remain independent of window DPI.
internal sealed class Portrait : IDisposable {
    internal readonly int[] ColorPlate, Lines;
    internal readonly int Width,Height;
    internal readonly bool Front;
    readonly Awakening half;
    readonly Rectangle area=new Rectangle(892,284,592,352);
    readonly int[] source, pixels;
    readonly Bitmap detail;
    double previous=-1;

    internal Portrait(Bitmap wallpaper) {
        using(Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("portrait.png")) {
            if(stream!=null) using(var face=Image.FromStream(stream)) {
                if(face.Size!=new Size(1672,941)) throw new ArgumentException("Incorrect portrait framing.");
                using(var bmp=new Bitmap(face)) ColorPlate=Read(bmp,new Rectangle(Point.Empty,face.Size));
                Front=true;
            }
        }
        if(Front) {
            Width=1672;Height=941;
            source=new int[area.Width*area.Height];
            for(int y=0;y<area.Height;y++)
                Array.Copy(ColorPlate,Width*(area.Y+y)+area.X,source,y*area.Width,area.Width);
            pixels=new int[source.Length];
            detail=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppArgb);
        } else {
            Width=wallpaper.Width;Height=wallpaper.Height;
            ColorPlate=Read(wallpaper,new Rectangle(Point.Empty,wallpaper.Size));
            pixels=new int[Awakening.Region.Width*Awakening.Region.Height];
            half=new Awakening(wallpaper);
        }
        Pose(0);
        Lines=Trace();
    }

    static int[] Read(Bitmap image,Rectangle rect) {
        var data=image.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var output=new int[rect.Width*rect.Height];
        try {
            for(int y=0;y<rect.Height;y++)
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),output,y*rect.Width,rect.Width);
        } finally {image.UnlockBits(data);}
        return output;
    }
    // Extract fine lavender ink from the *closed* pose, including loose strands.
    int[] Trace() {
        int w=Width,h=Height;
        int[] c=(int[])ColorPlate.Clone();
        var value=new byte[c.Length];
        for(int i=0;i<c.Length;i++) value[i]=(byte)(c[i]>>8);
        for(int y=0,i=0;y<h;y++) for(int x=0;x<w;x++,i++) {
            int ink=0;
            if(x>0 && x<w-1 && y>0 && y<h-1) {
                int grad=Math.Abs(value[i+1]-value[i-1])+Math.Abs(value[i+w]-value[i-w]);
                ink=Math.Min(235,Math.Max(0,grad-4)*2+Math.Max(0,237-value[i])/4);
            }
            c[i]=Awakening.Mix(0xfcfaff,0x8055b3,ink/255.0);
        }
        return c;
    }
    static double S(double x) {return Entrance.Ease(x);}
    static double Bell(double x) {return 1/(1+x*x);}
    int At(int x,int y) {return (y-area.Y)*area.Width+x-area.X;}
    int Sample(double x,double y) {
        int i=At((int)x,(int)y);
        double u=x-(int)x;
        return Awakening.Mix(Awakening.Mix(source[i],source[i+1],u),
           Awakening.Mix(source[i+area.Width],source[i+area.Width+1],u),y-(int)y);
    }
    // Interpolate along the upper lid. The iris and the corner of the eye stay put.
    static readonly int[] closed={371,374,376,377,378,382,387,392,396,399,401,402,402,401,400,399,397,395,393,391,390,389};
    static readonly int[] opened={361,364,367,369,369,367,364,361,357,354,352,350,349,349,350,351,354,358,364,371,379,388};
    static float LidHeight(float x,double open) {
        double p=Math.Max(0,Math.Min(20.999,(x-920)/10.0));
        int k=(int)p;
        double f=p-k;
        double a=closed[k]+(closed[k+1]-closed[k])*f;
        double b=opened[k]+(opened[k+1]-opened[k])*f;
        return (float)(a+(b-a)*open);
    }
    void Eye(bool right,double open,double smile) {
        double ink=1-S((open-0.83)/0.17);
        for(int x=912;x<1148;x++) {
            int u=right?2370-x:x;
            double line=LidHeight(x,open);
            double corner=S((x-912)/30.0)*S((1148-x)/34.0);
            double width=S((x-941)/35.0)*S((1132-x)/37.0);
            double iris=width*S(open/0.17);
            double lower=408-0.00098*(x-1042)*(x-1042);
            double lift=5.6*width*Math.Max(0,smile);
            for(int y=307;y<=440;y++) {
                int i=At(u,y);
                int eye=source[i];
                if(lift>0 && y>lower-9 && y<lower+31)
                    eye=Sample(u,y+lift*S((y-lower+9)/7.0)*S((lower+31-y)/18.0));
                if(ink==0) {pixels[i]=eye;continue;}
                double d=y-line;
                double edge=corner*S((y-309)/17.0)*S((439-y)/15.0);
                double fringe=S((y-342+(x-940)*0.54)/12.0)*S((396+0.97*(x-955)-y)/9.0);
                edge*=fringe+(1-fringe)*S((x-962)/24.0);
                double tint=Bell((x-975)/29.0)*0.55+Bell((y-401)/32.0)*0.23;
                int lid=Awakening.Mix(0xfff6fa,0xf2b2c4,tint);
                lid=Awakening.Mix(lid,0x9b416d,0.31*Bell((d+3)/13)+0.23*Bell((d+21)/1.65));
                lid=Awakening.Mix(lid,0xfffaff,0.46*Bell((x-1053)/45.0)*Bell((d+31)/14));
                lid=Awakening.Mix(eye,lid,edge);
                int shaded=Awakening.Mix(eye,0x644061,0.32*width*S((18-d)/15));
                double show=S((d-1)/4)*Math.Max(iris,S((open-0.46)/0.45));
                pixels[i]=Awakening.Mix(eye,Awakening.Mix(lid,shaded,show),ink);
            }
        }
    }
    static readonly int[] lashes={949,955,966,971,983,988,996,1007,1013,1028,1040,1045,1056,1067,1082,1092,1104};
    static readonly int[] lengths={18,13,22,15,26,14,18,20,15,17,11,16,9,15,11,16,8};
    static void Lashes(Graphics g,double open) {
        double a=1-S((open-0.83)/0.17);
        if(a==0) return;
        var shape=new PointF[212];
        for(int i=0;i<106;i++) {
            int x=920+i*2;
            float y=LidHeight(x,open);
            float w=(float)((3.2+2.8*Bell((x-981)/44.0)+open*1.7)*S((x-920)/56.0)*S((1130-x)/52.0));
            shape[i]=new PointF(x,y-w);
            shape[211-i]=new PointF(x,y+w*0.66f);
        }
        using(var fill=new LinearGradientBrush(new Point(920,0),new Point(1130,0),
            Color.FromArgb((int)(239*a),71,37,69),Color.FromArgb((int)(230*a),115,51,85)))
            g.FillPolygon(fill,shape);
        using(var pen=new Pen(Color.FromArgb((int)(130*a),247,185,203),1.25f))
            g.DrawCurve(pen,shape,3,95,0.38f);
        for(int i=0;i<lashes.Length;i++) {
            float x=lashes[i], y=LidHeight(x,open), len=lengths[i];
            float xx=x+len*(x-1070)/96f;
            float yy=y+(float)(len*(0.79-1.86*open)*(i<3?0.33:1));
            float w=len*0.10f;
            using(var path=new GraphicsPath()) {
                path.AddBezier(x+w,y, x+w+(xx-x)*0.47f,y+(yy-y)*0.73f, xx+3,yy, xx,yy);
                path.AddBezier(xx,yy,xx+4,yy+(y-yy)*0.09f,x-w+(xx-x)*0.5f,y+(yy-y)*0.36f,x-w,y);
                using(var brush=new SolidBrush(Color.FromArgb((int)(a*(i%3==1?158:226)),79,36,67)))
                    g.FillPath(brush,path);
            }
        }
        foreach(int x in new[]{976,1007,1031,1059,1073}) {
            float y=LidHeight(x,open);
            Awakening.Light(g,x,y-2,12,5,0xffecfa,0.43*a);
            Awakening.Light(g,x,y-2,3,2,0xffffff,a);
        }
    }
    void Smile(double amount) {
        for(int x=1075;x<1308;x++) {
            double distance=Math.Abs(x-1189);
            double corner=Math.Pow(S(distance/77),1.65)*S((110-distance)/40);
            for(int y=536;y<627;y++) {
                double m=amount*S((y-536)/23.0)*S((627-y)/29.0);
                pixels[At(x,y)]=Sample(x-Math.Sign(x-1189)*m*corner*7,y+m*(corner*10-1.5));
            }
        }
    }
    internal void Pose(double pose) {
        if(pose==previous) return;
        previous=pose;
        Bitmap overlay;
        if(Front) {
            double open=Entrance.Open(pose),smile=Entrance.Smile(pose);
            Array.Copy(source,pixels,source.Length);
            Eye(false,open,smile);
            Eye(true,open,smile);
            Smile(smile);
            var data=detail.LockBits(new Rectangle(Point.Empty,detail.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try {Marshal.Copy(pixels,0,data.Scan0,pixels.Length);} finally {detail.UnlockBits(data);}
            using(Graphics g=Graphics.FromImage(detail)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(-area.X,-area.Y);
                Lashes(g,open);
                var state=g.Save();
                g.TranslateTransform(2370,0);g.ScaleTransform(-1,1);
                Lashes(g,open);
                g.Restore(state);
                double blush=0.19*Math.Max(0,smile);
                foreach(int x in new[]{1040,1330}) Awakening.Light(g,x,446,82,35,0xf16f9f,blush);
                foreach(int x in new[]{1052,1311}) {
                    Awakening.Glint(g,x,361,10,Bell((pose-1135)/64));
                    Awakening.Glint(g,x+18,398,7,Bell((pose-1250)/47));
                }
            }
            overlay=detail;
        } else overlay=half.Draw(pose);
        if(overlay==null) return;
        var target=Front?area:Awakening.Region;
        var d=overlay.LockBits(new Rectangle(Point.Empty,overlay.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {Marshal.Copy(d.Scan0,pixels,0,pixels.Length);} finally {overlay.UnlockBits(d);}
        for(int y=0;y<target.Height;y++)
            Array.Copy(pixels,y*target.Width,ColorPlate,Width*(target.Y+y)+target.X,target.Width);
    }
    public void Dispose() {
        if(detail!=null) detail.Dispose();
        if(half!=null) half.Dispose();
    }
}
