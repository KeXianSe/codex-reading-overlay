using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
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
            byte[] before=Pixels(art);
            using(var animation=new Awakening(art)) {
                Rectangle r=Awakening.Region;
                int x=1410-r.X,y=370-r.Y;
                Check(animation.Draw(0).GetPixel(x,y).ToArgb()!=Color.Purple.ToArgb(),"iris not covered");
                for(int t=0;t<Entrance.PortraitMs;t+=33)
                    Check(animation.Draw(t).Size==r.Size,"patch dimensions");
                Check(animation.Draw(Entrance.PortraitMs-1).GetPixel(x,y).ToArgb()==Color.Purple.ToArgb(),"iris not restored");
                Check(animation.Draw(Entrance.PortraitMs)==null,"animation did not settle");
            }
            Check(Prologue.Opacity(Prologue.DurationMs/2.0)==255,"splash mid-point opacity");
            Check(Prologue.Opacity(Prologue.DurationMs)==0,"splash did not fade out");
            Scene(art,new Size(1600,900));
            Scene(art,new Size(520,760));
            Check(before.SequenceEqual(Pixels(art)),"original artwork changed");
        }
    }
    static void Scene(Bitmap art,Size size) {
        using(var scene=new Prologue(art,size)) {
            foreach(double ms in new[]{0.0,Prologue.DurationMs/2.0,Prologue.DurationMs-1.0}) {
                Bitmap frame=scene.Draw(ms);
                Check(frame.Size==size,"wrong splash size "+size);
                byte[] pixels=Pixels(frame);
                // Fading is applied by the window, not multiplied into the image.
                for(int i=3;i<pixels.Length;i+=4)
                    if(pixels[i]!=255) throw new InvalidOperationException("transparent splash pixel at "+ms+" ms");
            }
        }
    }
    static void Layer() {
        // Inspect our own hidden layer's DIB. A renderer can reuse the same Bitmap every frame.
        var bits=typeof(WindowLayer).GetField("bits",BindingFlags.NonPublic|BindingFlags.Instance);
        using(var layer=new WindowLayer("AnimationTest",true))
        using(var frame=new Bitmap(80,60,PixelFormat.Format32bppPArgb)) {
            foreach(Color color in new[]{Color.Blue,Color.Gold}) {
                frame.SetPixel(0,0,color);
                layer.Update(frame,Point.Empty,255);
                IntPtr data=(IntPtr)bits.GetValue(layer);
                Check(data!=IntPtr.Zero && Marshal.ReadInt32(data)==color.ToArgb(),"stale DIB pixels");
            }
            layer.ReleaseSurface();
            Check((IntPtr)bits.GetValue(layer)==IntPtr.Zero,"DIB not released");
        }
    }
    [STAThread]
    static int Main() {
        try {
            Portrait();
            Layer();
            return 0;
        } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
