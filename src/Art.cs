using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed class Frame
{
    public BitmapSource Image;
    public Rect Source;
    public double Height, Width;
    public double Pivot;
    public Frame(BitmapSource bitmap,Int32Rect box,double height)
    {
        Source = new Rect(box.X,box.Y,box.Width,box.Height);
        var crop = new CroppedBitmap(bitmap,box);
        crop.Freeze();
        Image=crop;
        Height=height;
        Width=height*box.Width/box.Height;
    }
    public void AlignFeet(){
        var image=new FormatConvertedBitmap(Image,PixelFormats.Bgra32,null,0);
        int w=image.PixelWidth,h=image.PixelHeight,rows=Math.Max(1,h/14);
        byte[] p=new byte[w*rows*4];
        image.CopyPixels(new Int32Rect(0,h-rows,w,rows),p,w*4,0);
        double sum=0;int n=0;
        for(int i=3;i<p.Length;i+=4)if(p[i]>127){sum+=((i/4)%w)+.5;n++;}
        if(n>0)Pivot=(.5-sum/(w*n))*Width;
    }
    public void MatchStandingDensity(){
        // Both coat portraits are supplied at roughly twice the density of
        // the pose sheets. Filter once before WPF scales to the screen. Keep
        // the source rectangle unchanged for the high-resolution eye masks.
        if(Image.PixelHeight<Height*8)return;
        var filtered=new TransformedBitmap(Image,new ScaleTransform(.5,.5));
        filtered.Freeze();Image=filtered;
    }
}

internal sealed class Wardrobe
{
    public readonly Frame[] Still=new Frame[4];
    Frame[] actions,sitting,floor;
    readonly Frame[][] reactions=new Frame[3][];
    static Frame[] Set(string name,params double[] heights){
        var a=new Frame[4];Sheet(name,a,heights);return a;
    }
    public Frame[] Action{get{return actions??(actions=Set("action"+Id,110,205,143,143));}}
    public Frame[] Sit{get{
        if(sitting==null){
            sitting=Set(Id==0?"sit0":"feel"+Id+"3",180,164,147,147);
            // The stool is the same width in all four panels. Register its
            // outside leg to the first standing pose, not the changing box
            // of the torso and hair as she leans forward.
            Stride.Align(sitting[0]);
            double stool=sitting[0].Pivot+sitting[0].Width*.5;
            foreach(Frame f in sitting)f.Pivot=stool-f.Width*.5;
        }
        return sitting;
    }}
    public Frame[] Floor{get{
        if(floor==null){
            floor=new Frame[5];
            Sheet("floor"+Id,floor,new double[]{180,164,147,129,111});
            // A short forward lean followed by weight shifting back onto
            // the floor. Register on the skull, never the widening skirt.
            double[] lean={0,-4,-4,-1,2.5};
            for(int i=0;i<floor.Length;i++){
                Stride.Align(floor[i]);
                floor[i].Pivot+=lean[i];
            }
        }
        return floor;
    }}
    public Frame React(int n){
        int k=n/4;
        double h=k==1?180:143;
        if(reactions[k]==null)reactions[k]=Set("feel"+Id+k,h,h,h,h);
        return reactions[k][n%4];
    }
    Frame[] tilt;
    Frame[] aside;
    public Frame Aside(double age){
        if(aside==null){
            aside=new Frame[4];
            Sheet("aside"+Id,aside,new double[]{180,180,180,179});
            foreach(Frame f in aside)f.AlignFeet();
        }
        // Small head turn, with a follow-through at the shoulders, then a downward glance.
        return aside[age<.13?0:age<.31?1:age<.57?2:age<2.65?3:age<3.35?2:age<3.7?1:0];
    }
    public Frame Tilt(double age){
        if(tilt==null){
            tilt=new Frame[4];
            Sheet("tilt"+Id,tilt,new double[]{143,142,141,141});
            foreach(Frame f in tilt)f.AlignFeet();
        }
        // Her head reaches its angle first. The ends of her bob settle an instant later.
        return tilt[age<.12?0:age<.25?1:age<.43?2:age<3.50?3:age<3.65?2:age<3.81?1:0];
    }
    public static readonly string[] Responses={"look","tilt","smile","shy","hair","wave","offer","hand","drawing","flowers","listen","yawn"};
    private Stride steps;
    public Stride Steps {get{return steps??(steps=new Stride(Id));}}
    static Frame[] night;
    public static Frame Pillow(double age){
        if(night==null){
            night=new Frame[4];
            Sheet("night",night,new double[]{111,111,102,101});
        }
        double t=age%19;
        return night[t<4?0:t<5.5?1:t<9?2:3];
    }
    public readonly int Id;
    public static readonly string[] Names={"蓝白校服","白色驾驶服","针织衫与绿裙","深色大衣与围巾","牛角扣大衣 · 戴帽","牛角扣大衣 · 放下帽子"};
    public static readonly string[] Basic={"stand","desk","knees","read"};
    public static readonly string[] Events={"sleep","stretch","drink","eat"};

