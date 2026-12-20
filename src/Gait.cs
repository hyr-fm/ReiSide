using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The phase is measured in travelled half-strides. During support a shoe's
// world position is the fixed (integer) station, independent of the timer.
// At both ends of a leg of the route the two feet close at the same station.
internal struct Footfall {
    public struct Foot {
        public double X, Lift, Degrees;
    }
    public Foot Near, Far;
    public double Drop, Arm, Cloth;
    public static Footfall Sample(double phase,int count,double step){
        var f=new Footfall();
        if(count==0||step<=0)return f;
        double u=count<0 ? 4+Math.Abs(phase%2) : Math.Max(0,Math.Min(count,phase));
        int station=(int)Math.Floor(u+.5);
        bool first=station==0,last=station==count;
        double p=first?2*u:last?1+2*(u-count):u-station+.5;
        double start=station-(first?0:1),end=station+(last?0:1);
        double swing=p*p*(3-2*p);
        double arc=Math.Sin(Math.PI*p);
        double strength=Math.Min(1,step/21)*(first||last?.74:1);
        var planted=new Foot{X=(station-u)*step};
        var moving=new Foot{X=(start+(end-start)*swing-u)*step};
        moving.Degrees=strength*arc*arc*(4+32*Math.Cos(Math.PI*p));
        // The toe passes above the floor first, followed by the heel.
        double tilt=moving.Degrees*Math.PI/180;
        moving.Lift=3.25*strength*arc*arc+Math.Max(16*Math.Sin(tilt),-5.3*Math.Sin(tilt));
        f.Near=station%2==0?planted:moving;
        f.Far=station%2==0?moving:planted;
        double reach=f.Near.X-f.Far.X;
        double span=Math.Min(1,Math.Abs(reach)/step);
        f.Drop=span*span*Math.Max(.8,Math.Min(3.2,.52+step*step/640));
        f.Arm=Math.Max(-13,Math.Min(13,reach*.465));
        // A little lag after toe-off, settling to zero with the last step.
        double weight=count<0?1:Math.Min(1,Math.Min(u,count-u)*2);
        f.Cloth=1.08*Math.Sin(Math.PI*(u-.095))*weight*strength;
        return f;
    }
}

// A manual "sit here" can arrive while a foot is still in the air. Finish
// at the current window position. The free leg lands first, then the weight
// changes sides so the old support shoe can be brought alongside it.
internal sealed class WalkStop {
    readonly Footfall start;
    readonly double gather,turn,turnTime;
    readonly bool nearDown;
    double time;
    public WalkStop(Actor actor){
        turn=Math.Max(0,actor.Turn);
        turnTime=Math.Abs(.5-turn)*1.12;
        if(actor.Turn>=0||actor.Rest!=null)return;
        double step=actor.StepsTaken/(Stride.Cycle*.5);
        start=Footfall.Sample(step,actor.SectionSteps,actor.StepWidth);
        nearDown=(int)Math.Floor(step+.5)%2==0;
        double extent=Math.Max(Math.Abs(start.Near.X)+start.Near.Lift,Math.Abs(start.Far.X)+start.Far.Lift);
        gather=.36*Math.Min(1,Math.Sqrt(extent/7));
    }
    static double Ease(double t){
        t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);
    }
    static void Land(ref Footfall.Foot foot,double t){
        double arc=4*t*(1-t);
        foot.Lift=foot.Lift*(1-t)+arc*Math.Min(2.7,Math.Abs(foot.X)*.25);
        foot.Degrees*=1-t;foot.X*=1-t;
    }
    public bool Advance(Actor actor,double dt){
        time+=Math.Max(0,dt);
        if(time<gather){
            double t=time/gather;
            double first=Ease(t/.55),last=Ease((t-.55)/.45),weight=1-Ease(t);
            var f=start;
            Land(ref f.Near,nearDown?last:first);
            Land(ref f.Far,nearDown?first:last);
            f.Drop*=weight;f.Arm*=weight;f.Cloth*=weight;
            actor.Landing=f;
            return true;
        }
        actor.Landing=null;
        double p=turnTime>0?Math.Min(1,(time-gather)/turnTime):1;
        actor.Turn=turn+(.5-turn)*p;
        return p<1;
    }
}

