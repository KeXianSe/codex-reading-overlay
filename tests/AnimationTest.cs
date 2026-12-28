using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

internal static class AnimationTest {
    static void Check(bool ok,string message) {
        if(!ok) throw new InvalidOperationException(message);
    }
    static byte[] Pixels(Bitmap image) {
        var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try {
            var bytes=new byte[data.Stride*image.Height];
            Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
            return bytes;
        } finally { image.UnlockBits(data); }
    }
    static void Portrait() {
        Check(Entrance.Alpha(207,0)==0 && Entrance.Alpha(207,Entrance.FadeMs)==207,"fade endpoints");
        Check(Entrance.Open(0)==0 && Entrance.Open(800)>0 && Entrance.Open(800)<1,"eye opening");
        Check(Entrance.Open(1400)==1,"fully open eye");
        Check(Entrance.Smile(1400)>0.9 && Math.Abs(Entrance.Smile(Entrance.PortraitMs))<0.001,"smile timing");
        using(var art=new Bitmap(1586,992)) {
            using(var g=Graphics.FromImage(art)) {
                g.Clear(Color.White);
                g.FillEllipse(Brushes.Purple,1370,340,80,60);
                g.DrawLine(Pens.Red,1536,618,1585,614);
            }
            using(var animation=new Awakening(art)) {
                Rectangle r=Awakening.Region;
                int x=1410-r.X,y=370-r.Y;
                Check(animation.Draw(0).GetPixel(x,y).ToArgb()!=Color.Purple.ToArgb(),"iris not covered");
                for(int t=0;t<Entrance.PortraitMs;t+=33)
                    Check(animation.Draw(t).Size==r.Size,"patch dimensions");
                Check(animation.Draw(Entrance.PortraitMs-1).GetPixel(x,y).ToArgb()==Color.Purple.ToArgb(),"iris not restored");
                Check(animation.Draw(Entrance.PortraitMs)==null,"animation did not settle");
            }
        }
    }
    static void Layer(PictureLayer layer,int width,int height,int dpi,bool dark,int reading) {
        var region=new Rectangle(layer.Artwork.Width-500,270,500,400);
        using(var patch=new Bitmap(region.Width,region.Height))
        using(var frame=layer.Paint(width,height,dark,dpi,reading)) {
            using(var g=Graphics.FromImage(patch)) g.Clear(Color.Black);
            byte[] before=Pixels(frame);
            Rectangle dst=layer.RenderPatch(patch,region);
            Check(dst.Right==frame.Width && dst.Width>0 && dst.Height>0,"right alignment");
            if(width==400) Check(dst.Left==0,"narrow crop");
            Color edge=layer.PatchPixels.GetPixel(dst.Width-1,dst.Height/2);
            Check(edge.A==(dark?126:255),"light/dark tint");
            // This native layer stays hidden. Exercise the same path as the tray app.
            layer.Update(frame,Point.Empty,207,patch,region);
            layer.Update(frame,Point.Empty,207,null,Rectangle.Empty);
            Check(layer.PatchPixels==null && before.SequenceEqual(Pixels(frame)),"static frame changed");
        }
    }
    [STAThread]
    static int Main() {
        try {
            Portrait();
            using(var layer=new PictureLayer()) {
                Layer(layer,1681,898,120,false,1);
                Layer(layer,400,1200,144,true,2);
            }
            return 0;
        } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