    internal static BitmapSource Read(string name)
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png")){
            if(stream==null) throw new FileNotFoundException(name);
            var b=new BitmapImage();
            b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.StreamSource=stream; b.EndInit();
            b.Freeze(); return b;
        }
    }
    // Measure the transparent gutters, as the drawings are not aligned to a rigid grid.
    public static void Sheet(string name,Frame[] output,double[] heights)
    {
        var bitmap=Read(name);
        int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
        var f=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        byte[] p=new byte[w*h*4]; f.CopyPixels(p,w*4,0);
        int[] count=new int[w], top=new int[w], bottom=new int[w];
        for(int x=0;x<w;x++)top[x]=h;
        for(int y=0,k=3;y<h;y++)for(int x=0;x<w;x++,k+=4)if(p[k]>72){
            count[x]++;top[x]=Math.Min(top[x],y);bottom[x]=y;
        }
        int cells=output.Length;
        int[] cuts=new int[cells+1];cuts[cells]=w;
        for(int i=1;i<cells;i++){
            int target=w*i/cells,best=target;
            double score=double.MaxValue;
            for(int x=target-w/(2*cells);x<target+w/(2*cells);x++){
                double cost=Math.Abs(target-x)*.01;
                for(int j=-3;j<=3;j++)cost+=count[x+j];
                if(cost<score){score=cost;best=x;}
            }
            cuts[i]=best;
        }
        for(int i=0;i<cells;i++){
            int l=w,r=0,t=h,b=0;
            for(int x=cuts[i];x<cuts[i+1];x++) if(count[x]>=3){
                l=Math.Min(l,x);r=x;t=Math.Min(t,top[x]);b=Math.Max(b,bottom[x]);
            }
            if(b<=t || r<=l)throw new InvalidDataException(name+" "+i);
            output[i]=new Frame(bitmap,new Int32Rect(l,t,r-l+1,b-t+1),heights[i]);
        }
    }
    public Wardrobe(int id)
    {
        Id=id;
        Sheet(id==0?"poses":id==1?"pilot":"base"+id,Still,new double[]{180,124,90,143});
        // Downcast pose only. Selecting a whole new drawing to blink moved
        // the desk, shoulders and hair by several pixels at larger sizes.
        Still[1]=Set("dream"+Id,124,124,124,124)[3];
        if(id==4) Still[0]=new Frame(Read("winter"),new Int32Rect(200,6,480,1745),180);
        if(id==5) Still[0]=new Frame(Read("duffle"),new Int32Rect(180,27,524,1710),180);
        if(id>=4)Still[0].MatchStandingDensity();
    }
}

