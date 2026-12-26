using System;
using System.Windows;
using System.Windows.Media;

// Only the leaf moves. All coordinates refer to the painted book, in original
// sheet pixels. The cover edge occludes the paper and keeps the hands untouched.
internal static class BookPage
{
    public const double Seconds=1.22;
    sealed class Book{
        public readonly Point L,Spine,R;
        public readonly StreamGeometry Opening;
        public Book(double x,double y,double midX,double midY,double rightX,double rightY){
            L=new Point(x,y);Spine=new Point(midX,midY);R=new Point(rightX,rightY);
            Opening=new StreamGeometry();
            using(var g=Opening.Open()){
                g.BeginFigure(L,true,true);
                g.QuadraticBezierTo(new Point(midX-(midX-x)*.25,y+2),Spine,true,false);
                g.QuadraticBezierTo(new Point(midX+(rightX-midX)*.34,rightY+4),R,true,false);
                g.LineTo(new Point(rightX,midY-84),false,false);
                g.LineTo(new Point(x,midY-84),false,false);
            }
            Opening.Freeze();
        }
    }
    static readonly Book Chibi=new Book(1224,298,1284,321,1342,298);
    static readonly Book[] Books={
        new Book(1462,306,1528,324,1588,297),new Book(1458,322,1521,341,1587,320),
        new Book(1476,315,1533,333,1598,305),new Book(1454,327,1515,344,1574,319),
        new Book(1464,356,1520,373,1576,351),new Book(1463,363,1519,381,1576,357),
        new Book(1476,315,1538,330,1598,306)
    };
    static readonly Book McEva=new Book(1474,313,1539,332,1606,304);
    static Book For(int id){return id==Wardrobe.McEva?McEva:id==Wardrobe.Chibi?Chibi:Books[id];}
    static readonly LinearGradientBrush Front=Paper(0xCCB99E,0xFFF6E5);
    static readonly LinearGradientBrush Back=Paper(0xFEF5E6,0xCDBDA8);
    static readonly Pen Edge=new Pen(new SolidColorBrush(Color.FromRgb(127,105,92)),1.2);
    static LinearGradientBrush Paper(int inner,int outer){
        var b=new LinearGradientBrush(
            Color.FromRgb((byte)(inner>>16),(byte)(inner>>8),(byte)inner),
            Color.FromRgb((byte)(outer>>16),(byte)(outer>>8),(byte)outer),20);
        b.Freeze();return b;
    }
    public static Rect Bounds(int id){
        var b=For(id);
        return new Rect(b.L.X,b.Spine.Y-84,b.R.X-b.L.X,84);
    }
    public static void Draw(DrawingContext dc,int id,Rect crop,Rect dest,double elapsed){
        if(elapsed<=0||elapsed>=Seconds)return;
        var book=For(id);
        double sx=dest.Width/crop.Width,sy=dest.Height/crop.Height;
        dc.PushTransform(new MatrixTransform(sx,0,0,sy,dest.Left-crop.Left*sx,dest.Top-crop.Top*sy));
        dc.PushClip(book.Opening);
        double u=elapsed/Seconds;
        double theta=Math.PI*u*u*(3-2*u);
        double curl=Math.Sin(theta),q=Math.Cos(theta);
        double x=book.Spine.X,y=book.Spine.Y-2;
        double half=book.R.X-x+(x-book.L.X-(book.R.X-x))*(1-q)/2;
        double edgeY=(book.R.Y+book.L.Y+(book.R.Y-book.L.Y)*q)*.5-3;
        double tipX=x+half*.95*q,tipY=edgeY-curl*half*.55;
        double bend=half*.14*curl;
        var sheet=new StreamGeometry();
        using(var path=sheet.Open()){
            path.BeginFigure(new Point(x,y),true,false);
            path.BezierTo(new Point(x+half*.17*q-bend,y-14-curl*16),
                new Point(tipX*.66+x*.34-bend,tipY-4),new Point(tipX,tipY),true,true);
            path.QuadraticBezierTo(new Point(tipX+bend,tipY+22),new Point(tipX-bend*.5,y+6),true,true);
            path.LineTo(new Point(x,y+6),false,false);
        }
        dc.PushOpacity(Math.Min(1,Math.Min(u,1-u)*7));
        dc.DrawGeometry(q>0?Front:Back,Edge,sheet);
        dc.Pop();dc.Pop();dc.Pop();
    }
}
