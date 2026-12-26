// Landmarks in the supplied side and passing drawings. This table is shared
// between the offline atlas cutter and the lightweight WPF joint renderer.
internal sealed class SideModel {
    public const double EyeX=448,EyeY=211,HeadX=1.145,HeadY=1.07;
    public const int Width=260, Height=887, Parts=10;
    public readonly int Id,SourceX,Top,Floor,Center,ShoulderX,ShoulderY,HipX,HipY,
        CalfX,CalfFloor,AnkleX;
    public readonly double Scale;
    // A pre-cut atlas has no source or passing-pose coordinates for RigBake.
    public bool Precut {get{return SourceX<0;}}
    public readonly int AnkleY,Waist,LayerCount;
    readonly int kneeOffset;
    public int KneeY {get{return Floor-kneeOffset;}}
    public const int Body=0, Hem=1, Arm=2, Thigh=3, Shin=4, Shoe=5, Far=4, Lining=Parts;
    internal SideModel(int id,int x,int top,int floor,int center,int sx,int sy,int hx,int hy,int calf,int sole,int ax,
              int ankleHeight=55,int waist=397,bool lining=false,int kneeOffset=252) {
        Id=id;SourceX=x;Top=top;Floor=floor;Center=center;ShoulderX=sx;ShoulderY=sy;
        HipX=hx;HipY=hy;CalfX=calf;CalfFloor=sole;AnkleX=ax;
        AnkleY=floor-ankleHeight;Waist=waist;LayerCount=lining?Parts+1:Parts;
        this.kneeOffset=kneeOffset;
        Scale=180.0/(floor-top);
    }
    // This atlas is cut from the single profile in stride22t, including
    // the boot. The original six use a second passing pose for the lower leg.
    public static readonly SideModel McEva=new SideModel(22,100,52,865,125,101,253,128,431,213,865,113,74,411,true);
    public static readonly SideModel[] All={
        new SideModel(0,120,30,862,115,115,264,121,431,648,854,107,waist:352),
        new SideModel(1,113,68,845,122,99,246,108,407,662,831,101),
        new SideModel(2,104,56,861,123,109,249,122,433,672,846,115,waist:487),
        new SideModel(3,108,42,865,126,114,250,128,438,666,854,116),
        new SideModel(4,140,49,855,115,111,259,124,429,665,849,115),
        new SideModel(5,146,45,854,128,112,259,122,426,663,847,113),
        new SideModel(6,-1,54,860,122,109,249,122,433,-1,-1,115,waist:469)
    };
}
