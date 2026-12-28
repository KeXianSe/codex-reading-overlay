using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Everything is drawn in the prologue's 1600 x 900 coordinate system.
internal static class Flight {
    static double Ease(double x) {
        x=Math.Min(1,Math.Max(0,x));
        return x*x*(3-2*x);
    }
    static Color Tint(double a,int rgb) {
        return Color.FromArgb((int)(Math.Max(0,Math.Min(1,a))*255),Color.FromArgb(rgb));
    }
    static void Glow(Graphics g,float x,float y,float rx,float ry,double a,int rgb) {
        if(a<0.01) return;
        using(var p=new GraphicsPath()) {
            p.AddEllipse(x-rx,y-ry,rx*2,ry*2);
            using(var b=new PathGradientBrush(p)) {
                b.CenterColor=Tint(a,rgb);
                b.SurroundColors=new[]{Tint(0,rgb)};
                g.FillPath(b,p);
            }
        }
    }

    // Time, position and velocity (pixels per second). Matching the tangent
    // on both sides of each keyframe keeps the turn and the landing smooth.
    static readonly int[,] keys={
        {1900,541,1010,255,-340}, {2820,766,698,7,-230},
        {3540,697,496,25,-246}, {4130,775,363,29,-170},
        {4830,678,257,-274,-140}, {5530,545,189,-12,-8},
        {6120,550,181,9,7}, {6630,542,188,-3,-21},
        {7100,623,111,239,-341}, {7500,815,-104,612,-579}
    };
    static PointF Position(double ms) {
        int k=1;
        while(k<keys.GetLength(0)-1 && keys[k,0]<ms) k++;
        double dt=keys[k,0]-keys[k-1,0];
        double t=Math.Min(1,Math.Max(0,(ms-keys[k-1,0])/dt));
        double u=Ease(t), v=t*(1-t)*dt/1000;
        double x=(1-u)*keys[k-1,1]+u*keys[k,1]+v*((1-t)*keys[k-1,3]-t*keys[k,3]);
        double y=(1-u)*keys[k-1,2]+u*keys[k,2]+v*((1-t)*keys[k-1,4]-t*keys[k,4]);
        return new PointF((float)x,(float)(y+2.5*Math.Sin(ms*0.014)));
    }