// An articulated, single-exposure side view. The two legs, two sleeves,
// hanging fabric and the head/torso are independent pieces of the same
// illustration. No previous frame, opacity fade or second face is drawn.
internal sealed class SideRig {
    readonly SideModel m;
    readonly BitmapSource[] part=new BitmapSource[SideModel.Parts];
    readonly Rect[] region=new Rect[SideModel.Parts];
    readonly int[] order=new int[SideModel.Parts];
    readonly Matrix[] transforms=new Matrix[SideModel.Parts];
    int draws;
    double minX,maxX;
    public SideRig(int id){
        m=SideModel.All[id];
        BitmapSource atlas=Wardrobe.Read("gait"+id);
        const int w=SideModel.Width,h=SideModel.Height;
        if(atlas.PixelWidth!=w*SideModel.Parts || atlas.PixelHeight!=h)throw new InvalidOperationException("Incorrect side atlas");
        var decoded=new FormatConvertedBitmap(atlas,PixelFormats.Pbgra32,null,0);
        var buf=new byte[w*h*4];
        for(int i=0;i<part.Length;i++){
            decoded.CopyPixels(new Int32Rect(i*w,0,w,h),buf,w*4,0);
            int l=w,r=-1,t=h,b=-1;
            for(int y=0,p=3;y<h;y++)for(int x=0;x<w;x++,p+=4)if(buf[p]>4){
                l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
            }
            if(r<l)continue;
            int width=r-l+1,height=b-t+1;
            // Give each piece its own texture. Texture filtering must never
            // reach another arm or shoe across a cell boundary.
            var pixels=new byte[width*height*4];
            for(int row=0;row<height;row++)Buffer.BlockCopy(buf,((t+row)*w+l)*4,pixels,row*width*4,width*4);
            part[i]=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,pixels,width*4);
            part[i].Freeze();
            region[i]=new Rect(l,t,width,height);
        }
    }
    void Place(int index,double angle,double pivotX,double pivotY,double dx,double dy){
        if(part[index]==null)return;
        Matrix matrix=Matrix.Identity;
        if(angle!=0)matrix.RotateAt(angle,pivotX,pivotY);
        matrix.Translate(dx,dy);
        var box=Rect.Transform(region[index],matrix);
        minX=Math.Min(minX,box.Left);maxX=Math.Max(maxX,box.Right);
        order[draws]=index;transforms[draws++]=matrix;
    }
    void Leg(Footfall.Foot foot,double dip,bool far,double correction){
        int layer=far?SideModel.Far:0;
        double px=1/m.Scale;
        double x=m.AnkleX+(foot.X+(far?1.1:-.25)+correction)*px;
        double y=m.AnkleY-foot.Lift*px;
        double hx=m.HipX,hy=m.HipY+dip;
        double kx=m.Id==1?111:m.AnkleX+5,ky=m.KneeY;
        double upper=Math.Sqrt(Math.Pow(kx-m.HipX,2)+Math.Pow(ky-m.HipY,2));
        double lower=Math.Sqrt(Math.Pow(m.AnkleX-kx,2)+Math.Pow(m.AnkleY-ky,2));
        // Solve the knee forward from the hip and the fixed ankle, using
        // a forward knee bend for both sides, including the mirrored walk.
        double dx=x-hx,dy=y-hy,d=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double along=(upper*upper-lower*lower+d*d)/(2*d);
        double bend=Math.Sqrt(Math.Max(0,upper*upper-along*along));
        double kneeX=hx+(dx*along+dy*bend)/d,kneeY=hy+(dy*along-dx*bend)/d;
        double a=(Math.Atan2(y-kneeY,x-kneeX)-Math.Atan2(m.AnkleY-ky,m.AnkleX-kx))*180/Math.PI;
        double b=(Math.Atan2(kneeY-hy,kneeX-hx)-Math.Atan2(ky-m.HipY,kx-m.HipX))*180/Math.PI;
        Place(layer+SideModel.Shin,a,m.AnkleX,m.AnkleY,x-m.AnkleX,y-m.AnkleY);
        Place(layer+SideModel.Shoe,foot.Degrees,m.AnkleX,m.AnkleY,x-m.AnkleX,y-m.AnkleY);
        Place(layer+SideModel.Thigh,b,m.HipX,m.HipY,0,dip);
    }
    public Rect Arrange(double center,double ground,double zoom,Footfall cycle,double correction){
        minX=Double.MaxValue;maxX=Double.MinValue;draws=0;
        double dip=cycle.Drop/m.Scale;
        Place(SideModel.Far+SideModel.Arm,-cycle.Arm,m.ShoulderX,m.ShoulderY,0,dip);
        Leg(cycle.Far,dip,true,correction);
        Leg(cycle.Near,dip,false,correction);
        Place(SideModel.Body,0,0,0,0,dip);
        Place(SideModel.Hem,cycle.Cloth,m.HipX,m.Waist,0,dip);
        Place(SideModel.Arm,cycle.Arm,m.ShoulderX,m.ShoulderY,0,dip);
        double z=zoom*m.Scale;
        double height=zoom*(180-cycle.Drop);
        return new Rect(center+(minX-m.Center)*z,ground-height,(maxX-minX)*z,height);
    }
    public void Draw(DrawingContext dc,double center,double ground,double zoom){
        double z=zoom*m.Scale;
        for(int i=0;i<draws;i++){
            int index=order[i];
            Matrix matrix=transforms[i];
            matrix.Translate(-m.Center,-m.Floor);
            matrix.Scale(z,z);
            matrix.Translate(center,ground);
            var transform=new MatrixTransform(matrix);transform.Freeze();
            dc.PushTransform(transform);
            dc.DrawImage(part[index],region[index]);
            dc.Pop();
        }
    }
}
