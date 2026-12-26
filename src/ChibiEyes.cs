using System;
using System.Windows;
using System.Windows.Media;

// q23Base landmarks are measured before cropping. Keep the painted irises,
// highlights and lower rims even during a blink. Only the lid crosses them.
internal static class ChibiEyes
{
    internal static readonly Rect DeskBounds=new Rect(472,168,164,52);
    sealed class Eye
    {
        readonly Point outer,inner;
        readonly double top,bottom;
        readonly Geometry mask,iris;
        internal Eye(double x,double y,double x2,double y2,double high,double low){
            outer=new Point(x,y);inner=new Point(x2,y2);
            top=high;bottom=low;
            mask=Band(high-4,low+3,2);
            iris=Band(high+7,low-.6,-5);
        }
        // Cubics with vertical tangents near both corners follow the round
        // eye. Give the outer corner slightly more weight than the inner one.
        Geometry Band(double upper,double lower,double extra){
            var shape=new StreamGeometry();
            double sign=Math.Sign(inner.X-outer.X);
            var a=new Point(outer.X-sign*extra,outer.Y);
            var b=new Point(inner.X+sign*extra,inner.Y);
            double dx=b.X-a.X,y=(a.Y+b.Y)/2;
            double u=upper+(upper-y)/3,d=lower+(lower-y)/3;
            using(var c=shape.Open()){
                c.BeginFigure(a,true,true);
                c.BezierTo(new Point(a.X+.16*dx,u),new Point(b.X-.14*dx,u),b,true,true);
                c.BezierTo(new Point(b.X-.10*dx,d),new Point(a.X+.11*dx,d),a,true,true);
            }
            shape.Freeze();
            return shape;
        }
        internal void Paint(DrawingContext dc,Frame frame,double close,double dx,double dy){
            var rect=frame.Source;
            rect.Offset(dx,dy);
            if(close<=0){
                dc.PushClip(iris);dc.DrawImage(frame.Image,rect);dc.Pop();
                return;
            }
            double mid=top+4+(bottom-top-8)*close;
            dc.PushOpacity(Math.Min(1,close*6));
            dc.DrawGeometry(Skin,Feather,mask);
            if(close<.94){
                dc.PushClip(Band(mid,bottom-3*close,-4));
                dc.DrawImage(frame.Image,rect);
                dc.Pop();
            }
            dc.DrawGeometry(Lash,null,Band(mid-3.2,mid+1.7,0));
            dc.Pop();
        }
    }
    static readonly Brush Skin=new LinearGradientBrush(Color.FromRgb(244,205,192),Color.FromRgb(255,230,222),90);
    static readonly Pen Feather=new Pen(new SolidColorBrush(Color.FromArgb(88,252,216,204)),4);
    static readonly Brush Lash=new SolidColorBrush(Color.FromRgb(70,42,45));
    static readonly Eye[][] Pairs={
        new[]{new Eye(115,188,165,189,174,204),new Eye(258,186,208,187,172,202)},
        new[]{new Eye(479,194,532,194,178,211),new Eye(628,192,575,193,177,209)},
        new[]{new Eye(808,225,862,224,206,244),new Eye(982,222,913,222,204,243)},
        new[]{new Eye(1203,201,1255,202,187,217),new Eye(1350,198,1296,200,184,215)}
    };
    internal static void Draw(DrawingContext dc,int pose,Frame frame,Rect dest,double blink,double x,double y){
        if(pose!=0)x=y=0;
        if(blink<=0&&Math.Abs(x)+Math.Abs(y)<.015)return;
        Rect crop=frame.Source;
        double sx=dest.Width/crop.Width,sy=dest.Height/crop.Height;
        dc.PushTransform(new MatrixTransform(sx,0,0,sy,dest.X-crop.X*sx,dest.Y-crop.Y*sy));
        foreach(var eye in Pairs[pose])eye.Paint(dc,frame,blink,4*x,3*y);
        dc.Pop();
    }
}
