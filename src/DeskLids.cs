using System;
using System.Windows;
using System.Windows.Media;

// Measure the lids on each outfit's fixed, downcast desk drawing.
// Only the upper lids move. The original irises stay in the painting underneath.
internal static class DeskLids
{
    public const double BlinkTime=.32;
    static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
    public static double Blink(double t){
        if(t<=0||t>=BlinkTime)return 0;
        // A short downstroke, a moment closed, then a slower opening.
        return Ease(t/.115)*Ease((BlinkTime-t)/.17);
    }
    public static double Amount(double age,double blink){
        // A long, relaxed eye closure on the same base pose, including across
        // the 36 second boundary. No pointer state enters this clock.
        double t=age%36;
        double rest=Ease((t-18.48)/.63)*Ease((21.54-t)/.82);
        return Math.Max(rest,Math.Min(1,Math.Max(0,blink)));
    }
    sealed class Lid{
        internal readonly Point l,r;
        internal readonly double top,lower;
        readonly Brush skin,ink;
        readonly bool far;
        public Lid(double x1,double y1,double x2,double y2,double upper,double bottom,int color){
            l=new Point(x1,y1);r=new Point(x2,y2);top=upper;lower=bottom;
            far=x2-x1<20;
            byte red=(byte)(color>>16),green=(byte)(color>>8),blue=(byte)color;
            skin=new LinearGradientBrush(Color.FromRgb((byte)(red-10),(byte)(green-12),(byte)(blue-10)),
                Color.FromRgb(red,green,blue),76);
            skin.Freeze();
            ink=new SolidColorBrush(far?Color.FromRgb(74,51,59):Color.FromRgb(53,35,44));
            ink.Freeze();
        }
        static Point Control(Point a,Point b,double y){
            return new Point((a.X+b.X)*.5,2*y-.5*(a.Y+b.Y));
        }
        public void Paint(DrawingContext dc,double p){
            var a=new Point(l.X,l.Y+p*(far?1.1:2.1));
            var b=new Point(r.X,r.Y+p*(far?.8:3.2));
            double lead=top+(lower-top-(far?.4:1.25))*p;
            double weight=far?1.22:1.66;
            // The moving edge follows the existing lash before it bends down.
            var canvas=new StreamGeometry();
            using(var c=canvas.Open()){
                Point start=new Point(l.X-.72,l.Y-weight),end=new Point(r.X+.54,r.Y-weight);
                c.BeginFigure(start,true,true);
                c.QuadraticBezierTo(Control(start,end,top-weight-1.35),end,false,true);
                c.LineTo(b,false,true);
                c.QuadraticBezierTo(Control(b,a,lead+weight+.72*p),a,false,true);
            }
            var lash=new StreamGeometry();
            using(var c=lash.Open()){
                c.BeginFigure(a,true,true);
                c.QuadraticBezierTo(Control(a,b,lead-weight),b,false,true);
                c.QuadraticBezierTo(Control(b,a,lead+weight),a,false,true);
            }
            dc.DrawGeometry(skin,null,canvas);
            dc.DrawGeometry(ink,null,lash);
        }
    }
    static readonly Lid[][] Pairs={
        new[]{new Lid(1435.3,192.3,1449,194.7,189.8,195.5,0xD7B8B9),new Lid(1462.5,173,1485.8,163.5,168,179,0xEED2C9)},
        new[]{new Lid(1480,203.6,1496.6,206.6,201.2,208.3,0xF7C8BD),new Lid(1513.3,190.1,1541.3,182,186.5,196.6,0xF7D0C7)},
        new[]{new Lid(1465.8,201.3,1483,204.5,199.6,205.7,0xE7C2BA),new Lid(1502.5,192,1532,184.8,188.5,197,0xF1CEC6)},
        new[]{new Lid(1470.8,204.9,1487,208.4,202.6,208.5,0xD6B8B3),new Lid(1504.8,186.8,1529.4,176.4,181,191.8,0xEED2CB)},
        new[]{new Lid(1459.6,204.7,1473.3,208.8,203.1,208.8,0xD9C0BD),new Lid(1487.7,191.5,1514.7,181,186.6,197,0xE8C2BD)},
        new[]{new Lid(1461.5,202.8,1474.3,206.3,201.7,206.6,0xCAB3B3),new Lid(1491.1,190.6,1517.6,180.6,185.8,196.6,0xE8C0BB)},
        // The downcast drawing is packed at (450,40) in base6.
        new[]{new Lid(562.4,200.2,580.2,203,198.5,205.8,0xE0C5BD),new Lid(598.9,190.9,628,184,187.8,196.7,0xE6D1C9)}
    };
    static readonly Lid[] McEva={
        new Lid(572,278.7,586,275.6,275.2,280.6,0xDAB9B1),
        new Lid(603.9,264.8,624.5,253.3,258.6,266,0xEACEC2)
    };
    static Lid[] Pair(int id){return id==Wardrobe.McEva?McEva:Pairs[id];}
    public static Rect Bounds(int id){
        var p=Pair(id);
        return new Rect(p[0].l.X-4,p[1].r.Y-6,p[1].r.X-p[0].l.X+8,p[0].lower-p[1].r.Y+12);
    }
    public static void Draw(DrawingContext dc,int id,Rect crop,Rect dest,double amount){
        if(amount<=0)return;
        double sx=dest.Width/crop.Width,sy=dest.Height/crop.Height;
        dc.PushTransform(new MatrixTransform(sx,0,0,sy,dest.X-crop.X*sx,dest.Y-crop.Y*sy));
        dc.PushOpacity(Ease(amount*4));
        foreach(var lid in Pair(id))lid.Paint(dc,amount);
        dc.Pop();dc.Pop();
    }
}
