using System;
using System.Windows;
using System.Windows.Interop;

// Deterministic input for actual Pet.Tick calls. The pet has an unstarted
// stopwatch, no HWND and no profile. A focus timer keeps real machine idle
// time out of this test and consistently returns both builds to the book.
internal static partial class Probe {
    const double tick=.032;
    static object route;
    static double startX,desktopX,startY=100;
    static void Pulse(double delta=tick){
        Set(pet,"last",-delta);Set(pet,"lastPaint",-99.0);
        Call(pet,"Tick",null,EventArgs.Empty);
        Set(actor,"CanTouch",false);
        actor.InvalidateVisual();Layout();
        if(!pet.IsVisible)Check(new WindowInteropHelper(pet).Handle==IntPtr.Zero,"unexpected test window");
        else Check(pet.Opacity==0,"test window must be invisible");
        Check(Math.Abs(pet.Top-startY)<.01,"unexpected vertical motion: "+pet.Top+" at "+pet.Left+" ("+Activity()+")");
        desktopX=Math.Round(pet.Left-startX);
    }
    static void Prepare(int look,bool left){
        if(pet==null)Init();
        Set(pet,"phase",0.0);Set(pet,"blinkAt",2.4);
        Set(pet,"random",new Random(338));
        Call(pet,"Outfit",look);
        Call(life,"Focus",15);
        Call(life,"Act","desk");
        Set(actor,"Pose","desk");Set(actor,"Age",1.0);Set(actor,"Transition",-1);
        startX=pet.IsVisible?(left?412:112):(left?410:110);
        startY=pet.IsVisible?104:100;
        if(pet.IsVisible&&!Has(pet,"trail")){
            // Set the monitor and saved drop position as a real release does.
            // A raw Left/Top alone leaves the previous fractional anchor intact.
            Call(pet,"DragTo",new Point(startX,startY),new Point(startX+pet.Width/2,startY+pet.Height/2),true);
        }else{pet.Left=startX;pet.Top=startY;}
        if(!Has(pet,"trail")){
            Call(pet,"CancelReaction");
            Pulse(0);
            return;
        }
        Set(pet,"homeCenter",pet.Left+pet.Width/2);
        Set(pet,"trail",null);
        Pulse(0);
        double lo=110+pet.Width/2;
        route=Make("Trail",startX+pet.Width/2,lo,lo+300,25,16.0,1.0,new Random(1));
        Check(Read<bool>(route,"Leftward")==left,"direction");
    }
    static void Depart(){
        Call(life,"Act","walk");
        Set(life,"actionLeft",16.0);
        Pulse(0);
        Set(pet,"trail",route);
        Set(actor,"Leftward",Read<bool>(route,"Leftward"));
        Check(Read<string>(actor,"Pose")=="walk","no walk");
    }
    static string Activity(){
        string pose=Read<string>(actor,"Pose");
        if(Read<int>(actor,"Transition")>=0)return Read<bool>(actor,"Rising")?"rise":"seat";
        if(pose!="walk")return pose;
        if(Has(actor,"Landing")&&Read<object>(actor,"Landing")!=null)return "close";
        if(Read<string>(actor,"Rest")!=null)return "pause";
        if(Read<double>(actor,"Turn")>=0)return Read<double>(actor,"Turn")>.5?"out":"turn";
        return "walk";
    }
    static double TextTop(){
        return message.TransformToAncestor(root).Transform(new Point(0,0)).Y;
    }
    // Replay one of the natural endings. A fixed seed selects the floor
    // outcome inside the real Life.SettleWalk. Only on the very last
    // FollowTrail call do we take the focus guard down. A real focus timer
    // intentionally directs all automatic landings to reading instead.
    static void FloorRoute(int look,bool left,Action<int> sample){
        Prepare(look,left);
        // Trial 04+: exercise the same floor panels directly, without a route.
        if(!Has(pet,"trail")){
            // Keep the real pointer out of gaze range in offscreen frame comparisons.
            if(!pet.IsVisible)pet.Top=startY=SystemParameters.VirtualScreenTop-pet.Height-200;
            Call(pet,"Do","stand");
            for(int i=0;i<25;i++)Pulse();
            Set(actor,"FaceRight",!left);
            for(int i=0;i<171;i++){
                if(i==65)Call(life,"Reply","安心一点了吗？我还在。");
                if(i==70)Call(life,"Act","knees");
                if(i==120)Call(life,"Act","stand");
                Pulse();
                Check(Math.Abs(pet.Left-startX)<.01,"movement during posture change");
                sample(i);
            }
            Check(Activity()=="stand","did not stand up");
            return;
        }
        Depart();
        if(!baseline)for(int i=0;i<13;i++)Pulse();
        int seed=0;
        while(new Random(seed).Next(10)<8)seed++;
        bool arrived=false;
        for(int i=29;i<561;i++){
            if(i==402)Call(life,"Reply","安心一点了吗？我还在。");
            if(i==510){
                Check(arrived&&Activity()=="knees","missed floor landing");
                Call(life,"Act","walk");Pulse(0);
                double center=pet.Left+pet.Width*.5;
                route=Make("Trail",center,center-(left?300:0),center+(left?0:300),25,16.0,1.0,new Random(1));
                Set(pet,"trail",route);
                Set(actor,"Leftward",left);
            }else if(!arrived&&Read<double>(route,"time")+tick>=Read<double>(route,"Duration")){
                var focus=life.GetType().GetProperty("FocusLeft",flags);
                double remaining=(double)focus.GetValue(life,null);
                focus.SetValue(life,0.0,null);
                Set(life,"rng",new Random(seed));
                Call(pet,"FollowTrail",tick);
                focus.SetValue(life,remaining,null);
                Check(Read<string>(life,"Pose")=="knees"&&Read<bool>(route,"Complete"),"floor choice");
                arrived=true;
                Pulse(0);
            }else Pulse();
            if(i>=390)sample(i-390);
        }
        Check(Activity()=="walk","did not get back up");
    }
}