    // One side of a swallowtail. The forewing and trailing lobe have
    // separate projected widths and a slight phase lag at the trailing edge.
    static void Wing(Graphics g,int side,double phase,double bank,double a) {
        var state=g.Save();
        double angle=0.73+0.66*Math.Sin(phase)+side*bank;
        float spread=(float)(0.14+0.86*Math.Cos(angle));
        float tilt=(float)(0.36*Math.Sin(angle));
        using(var m=new Matrix(side*spread,-tilt,0,1,0,0)) g.MultiplyTransform(m);
        using(var shape=new GraphicsPath())
        using(var rim=new Pen(Tint(a*0.90,0x7241A9),1))
        using(var vein=new Pen(Tint(a*0.57,0x6B3594),0.8f))
        using(var fill=new LinearGradientBrush(new PointF(1,3),new PointF(49,-36),
                Tint(a,0xFFFBFF),Tint(a*0.42,0x723C97))) {
            fill.WrapMode=WrapMode.TileFlipXY;
            fill.InterpolationColors=new ColorBlend {
                Positions=new[]{0f,0.24f,0.60f,1f},
                Colors=new[]{Tint(a,0xF4E9FF),Tint(a,0xE9CFFF),Tint(0.84*a,0xB07AE0),Tint(0.82*a,0x8B51CF)}
            };
            var trailing=g.Save();
            g.ScaleTransform((float)(1+0.13*Math.Cos(phase)),1);
            shape.AddBezier(0,3,14,-7,36,-5,31,11);
            shape.AddBezier(31,11,31,18,24,19,21,18);
            shape.AddBezier(21,18,18,24,15,31,12,36);
            shape.AddBezier(12,36,16,18,1,26,0,3);
            g.FillPath(fill,shape);
            g.DrawPath(vein,shape);
            g.DrawBezier(vein,1,3,14,5,21,9,24,17);
            g.Restore(trailing);
            shape.Reset();
            shape.AddBezier(0,1,7,-20,19,-21,49,-36);
            shape.AddBezier(49,-36,46,-24,44,-19,39,-15);
            shape.AddBezier(39,-15,43,-17,41,-11,36,-8);
            shape.AddBezier(36,-8,38,1,26,4,17,4);
            shape.AddBezier(17,4,8,5,6,2,0,1);
            g.FillPath(fill,shape);
            g.DrawPath(vein,shape);
            g.DrawBezier(rim,0,1,7,-20,19,-21,49,-36);
            g.DrawBezier(vein,2,1,21,-11,22,-22,48,-35);
            g.DrawBezier(vein,10,-4,26,-9,30,-12,39,-15);
            g.DrawBezier(vein,5,0,15,-5,25,-2,36,-8);
            using(var glints=new SolidBrush(Tint(a,0xFFF7FF))) {
                g.FillEllipse(glints,37,-22,2.8f,2.8f);
                g.FillEllipse(glints,34,-19,1.5f,1.5f);
                g.FillEllipse(glints,31,-9,2,2);
                g.FillEllipse(glints,20,11,3,3);
            }
        }
        g.Restore(state);
    }
    static void Butterfly(Graphics g,double ms) {
        double a=Ease((ms-2050)/360)*Ease((7520-ms)/330);
        if(a<0.01) return;
        PointF p=Position(ms);
        // Each mote follows a fixed earlier sample of the path and then drifts.
        using(var brush=new SolidBrush(Color.White)) {
            for(int i=0;i<33;i++) {
                double age=(ms+127*i)%837, life=age/837;
                PointF q=Position(ms-age);
                float x=q.X+(float)(Math.Sin(i*32.68)*(7+38*life));
                float y=q.Y+(float)(43*life+Math.Cos(i*16.53)*14);
                float r=(float)((0.38+0.25*(i%5))*(1-life*0.6));
                double b=a*Ease(life*8)*(1-life)*(0.73+0.26*Math.Sin(i+ms*0.011));
                if(i%5==0) Glow(g,x,y,9,9,b*0.52,0xAD70EE);
                brush.Color=Tint(b,0x8C48BC);
                g.FillEllipse(brush,x-r,y-r,2*r,2*r);
            }
        }
        double moving=1-Ease((ms-4890)/670)+Ease((ms-6590)/530);
        double phase=(ms-2100)*0.018+1.45*Math.Sin(ms*0.0032);
        double bank=0.13*Math.Sin(ms*0.004);
        float size=(float)(1.42-0.83*Ease((ms-2570)/2780)+0.31*Ease((ms-6650)/770));
        PointF next=Position(ms+22);
        float angle=(float)(Math.Atan2(next.X-p.X,Math.Max(3,p.Y-next.Y))*44*moving-24*(1-moving));
        var state=g.Save();
        g.TranslateTransform(p.X,p.Y);
        g.RotateTransform(angle);
        g.ScaleTransform(size,size);
        Glow(g,0,-4,96,81,a*0.21,0xB082E9);
        Glow(g,0,-4,56,48,a*0.44,0xE1B3FF);
        Wing(g,-1,phase,bank,a);
        Wing(g,1,phase,bank,a);
        using(var antenna=new Pen(Tint(a,0x744193),0.9f)) {
            g.DrawBezier(antenna,0,-5,-1,-14,-7,-16,-11,-23);
            g.DrawBezier(antenna,0,-5,1,-14,7,-16,11,-23);
        }
        using(var body=new SolidBrush(Tint(a,0x6F338F))) g.FillEllipse(body,-1.8f,-7,3.6f,22);
        Glow(g,0,0,15,17,a*0.78,0xFFF1FF);
        g.Restore(state);
    }

    static void Feather(Graphics g,double ms) {
        double t=(ms-3760)/2060;
        if(t<0 || t>1) return;
        double a=Ease(t*5)*Ease((1-t)*5);
        double u=t+0.097*Math.Sin(t*2*Math.PI);
        float x=(float)(1810-1220*u), y=(float)(80+118*Math.Sin(u*3.76)-92*u);
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.RotateTransform((float)(16-20*Math.Cos(u*3.76)+5*Math.Sin(t*9)));
        float arc=(float)(13*Math.Sin(t*9));
        Glow(g,0,0,185,69,a*0.35,0xA46CD8);
        Glow(g,-4,-3,132,42,a*0.55,0xCE99F0);
        using(var path=new GraphicsPath())
        using(var fill=new LinearGradientBrush(new PointF(-114,0),new PointF(206,0),
                Tint(a,0xFFF9FF),Tint(0,0xB16CDA))) {
            fill.InterpolationColors=new ColorBlend {
                Positions=new[]{0f,0.24f,0.44f,0.72f,1f},
                Colors=new[]{Tint(a*0.35,0x9652C2),Tint(a,0xFFF8FF),Tint(a,0xD7AEF7),
                    Tint(a*0.56,0x9C52DB),Tint(0,0xA768D4)}
            };
            path.AddBezier(-113,arc,7,-arc-32,5,arc+22,201,-arc);
            path.AddBezier(201,-arc,90,arc+15,62,arc+7,53,arc+4);
            path.AddBezier(53,arc+4,65,arc+10,73,arc+14,87,arc+17);
            path.AddBezier(87,arc+17,6,arc+10,19,-arc-4,-113,arc);
            g.FillPath(fill,path);
            using(var line=new Pen(fill,1.4f)) {
                g.DrawBezier(line,-109,arc,10,-arc-17,70,arc+27,201,15-arc);
                g.DrawBezier(line,-85,arc-6,3,-arc-36,51,arc+24,194,-arc-14);
            }
        }
        g.Restore(state);
    }
    internal static void Draw(Graphics g,double ms) {
        Feather(g,ms);
        Butterfly(g,ms);
    }
}
