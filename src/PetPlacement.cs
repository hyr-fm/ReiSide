using System;
using System.Globalization;
using System.Windows;

[Flags]
internal enum PetEdge { None=0, Left=1, Right=2, Top=4, Bottom=8 }

internal sealed partial class Pet
{
    // Subtracting fractional screen origins can turn 6 into 6.00000000001.
    const double SnapDistance=6+1e-6;
    PetEdge dock;
    Rect workArea=Rect.Empty,lastBody=Rect.Empty;
    Point placed,preferred;
    internal Rect Body { get { return actor.BodyBounds(Width,Height); } }

    static double FitAxis(double value,double low,double high,bool first,bool last)
    {
        if(high<low)return (low+high)*.5;
        if(first)return low;
        if(last)return high;
        return Math.Max(low,Math.Min(value,high));
    }

    // Bounds are relative to the transparent drawing surface. The visible
    // figure can touch an edge even when the surface straddles two monitors.
    internal static Point FitBody(Point p,Rect body,Rect area,PetEdge edges)
    {
        return new Point(
            FitAxis(p.X,area.Left-body.Left,area.Right-body.Right,
                (edges&PetEdge.Left)!=0,(edges&PetEdge.Right)!=0),
            FitAxis(p.Y,area.Top-body.Top,area.Bottom-body.Bottom,
                (edges&PetEdge.Top)!=0,(edges&PetEdge.Bottom)!=0));
    }

    static PetEdge NearEdge(Point origin,Rect body,Rect area)
    {
        PetEdge edge=PetEdge.None;
        if(origin.X+body.Left-area.Left<=SnapDistance)edge|=PetEdge.Left;
        else if(area.Right-origin.X-body.Right<=SnapDistance)edge|=PetEdge.Right;
        if(origin.Y+body.Top-area.Top<=SnapDistance)edge|=PetEdge.Top;
        else if(area.Bottom-origin.Y-body.Bottom<=SnapDistance)edge|=PetEdge.Bottom;
        return edge;
    }

    void PlaceBody(Point p,Rect body,Rect area,bool remember=true)
    {
        workArea=area;
        lastBody=body;
        placed=FitBody(p,body,area,dock);
        // A taller reaction may temporarily need extra room. When it ends,
        // return to the user's last drop, even a few pixels outside snap range.
        if(remember)preferred=placed;
        if(Math.Abs(Left-placed.X)>.001)Left=placed.X;
        if(Math.Abs(Top-placed.Y)>.001)Top=placed.Y;
    }

    void Move(double x,double y)
    {
        var body=Body;
        // Resizing a pet on a shared edge can put its provisional centre on
        // the neighbouring display. Only a drag, restore or recall picks a
        // different monitor. Changes in size use the current one.
        var area=workArea.IsEmpty?Shell.WorkAt(this,new Point(x+body.Left+body.Width/2,
            y+body.Top+body.Height/2)):workArea;
        PlaceBody(new Point(x,y),body,area);
        bool right=actor.FaceRight;
        FaceInward();
        if(right!=actor.FaceRight)PlaceBody(placed,Body,area);
    }

    void DragTo(Point p,Point cursor,bool released)
    {
        Rect body=Body,area=Shell.WorkAt(this,cursor);
        dock=released?NearEdge(p,body,area):PetEdge.None;
        PlaceBody(p,body,area);
        PositionSpeech();
    }

    void RefreshBody(bool checkArea)
    {
        if(drag||workArea.IsEmpty)return;
        Rect body=Body;
        bool moved=Math.Abs(placed.X-Left)>1.1||Math.Abs(placed.Y-Top)>1.1;
        Rect area=checkArea||moved?Shell.Here(this):workArea;
        if(!moved&&body==lastBody&&area==workArea)return;
        // An external window move supersedes the old position. Keep the
        // attachment when Windows itself changed the available workspace.
        if(moved&&area==workArea)dock=PetEdge.None;
        PlaceBody(moved?new Point(Left,Top):preferred,body,area,moved||area!=workArea);
        if(chat!=null&&chat.IsVisible)chat.FollowPet(this);
        PositionSpeech();
    }

    void Home()
    {
        dock=PetEdge.Right|PetEdge.Bottom;
        PlaceBody(new Point(),Body,Shell.Area(this));
        FaceInward();
        RefreshBody(false);
        PositionSpeech();
    }

    PetEdge ReadEdges()
    {
        int value;
        if(!int.TryParse(Get("dock",""),out value)||value<0||value>15||
            (value&3)==3||(value&12)==12)return PetEdge.None;
        return (PetEdge)value;
    }

    void RestorePosition()
    {
        double x,y;
        if(!double.TryParse(Get("x",""),NumberStyles.Float,CultureInfo.InvariantCulture,out x)||
           !double.TryParse(Get("y",""),NumberStyles.Float,CultureInfo.InvariantCulture,out y)||
           !(Math.Abs(x)<100000&&Math.Abs(y)<100000)){Home();return;}
        dock=ReadEdges();
        workArea=Rect.Empty;
        Move(x-Width/2,y-Height);
    }

    void StorePosition()
    {
        cfg["x"]=(preferred.X+Width/2).ToString("R",CultureInfo.InvariantCulture);
        cfg["y"]=(preferred.Y+Height).ToString("R",CultureInfo.InvariantCulture);
        cfg["dock"]=((int)dock).ToString(CultureInfo.InvariantCulture);
    }
}
