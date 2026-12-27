using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class ContrastTest {
    // Sample only rendered bitmap memory. Coordinates are relative to the full app window.
    static double Mean(Bitmap frame, int w, double x, double y, double dx, double dy) {
        int h=frame.Height;
        var rect=Rectangle.Intersect(new Rectangle(0,0,frame.Width,h),
            new Rectangle((int)(x-dx)+frame.Width-w,(int)(y-dy),(int)(2*dx),(int)(2*dy)));
        if(rect.IsEmpty || rect.Width<=0 || rect.Height<=0) throw new Exception("Empty sample");
        BitmapData data=frame.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try {
            byte[] row=new byte[rect.Width*4];
            long sum=0;
            for(int i=0;i<rect.Height;i++) {
                Marshal.Copy(IntPtr.Add(data.Scan0,i*data.Stride),row,0,row.Length);
                for(int p=3;p<row.Length;p+=4)sum+=row[p];
            }
            return (double)sum/(rect.Width*rect.Height);
        } finally { frame.UnlockBits(data); }
    }
    static void Check(PictureLayer layer,int w,int h,int dpi,bool dark) {
        double[,] values=new double[3,3];
        for(int mode=0;mode<3;mode++) using(Bitmap bmp=layer.Paint(w,h,dark,dpi,mode)) {
            values[0,mode]=Mean(bmp,w,.57*w,.46*h,.15*w,.22*h);
            values[1,mode]=Mean(bmp,w,.57*w,.885*h,.15*w,.055*h);
            values[2,mode]=Mean(bmp,w,w-.176*h,.38*h,.064*h,.042*h);
        }
        string[] names={"text","composer","edge"};
        for(int i=0;i<3;i++) {
            double a=values[i,0], b=values[i,1], c=values[i,2];
            Console.WriteLine("{0}x{1} {2}dpi {3} {4}: mean alpha full={5:F2}, default={6:F2} ({7:P1}), min={8:F2} ({9:P1})",
                w,h,dpi,dark?"dark":"light",names[i],a,b,b/a,c,c/a);
            if(i<2 && (!(b<a) || !(c<=b))) Environment.ExitCode=1;
        }
    }
    [STAThread]
    static void Main() {
        using(PictureLayer layer=new PictureLayer()) foreach(bool dark in new[]{false,true}) {
            Check(layer,1681,898,120,dark); Check(layer,1681,898,96,dark);
            Check(layer,1200,800,96,dark);
            Check(layer,2400,1350,144,dark);
        }
    }
}
