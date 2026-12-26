using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;

// No live desktop, global pointer changes, tray icon or persistent settings.
internal sealed partial class Pet {
    int checks, taps;
    void Check(bool condition,string text){
        ++checks;
        if(!condition)throw new InvalidOperationException(text+" at zoom="+actor.Zoom);
    }
    public int ProbeStroke(int percent,Wardrobe clothes){
        actor.Art=clothes;
        Apply(percent);
        actor.Measure(new Size(Width,Height));
        actor.Arrange(new Rect(0,0,Width,Height));
        actor.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(Width),(int)Math.Ceiling(Height),96,96,PixelFormats.Pbgra32);
        bitmap.Render(actor);
        var r=actor.Target;
        double z=actor.Zoom,mid=r.Left+r.Width*.45,y=r.Top+r.Height*.12,now=2;
        Check(r.Width>0&&r.Height>0,"offscreen render");
        int gen=life.Generation;
        life.Record=eventName=>{if(eventName=="pat")taps++;};
        cfg["pass"]="0";
        Action<double,double> point=(x,py)=>TrackStroke(new Point(Left+x,Top+py),now+=.032);
        Action<double> head=x=>point(mid+x*z,y);
        Check(OnHair(new Point(mid-10*z,y))&&OnHair(new Point(mid+10*z,y)),"head range");
        for(int j=0;j<220;j++){
            point(j%2==0?r.Left-15:r.Right+15,y);
            head(0);head(0);
        }
        Check(taps==0&&life.Bubble==""&&!pressed,"repeated entry");
        for(int j=0;j<280;j++)head(j%2==0?-2:2);
        Check(taps==0&&life.Bubble=="","stationary hover and jitter");
        ResetStroke();
        head(-10);head(10);point(mid,r.Bottom-1);head(-10);
        Check(taps==0,"cross shoulder and return");
        head(10);now+=.57;head(-10);
        Check(taps==0,"pause and return");
        head(10);Service(now,true);head(-10);
        Check(taps==0,"app pause and return");
        head(10);BeginPress(new Point(mid,y));UpdatePress(initial,false);head(-10);
        Check(taps==0,"click and return");
        head(10);head(6);head(10);
        Check(taps==0,"one direction and tiny reversal");
        head(-10);
        Check(taps==1&&life.Bubble!="","full return");
        for(int j=0;j<8;j++){head(-10);head(10);}
        Check(taps==1,"cooldown");
        now+=1.5;
        for(int j=10;j>=-10;j--)head(j);
        for(int j=-10;j<=10;j++)head(j);
        Check(taps==2,"slow reverse return");
        now+=1.5;
        double before=Left;
        for(int j=0;j<4;j++){
            Left=before+(j%2==0?-10:10)*z;
            TrackStroke(new Point(before+mid,Top+y),now+=.032);
        }
        Left=before;
        Check(taps==2,"moving window stationary pointer");
        // The offscreen clock is stopped. Deliver the elapsed time since the earlier tap.
        Service(now,false);
        int version=life.BubbleVersion;
        BeginPress(new Point(mid,y));UpdatePress(initial,false);
        string first=life.Bubble;
        Check(life.BubbleVersion==version,"first click triggered touch before confirmation");
        BeginPress(new Point(mid,y));UpdatePress(initial,false);
        Service(.27,false);
        Check(life.BubbleVersion==version&&life.Bubble==first&&openCount==0,"double click triggered interaction");
        BeginPress(new Point(mid,y));UpdatePress(initial,false);
        Service(now+.30,false);
        Check(life.BubbleVersion==version+1&&life.Bubble!=first&&message.Text==life.Bubble&&openCount==0&&taps==2,"third tap resumes without a stroke or chat");
        BeginPress(new Point(mid,y));UpdatePress(initial,false);Service(.201,false);
        Check(life.BubbleVersion==version+2&&message.Text==life.Bubble&&openCount==0,"single follows stroke and triple");
        Check(life.Generation==gen&&life.Pose=="desk","stable pose");
        Console.WriteLine("PASS outfit {4} {0}% {1} checks | head region width={2:F1} DIP | {3} intentional strokes",percent,checks,r.Width*.57,taps,clothes.Id);
        return checks;
    }
    public void ProbeLoad(){
        var timer=Stopwatch.StartNew();var a=actor.Art.Sit;double t1=timer.Elapsed.TotalMilliseconds;
        var b=actor.Art.React(4);double t2=timer.Elapsed.TotalMilliseconds;
        var c=actor.Art.Action;double t3=timer.Elapsed.TotalMilliseconds;
        Console.WriteLine("Cold sheets on this machine: sit {0:F1} ms, gesture {1:F1} ms, action {2:F1} ms",t1,t2-t1,t3-t2);
    }
}
internal static class StrokeProbe {
    [STAThread] static int Main(){
        try{
            int count=0;
            foreach(int id in Wardrobe.AppearanceIds){
                var clothes=new Wardrobe(id);
                foreach(int percent in new[]{40,60,100,140,180,250}){
                    var p=new Pet(true);count+=p.ProbeStroke(percent,clothes);
                    if(percent==250&&id==0)p.ProbeLoad();
                }
            }
            Console.WriteLine("Passed {0} checks",count);return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
