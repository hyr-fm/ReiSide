using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

// Exercise real WPF presentation sources. The window never activates and
// stays fully transparent. No user desktop pixels or preferences are read.
internal static partial class Probe {
    static int samples,speaking,travel;
    static double largestY,largestOffset;
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int GetWindowLong(IntPtr window,int index);
    static bool ClickThrough(){
        return (GetWindowLong(new WindowInteropHelper(pet).Handle,-20)&0x20)!=0;
    }
    static Forms.ToolStripMenuItem MenuItem(string label){
        foreach(Forms.ToolStripItem item in Read<Forms.ContextMenuStrip>(pet,"popup").Items)
            if(item.Text!=null&&item.Text.StartsWith(label))return (Forms.ToolStripMenuItem)item;
        throw new InvalidOperationException("missing menu item "+label);
    }
    static void AwaitPose(string pose){
        for(double t=0;t<2;t+=tick){
            Pulse();
            if(Activity()==pose)return;
        }
        throw new InvalidOperationException("did not reach "+pose+"; showing "+Activity()+" "+message.Text);
    }
    static string WatchCaption(){
        Check(bubble.IsVisible&&message.Text.Length>0&&message.Text.Length<=16,"missing or long watch response");
        CheckTextBounds();
        return message.Text;
    }
    static void CheckTextBounds(){
        var host=Read<Window>(pet,"speechHost");
        host.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));host.UpdateLayout();
        var clip=VisualTreeHelper.GetClip(message);
        Check(clip==null&&message.ActualHeight+.01>=message.DesiredSize.Height&&message.ActualWidth+.01>=message.DesiredSize.Width,
            "clipped caption "+message.Text+" desired "+message.DesiredSize+" actual "+message.RenderSize+" host "+host.RenderSize);
    }
    static void CheckTapCaptions(){
        int count=0;
        foreach(var group in TapLines().Values)foreach(string text in group){
            Call(pet,"DisplaySpeech",text);
            Check(message.Text==text&&bubble.IsVisible,"missing caption "+text);
            CheckTextBounds();
            Check(message.ActualHeight<message.FontSize*2,"tap caption wrapped "+text);
            count++;
        }
        Call(pet,"DisplaySpeech","");
        Console.WriteLine("Native captions {0}, all complete on screen",count);
    }
    // No forced redraw here. An idle watch pose uses the desktop's slower
    // paint cadence, and each release needs to wake up its actual text HWND.
    static void CheckWatchBurst(){
        Prepare(0,false);Call(life,"Focus",0);
        Call(pet,"Do","stand");
        Video(life,"Playing",1);AwaitPose("knees");
        int opened=Read<int>(pet,"openCount");
        var target=Read<Rect>(actor,"Target");
        var hit=new Point(target.Left+target.Width*.5,target.Top+target.Height*.45);
        foreach(bool pause in new[]{false,true}){
            if(pause)Video(life,"Paused",2);
            for(int i=0;i<40;i++)Pulse();
            string prior=message.Text;
            int shown=0;
            for(int f=0;f<96;f++){
                if(f<64&&f%4==0){
                    Call(pet,"BeginPress",hit);
                    Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
                    Check((message.Text==prior)==(f<8)&&message.Text==Read<string>(life,"Bubble"),"first two clicks should leave the watch caption alone");
                }
                Set(pet,"last",-tick);
                Call(pet,"Tick",null,EventArgs.Empty);
                Check(Activity()=="knees"&&Read<int>(pet,"openCount")==opened,"native burst changed pose or opened chat");
                if(message.Text==prior)continue;
                Check(bubble.IsVisible&&message.Text==Read<string>(life,"Bubble")&&!message.Text.Contains("。"),"native burst stale text");
                CheckTextBounds();
                prior=message.Text;shown++;
            }
            Call(pet,"Service",.30,false);
            Check(shown==14&&Read<int>(pet,"openCount")==opened,"native burst missed captions or opened chat "+shown);
        }
        Video(life,"Ended",3);AwaitPose("stand");
        Console.WriteLine("Native watch burst | 16 taps each while playing and paused, 14 lines each, no reply before the third");
    }
    static void TogglePass(bool expected){
        Call(pet,"PopulateTray");
        var menu=Read<Forms.ContextMenuStrip>(pet,"trayPopup");
        var pass=(Forms.ToolStripMenuItem)menu.Items["pass"];
        Check(pass.Enabled&&pass.Checked!=expected&&ClickThrough()!=expected,"tray out of sync before toggle");
        pass.PerformClick();
        Check(ClickThrough()==expected&&Read<bool>(pet,"PassThrough")==expected&&
            Read<Dictionary<string,string>>(pet,"cfg")["pass"]==(expected?"1":"0"),"toggle did not immediately apply");
    }
    static void CheckWatchMenu(){
        Call(pet,"MakeTray");
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        foreach(string saved in new[]{"0","1"}){
            cfg["pass"]=saved;
            string prior=saved=="0"?"read":"stand";
            Call(life,"Act",prior);
            AwaitPose(prior);
            Check(ClickThrough()==(saved=="1"),"initial pass setting");
            Call(pet,"Tap",false);
            Check(message.Text==Read<string>(life,"Bubble")&&message.Text!="","no immediate pre-watch line");
            Call(pet,"Populate");MenuItem("陪我看会儿").PerformClick();
            string started=Read<string>(life,"Bubble");
            Check(ClickThrough()==(saved=="1"),"watch changed first frame");
            AwaitPose("knees");
            Check(WatchCaption()==started&&cfg["pass"]==saved,"previous caption or changed preference");
            Call(pet,"Populate");
            Call(pet,"PopulateTray");
            var trayMenu=Read<Forms.ContextMenuStrip>(pet,"trayPopup");
            var pass=(Forms.ToolStripMenuItem)trayMenu.Items["pass"];
            Check(pass.Checked==(saved=="1")&&pass.Enabled&&trayMenu.Items["watch"].Enabled,"watch menu state");
            bool changed=saved=="0";
            TogglePass(changed);
            double x=pet.Left;
            Set(pet,"hidden",true);Call(pet,"VisibilityCheck");
            Set(pet,"hidden",false);Call(pet,"VisibilityCheck");
            Pulse(7200);
            Check(ClickThrough()==changed&&pet.Left==x&&Activity()=="knees"&&!bubble.IsVisible,"watch after re-show or two hours");
            var cards=Read<Window>(pet,"reminders");
            Check(cards.IsVisible&&cards.Width<120&&(GetWindowLong(new WindowInteropHelper(cards).Handle,-20)&0x20)!=0,"markers block player");
            Call(pet,"Populate");MenuItem("结束陪看").PerformClick();AwaitPose(prior);
            Check(WatchCaption()!=started&&ClickThrough()==changed,"exit lost the user's choice");
            Check(cards.IsVisible&&cards.Width>=240&&(GetWindowLong(new WindowInteropHelper(cards).Handle,-20)&0x20)==0,"cards inaccessible on exit");
            Pulse(6);AwaitPose("offer");
            Pulse(7);AwaitPose("stretch");
            Call(Read<object>(life,"WaterReminder"),"Complete");
            Call(Read<object>(life,"RestReminder"),"Complete");
            AwaitPose(prior);
            Check(!cards.IsVisible,"dismissed cards still visible");
        }
        Console.WriteLine("Manual watch | preserved both preferences, toggled both ways, retained after re-show and exit");
        cfg["pass"]="0";Call(life,"Act","read");AwaitPose("read");
        Video(life,"Playing",1);AwaitPose("knees");
        Check(!ClickThrough()&&!bubble.IsVisible,"automatic watch forced click-through");
        TogglePass(true);
        Video(life,"Paused",2);AwaitPose("knees");Call(pet,"Populate");
        Check(ClickThrough()&&MenuItem("结束陪看").Text.Contains("暂停")&&!bubble.IsVisible,"pause UI");
        Video(life,"Playing",3);AwaitPose("knees");
        Check(ClickThrough()&&!bubble.IsVisible,"resume UI");
        Video(life,"Paused",4);TogglePass(false);
        Call(pet,"Populate");MenuItem("结束陪看").PerformClick();
        Video(life,"Playing",5);AwaitPose("read");
        Check(!ClickThrough()&&WatchCaption()!="","explicit exit lost on resume");
        Video(life,"Next",5.5);AwaitPose("knees");
        Call(pet,"PopulateTray");
        var switched=Read<Forms.ContextMenuStrip>(pet,"trayPopup").Items["watch"];
        Check(switched!=null&&switched.Text.Contains("结束陪看")&&!ClickThrough(),"next video did not restore tray action");
        switched.PerformClick();Video(life,"Playing",5.75);AwaitPose("read");
        Check(!Read<bool>(life,"WatchSession"),"tray dismissal did not stick");
        Video(life,"Ended",6);Video(life,"Playing",7);AwaitPose("knees");
        Check(!ClickThrough(),"new player forced click-through");
        Video(life,"Ended",8);AwaitPose("read");Call(pet,"Populate");
        Check(!ClickThrough()&&!bubble.IsVisible&&MenuItem("陪我看会儿").Enabled,"end UI or manual fallback");
        Console.WriteLine("Automatic watch | retained tray choice on pause, resume, dismissal, new player and end");
    }
    static void Display(IntPtr window,int state){
        var data=Marshal.AllocHGlobal(24);
        try{
            Marshal.StructureToPtr(new Guid("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5"),data,false);
            Marshal.WriteInt32(data,16,4);Marshal.WriteInt32(data,20,state);
            SendMessage(window,0x218,(IntPtr)0x8013,data);
        }finally{Marshal.FreeHGlobal(data);}
    }
    static void CheckSessionMessages(){
        // Send notifications only to this transparent test HWND. Never lock
        // the workstation, change monitor power or broadcast to other apps.
        IntPtr window=new WindowInteropHelper(pet).Handle;
        bool replay=false;
        Action<bool?,bool?> change=(locked,on)=>{if(replay)Call(pet,"SessionChanged",locked,on);};
        using((IDisposable)Make("DesktopSession",pet,change)){
            replay=true;
            Call(life,"Focus",0);Call(life,"Act","read");Pulse();
            Call(pet,"BeginPress",new Point(70,155));
            var start=Read<Point>(pet,"initial");
            SendMessage(window,0x2B1,(IntPtr)7,IntPtr.Zero);
            Call(pet,"UpdatePress",start,false);
            Check(!Read<bool>(pet,"pressed"),"lock kept the press alive");
            Display(window,1);
            Call(life,"Tap",false);Pulse();
            Check(!bubble.IsVisible&&Read<string>(life,"Bubble")=="","lock allowed a touch");
            Display(window,0);
            SendMessage(window,0x2B1,(IntPtr)8,IntPtr.Zero);
            Call(life,"Tap",false);Pulse();
            Check(Read<string>(life,"Bubble")=="","unlock bypassed display power");
            Set(pet,"last",-7200.0);Set(pet,"lastPaint",-99.0);
            Display(window,2); // dimmed, after a long gap without timer ticks
            Call(pet,"Tick",null,EventArgs.Empty);
            Check(!bubble.IsVisible&&Read<string>(life,"Pose")=="read","replayed a stale tap or a paused interval");
            Call(life,"Tap",false);Pulse();
            Check(bubble.IsVisible&&message.Text!="","dimmed display blocked a touch");
            int opens=Read<int>(pet,"openCount");
            for(int i=0;i<2;i++){
                Call(pet,"BeginPress",new Point(70,155));
                Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
            }
            SendMessage(window,0x2B1,(IntPtr)7,IntPtr.Zero);
            SendMessage(window,0x2B1,(IntPtr)8,IntPtr.Zero);
            Call(pet,"Service",.30,false);
            Check(Read<int>(pet,"openCount")==opens,"unlock reopened a pending shortcut");
            replay=false;
        }
        Console.WriteLine("Session and display messages on test HWND | unfinished press and pending shortcut cancelled, suspended time excluded, input restored");
    }
    static void DragBoundary(){
        Prepare(0,false);
        int cases=0,chats=Read<int>(pet,"openCount");
        double dpi=VisualTreeHelper.GetDpi(pet).DpiScaleX;
        int limit=(int)Math.Ceiling(5*dpi-1e-6); // 5 logical pixels
        // A fractional requested Left can put the actual HWND on either side of
        // that coordinate. Replay a release from a physical pixel on the head.
        foreach(var screen in Forms.Screen.AllScreens){
            var area=screen.WorkingArea;
            foreach(double fraction in new[]{-.4,-.2,0,.2,.4,.5})
            foreach(int sign in new[]{-1,1})
            foreach(int distance in new[]{0,1,2,limit-1,limit,limit+1,limit+20}){
                pet.Left=(area.Left+area.Width*.3+fraction)/dpi;
                pet.Top=(area.Top+area.Height*.2)/dpi;
                pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                var r=Read<Rect>(actor,"Target");
                Point p=actor.PointToScreen(new Point(r.Left+r.Width*.5,r.Top+r.Height*.08));
                p=new Point(Math.Round(p.X),Math.Round(p.Y));
                double left=root.PointToScreen(new Point()).X;
                Call(life,"ClearBubble");Call(pet,"ResetTouches");
                Call(pet,"BeginPress",actor.PointFromScreen(p));
                Call(pet,"UpdatePress",new Point((p.X+sign*distance)/dpi,p.Y/dpi),false);
                Call(pet,"Service",1.0,false);
                double dx=root.PointToScreen(new Point()).X-left;
                bool tap=distance<limit;
                Check(Math.Abs(dx-(tap?0:sign*distance))<.01,"native drop moved "+dx+" for "+sign*distance+" px");
                Check((Read<string>(life,"Bubble")!="")==tap&&Read<int>(pet,"openCount")==chats,"native tap/drag mismatch");
                cases++;
            }
        }
        Console.WriteLine("Native releases {0}, threshold {1} device pixels, exact positions",cases,limit);
    }
    // Replay the signed client coordinates passed to the native hook. No
    // physical pointer moves and no input is sent to another window.
    static void PointerMessage(int message,int x,int y){
        IntPtr packed=new IntPtr((x&65535)|(y<<16));
        Call(pet,"ReadPointer",new WindowInteropHelper(pet).Handle,message,IntPtr.Zero,packed,false);
    }
    static void NativeTap(int down,int x,int y,int replies=0){
        string prior=message.Text;
        int version=Read<int>(life,"BubbleVersion");
        PointerMessage(down,x,y);
        Call(pet,"BeginPress",Read<Point?>(pet,"downHit").Value);Set(pet,"downHit",null);
        Check(Read<int>(life,"BubbleVersion")==version+(replies==2?1:0),"wrong pending single on native down");
        PointerMessage(0x202,x,y);
        Call(pet,"UpdatePress",Read<Point?>(pet,"release").Value,false);Set(pet,"release",null);
        Check((replies==0?message.Text==prior:message.Text!=""&&message.Text==Read<string>(life,"Bubble"))&&
            Read<int>(life,"BubbleVersion")==version+replies,"unexpected native reply count");
    }
    static void NativePairs(){
        Prepare(0,false);Call(pet,"Do","desk");
        for(int i=0;i<26;i++)Pulse();
        var transform=PresentationSource.FromVisual(actor).CompositionTarget.TransformToDevice;
        var bounds=Read<Rect>(actor,"Target");
        var pt=transform.Transform(new Point(bounds.Left+bounds.Width*.5,bounds.Top+bounds.Height*.45));
        int x=(int)Math.Round(pt.X),y=(int)Math.Round(pt.Y);
        int chats=Read<int>(pet,"openCount"),version=Read<int>(life,"BubbleVersion");
        string previous=message.Text;
        for(int i=0;i<34;i++){
            if(i==32){
                Call(pet,"Service",.30,false);
                Check(Read<int>(pet,"openCount")==chats&&message.Text==previous,"native burst opened chat");
            }
            // WM_LBUTTONDOWN and WM_LBUTTONDBLCLK deliver distinct down messages.
            // Send them only through our own hook, without a timer tick between.
            NativeTap(i%2==0?0x201:0x203,x,y,i>=2&&i<32?1:0);
            previous=message.Text;
        }
        CheckTextBounds();
        Call(pet,"Service",.279,false);
        Check(Read<int>(pet,"openCount")==chats,"native pair opened prematurely");
        Call(pet,"Service",.30,false);
        for(int i=0;i<76;i++)Pulse();
        Check(Read<int>(pet,"openCount")==chats+1&&message.Text==previous&&Read<int>(life,"BubbleVersion")==version+30,
            "native shortcut replayed a caption or failed to open once");
        Console.WriteLine("Native burst: 32 clicks, 30 replies, 0 chats. Separate double: 0 replies, 1 chat");
        var size=Forms.SystemInformation.DoubleClickSize;
        foreach(bool inside in new[]{false,true}){
            int dx=inside?Math.Min(1,size.Width/2):size.Width/2+1;
            NativeTap(0x201,x,y);NativeTap(0x201,x+dx,y,inside?0:2);
            Call(pet,"Service",.30,false);
            Check(Read<int>(pet,"openCount")==chats+(inside?2:1),"wrong physical double-click area");
        }
        Console.WriteLine("Native double-click tolerance: {0} x {1} device pixels, inside/outside OK",size.Width,size.Height);
    }
    static void FastDrags(){
        Prepare(0,false);Call(life,"ClearBubble");
        int calls=0,cases=0,chats=Read<int>(pet,"openCount");
        double bond=Read<double>(life,"Affection");
        var record=Read<Action<string>>(life,"Record");
        Set(life,"Record",new Action<string>(e=>calls++));
        try{
            var toPixels=PresentationSource.FromVisual(actor).CompositionTarget.TransformToDevice;
            int limit=(int)Math.Ceiling(5*toPixels.M11-1e-6);
            var head=Read<Rect>(actor,"Target");
            Point hit=toPixels.Transform(new Point(head.Left+head.Width*.5,head.Top+head.Height*.08));
            int x=(int)Math.Round(hit.X),y=(int)Math.Round(hit.Y);
            foreach(int button in new[]{0x201,0x203})
            foreach(bool hold in new[]{false,true})
            foreach(bool back in new[]{false,true})
            foreach(bool vertical in new[]{false,true})
            foreach(int distance in new[]{-limit,limit,-Math.Max(x,y)-16,30}){
                pet.Left=450;pet.Top=400;
                pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                PointerMessage(button,x,y);
                Point start=Read<Point?>(pet,"downHit").Value;
                Check((toPixels.Transform(start)-new Point(x,y)).Length<.001,"lost original down");
                Call(pet,"BeginPress",start);Set(pet,"downHit",null);
                if(hold)Call(pet,"Service",1.0,true);
                int dx=vertical?0:distance,dy=vertical?distance:0;
                if(back){
                    PointerMessage(0x200,x+dx,y+dy);
                    Check(Read<bool>(pet,"drag"),"missed transient movement");
                    dx=dy=0;
                }
                PointerMessage(0x202,x+dx,y+dy);
                Point end=Read<Point?>(pet,"release").Value;
                Check((toPixels.Transform(end-Read<Point>(pet,"initial"))-new Vector(dx,dy)).Length<.001,
                      "wrong release coordinates");
                Call(pet,"UpdatePress",end,false);Call(pet,"Service",5.0,true);
                Check(!Read<bool>(pet,"pressed")&&!Read<bool>(pet,"drag")&&calls==0&&
                    Read<int>(pet,"openCount")==chats&&Read<string>(life,"Bubble")==""&&
                    Read<double>(life,"Affection")==bond,"raw drag caused a reply, record or chat");
                cases++;
            }
        }finally{Set(life,"Record",record);Set(pet,"release",null);}
        Console.WriteLine("Raw pointer drags {0}, including hold, double-down, negative coordinates and out-and-back",cases);
    }
    static void Run(){
        Init();
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        cfg["top"]="0";cfg["pass"]="1";cfg["full"]="0";
        // Prepare starts at (112,104) on the primary display. Restore there
        // explicitly so the live pointer cannot pick a different home monitor.
        cfg["dock"]="0";cfg["x"]=(112+pet.Width/2).ToString();cfg["y"]=(104+pet.Height).ToString();
        pet.Opacity=0;pet.Topmost=false;
        pet.Loaded+=delegate{
            Read<DispatcherTimer>(pet,"clock").Stop();
            Read<Stopwatch>(pet,"elapsed").Reset();
        };
        try{
            pet.Show();pet.UpdateLayout();
            pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            Check(pet.IsLoaded&&new WindowInteropHelper(pet).Handle!=IntPtr.Zero&&pet.Opacity==0,"no native window");
            Check(!Read<Stopwatch>(pet,"elapsed").IsRunning,"test runner took over timer");
            var dpi=VisualTreeHelper.GetDpi(pet);Console.WriteLine("Native WPF sources. Device pixels per DIP "+dpi.DpiScaleX);
            using(var log=new StreamWriter("desktop.csv")){
                log.WriteLine("look,left,frame,windowX,windowY,textX,textY,speech");
                foreach(int id in Appearances())foreach(bool left in new[]{false,true}){
                    Prepare(id,left);Call(pet,"Do","read");
                    double maxY=-1e6,minY=1e6,lo=1e6,hi=-1e6,x0=0;
                    bool saw=false;
                    for(int i=0;i<504;i++){
                        if(i==55)Call(life,"Reply","安心一点了吗？我还在。");
                        Pulse();pet.UpdateLayout();
                        if(i%20==0)pet.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
                        var origin=root.PointToScreen(new Point());
                        bool visible=bubble.IsVisible;
                        Point pt=visible?message.PointToScreen(new Point()):new Point(-1,-1);
                        log.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7}",id,left?1:0,i,origin.X,origin.Y,pt.X,pt.Y,visible?1:0);samples++;
                        if(!visible)continue;
                        double rel=pt.X-origin.X;
                        if(!saw){saw=true;x0=rel;}
                        largestOffset=Math.Max(largestOffset,Math.Abs(rel-x0));
                        maxY=Math.Max(maxY,pt.Y);minY=Math.Min(minY,pt.Y);speaking++;
                        lo=Math.Min(lo,pt.X);hi=Math.Max(hi,pt.X);
                    }
                    Check(saw&&hi-lo<.01&&Math.Abs(pet.Left-startX)<.01,"position drift");
                    Check(Activity()=="read","unexpected pose");
                    travel++;largestY=Math.Max(largestY,maxY-minY);
                    if(!baseline)Check(maxY-minY<.001&&largestOffset<.001,"native caption drift");
                }
            }
            Console.WriteLine("Stationary poses {0}, ticks {1}, speech ticks {2}, largest Y span {3:F4}, horizontal attachment error {4:F4} device pixels",travel,samples,speaking,largestY,largestOffset);
            if(!baseline){CheckSessionMessages();CheckWatchMenu();CheckTapCaptions();CheckWatchBurst();}
            if(!baseline){DragBoundary();FastDrags();NativePairs();}
        }finally{pet.Close();}
    }
}