internal sealed class Actor : FrameworkElement
{
    public Wardrobe Art;
    public string Pose="desk";
    public double Time,Age,Blink,LookX,LookY,Zoom=1;
    public double PaintedLids=double.NaN;
    public double LidAmount {get{return DeskLids.Amount(Age,Blink);}}
    public bool FixedDesk {get{return Pose=="desk"&&Transition<0;}}
    public bool Leftward;
    public double StepsTaken,Turn=-1,HeartUntil,RestAge;
    public double StepWidth=Stride.Cycle*.5,FootCorrection;
    public Footfall? Landing;
    public int SectionSteps=-1;
    public double PageStart=double.NegativeInfinity;
    public double PageTime{get{return Time-PageStart<12?Time-PageStart:(Age+14)%21;}}
    public string Rest;
    public Rect Target;
    public double Ground, HeadY;
    public int Previous=1, Transition=-1;
    public bool Rising,FloorSeat;
    public int SeatStages=4;
    public double SeatRate {get{return FloorSeat?8.75:7;}}
    public bool CanTouch;
    public Rect TouchPad=Rect.Empty;
    static readonly Brush HitFilm=new SolidColorBrush(Color.FromArgb(2,128,152,180));
    static readonly Brush Rose=new SolidColorBrush(Color.FromRgb(207,100,116));
    public Actor(){RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);}
    // Use this pose's drawing even before WPF has arranged the next frame.
    // HeadY is a result of painting and can still describe the previous pose.
    Frame Drawing(out int pose)
    {
        pose=Array.IndexOf(Wardrobe.Basic,Pose);
        int action=Array.IndexOf(Wardrobe.Events,Pose);
        int feeling=Array.IndexOf(Wardrobe.Responses,Pose);
        Frame f;
        if(Transition>=0) { f=(FloorSeat?Art.Floor:Art.Sit)[Transition]; pose=-1; }
        else if(Pose=="aside"){f=Art.Aside(Age);pose=-1;}
        else if(Pose=="walk")f=Art.Steps.Turn(Turn);
        else if(Pose=="desk")f=Art.Still[1];
        else if(Pose=="pillow")f=Wardrobe.Pillow(Age);
        else if(feeling>=0){
            if(Pose=="listen"&&Age<.3)f=Art.Still[3];
            else if(Pose=="wave"&&Age<.25)f=Art.React(4);
            else if(Pose=="shy"&&Age<.22)f=Art.React(2);
            else if(Pose=="tilt")f=Art.Tilt(Age);
            else f=Art.React(feeling);
        }
        else if(action>=0) f=Art.Action[action];
        else { if(pose<0)pose=Previous; f=Art.Still[pose]; }
        return f;
    }
    internal const double TallestPose=205;
    internal double SpeechClearance {
        get {
            // Heights above the floor, excluding the window's 3-DIP inset.
            // Include the entire action, not the bob of a single frame.
            if(Pose=="stretch")return TallestPose;
            if(Pose=="hand"&&Time<HeartUntil)return 194;
            if(Transition>=0||Pose=="walk"||Pose=="aside")return 180;
            if(Pose=="sleep")return 110+21;
            if(Pose=="pillow")return 111+21;
            if(Pose=="tilt")return 143;
            int pose;
            return Drawing(out pose).Height;
        }
    }
    protected override void OnRender(DrawingContext dc)
    {
        if(Art==null)return;
        double z=Zoom;
        bool walking=Pose=="walk"&&Transition<0, pat=Pose=="hand"&&Time<HeartUntil&&Transition<0;
        int pose;
        Frame f=Drawing(out pose);
        double wave=Math.Sin(Time*1.67), center=ActualWidth*.5, y=ActualHeight-3*z;
        Ground=y;
        double h=f.Height*z,w=f.Width*z;
        double rise=walking||FixedDesk?0:z*wave*.55;
        if(pat)rise-=Math.Pow(Math.Sin(Math.Min(Age,1.2)*Math.PI/1.2),2)*3*z;
        double shift=f.Pivot*z;
        var dest=new Rect(center-w/2+shift,y-h-rise,w,h+rise);
        bool profile=walking&&Art.Steps.Profile(f);
        if(profile){
            bool moving=Rest!="pause"&&Turn<0;
            var cycle=Landing??(moving?Footfall.Sample(StepsTaken/(Stride.Cycle*.5),SectionSteps,StepWidth):new Footfall());
            dest=Art.Steps.Side.Arrange(center,y,z,cycle,FootCorrection);
        }
        bool mirror=walking&&Leftward&&(Turn<0||Math.Abs(Turn-.5)>.05556);
        Target=mirror?new Rect(2*center-dest.Right,dest.Y,dest.Width,dest.Height):dest;HeadY=dest.Top;
        if(CanTouch){
            var hit=Target;hit.Inflate(2,2);
            dc.DrawRectangle(HitFilm,null,hit);
            if(!TouchPad.IsEmpty)dc.DrawEllipse(HitFilm,null,
                new Point(TouchPad.Left+TouchPad.Width/2,TouchPad.Top+TouchPad.Height/2),TouchPad.Width/2,TouchPad.Height/2);
        }
        if(mirror)dc.PushTransform(new ScaleTransform(-1,1,center,y));
        if(profile)Art.Steps.Side.Draw(dc,center,y,z);
        else dc.DrawImage(f.Image,dest);
        PaintedLids=FixedDesk?LidAmount:double.NaN;
        if(FixedDesk)DeskLids.Draw(dc,Art.Id,f.Source,dest,PaintedLids);
        else if(pose>=0){
            Eyes.Draw(dc,Art.Id,pose,f.Source,dest,Blink,LookX,LookY,pat);
            if(pose==3) BookPage.Draw(dc,Art.Id,f.Source,dest,PageTime);
        }
        if(mirror)dc.Pop();
        if(pat){
            for(int i=0;i<3;i++){
                double a=(Age+i*.5)%1.5/1.5;
                dc.PushOpacity(Math.Sin(a*Math.PI)*.85);
                dc.PushTransform(new TranslateTransform(center+(18+i*4)*z,dest.Top+(12-a*22)*z));
                dc.PushTransform(new ScaleTransform(z*.62,z*.62));
                dc.DrawGeometry(Rose,null,Heart);dc.Pop();dc.Pop();dc.Pop();
            }
        }
        if(Pose=="sleep"||Pose=="pillow"&&Age%19>=9){
            for(int i=0;i<2;i++){
                double a=(Time*.45+i*.5)%1;
                var text=new FormattedText("z",System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,new Typeface("Georgia"),(10+4*a)*z,Brushes.SlateGray,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.PushOpacity(.9*Math.Sin(a*Math.PI));
                dc.DrawText(text,new Point(dest.Left+(10+8*a)*z,dest.Top-(a*20)*z));
                dc.Pop();
            }
        }
    }
    static readonly Geometry Heart=Geometry.Parse("M0,3 C-8,-4 -11,5 0,11 C11,5 8,-4 0,3 Z");
}
