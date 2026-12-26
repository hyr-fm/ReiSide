using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Offscreen raster measurements only. No edits to source imagery or the application.
internal static class Probe {
    const BindingFlags Access=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static FrameworkElement actor;
    static RenderTargetBitmap bmp;
    static int outfit,scale,w,h;
    static Rect deskCrop;
    static double z;
    static StreamWriter csv;
    static StringBuilder log=new StringBuilder();
    static int draws;
    static readonly double[] boundaries={8,18.6,19.2,21,21.5,36};
    static readonly double[] blink={0,.125,.25,.251,.4,.6,.779,.781,1,.781,.779,.6,.4,.251,.25,.125,0};
    static void Say(string s){Console.WriteLine(s);log.AppendLine(s);}
    static void Put(string name,object value){actor.GetType().GetField(name,Access).SetValue(actor,value);}
    static Rect Target(){return (Rect)actor.GetType().GetField("Target",Access).GetValue(actor);}
    class Frame {
        public byte[] bgra;
        public Rect target;
        public double age,time,blink;
    }
    static Frame Shot(double age,double time,double amount) {
        Put("Age",age);Put("Time",time);Put("Blink",amount);
        actor.InvalidateVisual();
        var size=new Size(Math.Max(166,148*z),220*z+62);
        actor.Measure(size);actor.Arrange(new Rect(new Point(),size));actor.UpdateLayout();
        if(bmp==null||bmp.PixelWidth!=w||bmp.PixelHeight!=h)
            bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        else bmp.Clear();
        bmp.Render(actor);draws++;
        var f=new Frame{bgra=new byte[w*h*4],age=age,time=time,blink=amount,target=Target()};
        bmp.CopyPixels(f.bgra,w*4,0);
        if(f.target.Width<1||f.target.Height<1||f.target.Top<0||f.target.Bottom>h)throw new Exception("Bad frame "+f.target);
        return f;
    }
    class Series {
        public int pairs,nonzero,visible,peak,peakAny,peakEye,peakMax,peakHair,peakDesk,peakShoe,peakChair,peakBody;
        public double headDy,widthDx;
        public void Print(string name){
            Say(string.Format("{0} pairs={1}, outside-changes={2}, visible={3}, outside-pixels<peak>={4}, visible-pixels<peak>={5}, eye-pixels<peak>={6}, max-channel={7}, head-dy={8:f5}, width-dx={9:f5}, hair/desk/body/shoes/chair visible peaks={10}/{11}/{12}/{13}/{14}",name,pairs,nonzero,visible,peakAny,peak,peakEye,peakMax,headDy,widthDx,peakHair,peakDesk,peakBody,peakShoe,peakChair));
        }
    }
    static Series ageSeries=new Series(),blinkSeries=new Series(),controlSeries=new Series();
    static void Match(string kind,Series group,Frame a,Frame b) {
        var t=a.target; t.Union(b.target);
        // The large eyes in the Q uniform sit lower than the downcast eyes.
        var eye=new Rect(t.Left+t.Width*.208,t.Top+t.Height*.102,t.Width*.286,t.Height*.122);
        if(outfit==23){
            // Landmarks in q23Base.png, before the transparent margins are removed.
            double k=t.Height/deskCrop.Height;
            eye=new Rect(t.X+(472-deskCrop.X)*k,t.Y+(168-deskCrop.Y)*k,164*k,52*k);
        }
        eye.Inflate(1.25,1.25);
        int hair=0,body=0,desk=0,chair=0,shoes=0,eyes=0,visible=0,any=0,max=0,total=0;
        int x0=Math.Max(0,(int)t.Left-3),x1=Math.Min(w,(int)Math.Ceiling(t.Right)+3);
        int y0=Math.Max(0,(int)t.Top-3),y1=Math.Min(h,(int)Math.Ceiling(t.Bottom)+3);
        for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
            int p=(y*w+x)*4;
            int d=0;
            for(int k=p;k<p+4;k++){int v=Math.Abs(a.bgra[k]-b.bgra[k]);if(v>d)d=v;}
            if(eye.Contains(x+.5,y+.5)){if(d!=0)eyes++;continue;}
            if(a.bgra[p+3]>0||b.bgra[p+3]>0)total++;
            if(d==0)continue;
            any++;
            max=Math.Max(max,d);
            if(d<12)continue;
            visible++;
            double u=(x+.5-t.Left)/t.Width,vv=(y+.5-t.Top)/t.Height;
            if(vv<.255)hair++;
            else if((vv>.456&&vv<.522&&u<.73)||(u<.105&&vv>.49))desk++;
            else if(u>.716&&vv>.653)chair++;
            else if(vv>.928&&u>.20&&u<.625)shoes++;
            else body++;
        }
        double dy=Math.Abs(a.target.Top-b.target.Top),dx=Math.Abs(a.target.Width-b.target.Width);
        group.pairs++;if(any!=0)group.nonzero++;if(visible!=0)group.visible++;
        group.peak=Math.Max(group.peak,visible);group.peakAny=Math.Max(group.peakAny,any);group.peakEye=Math.Max(group.peakEye,eyes);
        group.peakMax=Math.Max(group.peakMax,max);group.widthDx=Math.Max(group.widthDx,dx);group.headDy=Math.Max(group.headDy,dy);
        group.peakDesk=Math.Max(group.peakDesk,desk);group.peakHair=Math.Max(group.peakHair,hair);group.peakBody=Math.Max(group.peakBody,body);
        group.peakChair=Math.Max(group.peakChair,chair);group.peakShoe=Math.Max(group.peakShoe,shoes);
        csv.WriteLine("{0},{1},{2},{3:f5},{4:f5},{5:f5},{6:f5},{7:f5},{8:f5},{9},{10},{11},{12},{13},{14},{15},{16},{17},{18},{19:f6},{20:f6}",
            outfit,scale,kind,a.age,b.age,a.time,b.time,a.blink,b.blink,total,eyes,any,visible,max,hair,desk,body,shoes,chair,dy,dx);
    }
    static void CheckSwitches() {
        var f=Shot(4,.37,0);
        Match("control",controlSeries,f,Shot(4,.37,0));
        foreach(double pivot in boundaries) {
            var prev=Shot(pivot-.0001,.37,0);
            Match("boundary",ageSeries,prev,Shot(pivot+.0001,.37,0));
        }
        foreach(double age in new[]{4.0,12.0}) {
            Frame prev=Shot(age,.37,0);
            for(int i=1;i<blink.Length;i++){
                var now=Shot(age,.37,blink[i]);
                Match("blink",blinkSeries,prev,now);prev=now;
            }
        }
    }
    static void Run(Assembly a,bool brief) {
        Type lids=a.GetType("DeskLids");
        MethodInfo track=a.GetType("Pet").GetMethod("TrackStroke",Access);
        if(lids!=null&&track!=null&&!brief) {
            livePet=(Window)Activator.CreateInstance(a.GetType("Pet"),new object[]{true});
            trackCall=track;
            lidCall=lids.GetMethod("Blink",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
        }
        var appearances=a.GetType("Wardrobe").GetField("AppearanceIds");
        foreach(int id in appearances==null?new[]{0,1,2,3,4,5}:(int[])appearances.GetValue(null)) {
            outfit=id;
            object art=Activator.CreateInstance(a.GetType("Wardrobe"),new object[]{outfit});
            if(id==23){
                object still=((Array)art.GetType().GetField("Still").GetValue(art)).GetValue(1);
                deskCrop=(Rect)still.GetType().GetField("Source").GetValue(still);
            }
            actor=livePet==null?(FrameworkElement)Activator.CreateInstance(a.GetType("Actor")):
                (FrameworkElement)livePet.GetType().GetField("actor",Access).GetValue(livePet);
            Put("Art",art);Put("Pose","desk");Put("CanTouch",false);
            foreach(int size in new[]{40,100,140,250}) {
                scale=size;z=scale/100.0;Put("Zoom",z);
                w=(int)Math.Ceiling(Math.Max(166.0,148*z));h=(int)Math.Ceiling(220*z+62);
                CheckSwitches();
                if(!brief)Timeline();
                if(livePet!=null)Native();
            }
            csv.Flush();
        }
        controlSeries.Print("fixed-repeat");
        ageSeries.Print("age-boundary");
        blinkSeries.Print("blink");
        if(!brief)AnimationResults();
        if(livePet!=null) {
            nativeBlink.Print("native-blink");nativeRest.Print("native-rest");nativeHover.Print("track-stroke");
            Say("Native 32ms blink, long lid closure, repeated pointer entry/exit, deliberate stroke: "+nativeChecks+" configurations. No HWND or physical pointer involved.");
            if(nativeBlink.nonzero!=0||nativeRest.nonzero!=0||nativeHover.nonzero!=0)
                throw new Exception("native test changed pixels outside eye mask");
        }
        Say("Frames rendered: "+draws+".");
        if(controlSeries.nonzero!=0)throw new Exception("Noisy control");
    }
    static Series breath32=new Series(),breath96=new Series(),edge32=new Series(),edge96=new Series();
    static Series reentry=new Series(),blinkPulse=new Series(),cursor=new Series();
    static Series nativeBlink=new Series(),nativeRest=new Series(),nativeHover=new Series();
    static Window livePet;
    static MethodInfo trackCall,lidCall;
    static int nativeChecks;
    static bool Same(Frame x,Frame y) {
        for(int p=0;p<x.bgra.Length;p++)if(x.bgra[p]!=y.bgra[p])return false;
        return true;
    }
    static void Native(){
        var initial=Shot(4,4,0);
        Frame last=initial;
        int blinkSteps=0,restSteps=0;
        for(int i=1;i<=10;i++){
            double t=i*.032;
            double power=(double)lidCall.Invoke(null,new object[]{t});
            var now=Shot(4+t,4+t,power);
            Match("native-blink",nativeBlink,last,now);
            if(!Same(last,now))blinkSteps++;
            last=now;
        }
        if(!Same(last,initial)||blinkSteps<2)throw new Exception("blink failed to animate or settle");
        last=Shot(18.4,18.4,0);
        for(int i=1;i<=100;i++){
            double t=18.4+i*.032;
            Frame now=Shot(t,t,0);
            Match("native-rest",nativeRest,last,now);
            if(!Same(last,now))restSteps++;
            last=now;
        }
        if(!Same(last,initial)||restSteps<2)throw new Exception("long rest failed to animate or settle");
        var type=livePet.GetType();
        object life=type.GetField("life",Access).GetValue(livePet);
        life.GetType().GetMethod("ClearBubble",Access).Invoke(life,null);
        var words=life.GetType().GetProperty("Bubble",Access);
        type.GetField("nextStroke",Access).SetValue(livePet,0.0);
        var t0=initial.target;
        Point p1=new Point(livePet.Left+t0.X+.27*t0.Width,livePet.Top+t0.Y+.13*t0.Height);
        Point p2=new Point(livePet.Left+t0.X+.65*t0.Width,p1.Y);
        Point outside=new Point(livePet.Left-20,livePet.Top-20);
        double stamp=1;
        // Synthetic points go straight to the production interpreter. No OS input.
        for(int i=0;i<32;i++) {
            Point hit=i%2==0?outside:i%4==1?p1:p2;
            trackCall.Invoke(livePet,new object[]{hit,stamp});stamp+=.064;
            Match("pointer",nativeHover,initial,Shot(4,4,0));
        }
        if((string)words.GetValue(life,null)!="")throw new Exception("passive reentry spoke");
        foreach(var point in new[]{outside,p1,p2,p1}){
            trackCall.Invoke(livePet,new object[]{point,stamp});stamp+=.064;
            Match("stroke",nativeHover,initial,Shot(4,4,0));
        }
        if(string.IsNullOrEmpty((string)words.GetValue(life,null)))throw new Exception("deliberate stroke missed "+outfit+" "+scale);
        if(new System.Windows.Interop.WindowInteropHelper(livePet).Handle!=IntPtr.Zero)throw new Exception("unexpected HWND");
        Say("Native "+outfit+" "+scale+"% changed samples: blink "+blinkSteps+"/10; slow closure "+restSteps+"/100; hover silent, stroke replied.");
        nativeChecks++;
    }
    static StreamWriter motion;
    static double maxCrown32,maxCrown96,maxCrownResidual,maxSeatDelta;
    // Raster-space 50% alpha crossing over multiple crown columns to avoid the
    // quantization of a single topmost pixel at 40%. The window itself stays put.
    static double Crown(Frame f) {
        Rect t=f.target;
        int x0=(int)Math.Ceiling(t.Left+.34*t.Width),x1=(int)Math.Floor(t.Left+.56*t.Width);
        int count=0;double sum=0;
        for(int x=x0;x<=x1;x++){
            int prev=0;
            for(int y=Math.Max(0,(int)t.Top-3);y<t.Top+t.Height*.12;y++){
                int alpha=f.bgra[(y*w+x)*4+3];
                if(alpha>=128) {
                    sum+=y-.5+(128.0-prev)/(alpha-prev);
                    count++;break;
                }
                prev=alpha;
            }
        }
        if(count==0)throw new Exception("crown not located");
        return sum/count;
    }
    static void Breathing(Frame from,Frame to, int cadence,Series series) {
        Match("breath"+cadence,series,from,to);
        double dy=to.target.Top-from.target.Top;
        double hair=Crown(to)-Crown(from);
        double ground=to.target.Bottom-from.target.Bottom;
        if(cadence==32)maxCrown32=Math.Max(maxCrown32,Math.Abs(hair));
        else maxCrown96=Math.Max(maxCrown96,Math.Abs(hair));
        maxCrownResidual=Math.Max(maxCrownResidual,Math.Abs(hair-dy));
        maxSeatDelta=Math.Max(maxSeatDelta,Math.Abs(ground));
        motion.WriteLine("{0},{1},{2},{3:f4},{4:f6},{5:f6},{6:f6},{7:f6}",outfit,scale,cadence,to.time,dy,hair,hair-dy,ground);
    }
    static void Timeline() {
        // Each sample is real WPF output. Blend/time controls only vary public actor fields.
        Frame prev=Shot(1.0,0.0,0),slow=prev;
        for(int i=1;i<=120;i++){
            var now=Shot(1+i*.032,i*.032,0);
            Breathing(prev,now,32,breath32);
            if(i%3==0){Breathing(slow,now,96,breath96);slow=now;}
            prev=now;
        }
        foreach(double pivot in boundaries)foreach(int ms in new[]{32,96}) {
            double low=pivot-ms/2000.0,high=pivot+ms/2000.0;
            Match("edge"+ms,ms==32?edge32:edge96,Shot(low,low,0),Shot(high,high,0));
        }
        // Repeat a nominal 0.20 second blink every 0.32 s. A second pass retriggers
        // before the lid has settled. Compare against the identical phase when open.
        foreach(int period in new[]{10,4}) {
            for(int i=0;i<=period*4;i++){
                double t=.032*i,offset=.032*(i%period)-.04;
                double pulse=offset<0||offset>.2?0:Math.Min(1,1.15*Math.Sin(Math.PI*offset/.2));
                var reference=Shot(2+t,2+t,0);
                var live=Shot(2+t,2+t,pulse);
                Match(period==10?"pulse":"reentry",period==10?blinkPulse:reentry,reference,live);
            }
        }
        // Independent control for look tracking at a stationary desk.
        Frame rest=Shot(4,4,0);
        for(int i=0;i<8;i++) {
            Put("LookX",i%2==0?.55:-.55);Put("LookY",i%3==0?.4:-.4);
            Match("gaze",cursor,rest,Shot(4,4,0));
        }
        Put("LookX",0.0);Put("LookY",0.0);
    }
    static void AnimationResults() {
        breath32.Print("breathing-32ms");breath96.Print("breathing-96ms");
        edge32.Print("live-boundary-32ms");edge96.Print("live-boundary-96ms");
        blinkPulse.Print("pulse-320ms");reentry.Print("reentry-128ms");cursor.Print("cursor-look");
        Say(string.Format("Raster crown delta peaks at 32ms / 96ms = {0:f5} / {1:f5} px, largest geometric residual = {2:f5} px, feet anchor movement = {3:f6} px.",maxCrown32,maxCrown96,maxCrownResidual,maxSeatDelta));
    }
    [STAThread] static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try {
            var file=new FileInfo(args[0]);
            Say(file.Name+" | "+file.Length+" bytes | UTC "+file.LastWriteTimeUtc.ToString("s"));
            Say("Pet scale 40, 100, 140, 250% at 96 DPI. No HWND. Max-channel metric on premultiplied BGRA. Visible means >=12 in at least one channel.");
            using(motion=new StreamWriter("breathing.csv",false,new UTF8Encoding(true)))
            using(csv=new StreamWriter("pairs.csv",false,new UTF8Encoding(true))){
                motion.WriteLine("outfit,scale,period_ms,time,top_step,crown_step,crown_residual,anchor_step");
                csv.WriteLine("outfit,scale,kind,age_a,age_b,time_a,time_b,blink_a,blink_b,union_non_eye,changed_eye,changed_non_eye,visible_non_eye,max_non_eye,hair,desk,body,shoes,chair,head_dy,width_dx");
                Run(Assembly.Load(File.ReadAllBytes(args[0])),args[1]=="brief");
            }
            return 0;
        }catch(Exception e){Say(e.ToString());return 1;}
        finally{File.WriteAllText("report.txt",log.ToString(),Encoding.UTF8);}
    }
}
