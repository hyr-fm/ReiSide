using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Route real down/up pairs to opaque pixels of the currently painted frame.
// No global cursor, active profile, wall-clock sleeps or window activation.
internal static partial class Probe
{
    static int presses,streams;
    static RenderTargetBitmap bmp;
    static byte[] data;
    static Point SelectPixel(double height)
    {
        int w=(int)Math.Ceiling(pet.Width),h=(int)Math.Ceiling(pet.Height);
        if(bmp==null||bmp.PixelWidth!=w||bmp.PixelHeight!=h){
            bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            data=new byte[w*h*4];
        }else bmp.Clear();
        bmp.Render(actor);
        bmp.CopyPixels(data,w*4,0);
        var bounds=Read<Rect>(actor,"Target");
        int mid=(int)(bounds.Left+bounds.Width*.5),y=(int)(bounds.Top+bounds.Height*height);
        for(int dy=0;dy<bounds.Height*.10;dy++)
            foreach(int row in new[]{y+dy,y-dy})
                for(int dx=0;dx<=bounds.Width*.5;dx++)
                    foreach(int x in new[]{mid-dx,mid+dx})
                        if(x>=0&&x<bmp.PixelWidth&&row>=0&&row<bmp.PixelHeight&&
                            data[(row*bmp.PixelWidth+x)*4+3]>110)return new Point(x+.5,row+.5);
        throw new Exception("Missing visible point "+Activity()+" "+height);
    }
    static int releases,instant,reserved;
    static void ClickAt(double height){
        Release(SelectPixel(height));
        presses++;
    }
    static string RemainingLines(){
        var queues=Read<Dictionary<string,Queue<string>>>(life,"tapRounds");
        var snapshot=new List<string>();
        foreach(var group in queues)snapshot.Add(group.Key+"="+string.Join("|",group.Value));
        return string.Join("\n",snapshot);
    }
    // The test pet has no running stopwatch. Advance it only for an isolated
    // single. In a burst inspect the state immediately on each release.
    enum Expect { Single, Pending, Immediate, Move }
    static void Release(Point hit,Expect expect=Expect.Single){
        int before=Read<int>(life,"BubbleVersion");
        string old=message.Text;
        bool pending=expect==Expect.Pending;
        string remaining=pending?RemainingLines():null;
        int reaction=Read<int>(pet,"reactionVersion");
        double bond=Read<double>(life,"Affection");
        Call(pet,"BeginPress",hit);
        Check(Read<int>(life,"BubbleVersion")==before&&message.Text==old,"caption on down");
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
        if(pending){
            Check(message.Text==old&&Read<int>(life,"BubbleVersion")==before&&
                Read<int>(pet,"reactionVersion")==reaction&&Read<double>(life,"Affection")==bond&&
                RemainingLines()==remaining,"unconfirmed click consumed a reply or started feedback");
            reserved++;
            return;
        }
        if(expect==Expect.Single&&!baseline){
            Check(Read<int>(life,"BubbleVersion")==before,"premature single");
            Call(pet,"Service",.201,false);
        }
        if(expect==Expect.Move){
            Point start=Read<Point>(pet,"initial");
            double dpi=Read<double>(pet,"pointerDpi");
            Call(pet,"ClickMotion",new Point(start.X*dpi+64,start.Y*dpi));
        }
        releases++;
        bool changed=message.Text!=""&&message.Text!=old&&message.Text==Read<string>(life,"Bubble")&&
            Read<int>(life,"BubbleVersion")==before+1&&bubble.Visibility==Visibility.Visible;
        if(changed)instant++;
        if(!baseline)Check(changed,"missing "+expect+" reply: "+Activity()+" "+message.Text);
        else if(!changed)Call(pet,"Service",1.0,true);
        if(expect==Expect.Single&&!baseline)Call(pet,"Service",.30,false);
    }
    static void Stream(int look,string pose,bool head){
        Prepare(look,false);
        Call(pet,"Do",pose);
        for(int i=0;i<26;i++)Pulse();
        int replies=Read<int>(life,"BubbleVersion"),entered=0,wrong=0,lastBusy=0;
        var seen=new HashSet<string>();
        string active=null,prior="";
        int changed=0;
        for(int i=0;i<19*16;i++){
            if(i%19==0)ClickAt(head?.1:(i/19)%2==0?.44:.85);
            Pulse();
            if(i%19==0){
                string line=message.Text;
                if(!string.IsNullOrEmpty(line)&&line!=prior)changed++;
                if(!baseline)Check(line!=""&&line==Read<string>(life,"Bubble")&&line!=prior&&!line.Contains("。")&&bubble.Visibility==Visibility.Visible,"stale visible reply "+pose+" "+i+" "+line);
                prior=line;
            }
            string next=Read<string>(pet,"reactionPose");
            if(next!=null){
                if(active!=next)entered++;
                if(next=="tilt")wrong++;
                lastBusy=i;seen.Add(next);
            }
            active=next;
        }
        for(int i=0;i<80;i++)Pulse();
        replies=Read<int>(life,"BubbleVersion")-replies;
        Console.WriteLine("{0} {1} {2}: {3} scenes, {4} replies, last busy {5:F2}s, poses [{6}], {7} visible changes",
            look,pose,head?"head":"torso/legs",entered,replies,lastBusy*tick,string.Join(",",seen),changed);
        if(!baseline){
            Check(entered<=1&&wrong==0&&lastBusy<70,"clicks restarted or extended a scene");
            Check(replies==16&&changed==16,"each click needs its own rendered line");
            Check(Activity()==pose&&active==null&&!Read<bool>(pet,"pressed"),"did not settle");
            Check(Read<double>(actor,"HeartUntil")==0,"stale hearts");
        }
        streams++;
    }
    static int rapidStreams,watchSwitches;
    // Alternate distant visible points and check that temporary activities
    // finish naturally, even while the captions keep changing.
    static void Rapid(int id,string pose){
        Prepare(id,false);
        Call(pet,"Do","desk");
        Call(pet,"Do",pose);
        for(int f=0;f<26;f++)Pulse();
        int opened=Read<int>(pet,"openCount"),scenes=0;
        bool busy=false;
        int visible=0;
        string previous=message.Text;
        for(int i=0;i<80;i++){
            Release(SelectPixel(i%2==0?.12:.84),i==0?Expect.Move:Expect.Immediate);presses++;
            for(int f=0;f<4;f++){
                Pulse();
                if(message.Text!=previous){
                    Check(message.Text!=""&&!message.Text.Contains("。"),"blank or punctuated fast tap");
                    previous=message.Text;visible++;
                }
                string scene=Read<string>(pet,"reactionPose");
                if(scene!=null&&!busy)scenes++;
                if(scene!=null)Check(i<18&&scene!="tilt","rapid tap restarted "+pose);
                busy=scene!=null;
            }
        }
        for(int f=0;f<80;f++){
            Pulse();
            Check(Read<string>(pet,"reactionPose")==null,"delayed replay "+pose);
        }
        Check(visible==80,"lost fast captions "+pose+": "+visible+"/80");
        string expected=pose=="drink"||pose=="eat"?"desk":pose;
        Check(scenes==(pose=="stand"||pose=="read"||pose=="drink"?1:0),"scene count "+pose+" "+scenes);
        Check(Read<int>(pet,"openCount")==opened,"spurious chat");
        Check(Activity()==expected&&Read<string>(life,"Pose")==expected,"temporary action stuck "+pose);
        rapidStreams++;
    }
    static void PressDuration(int id){
        Prepare(id,false);
        Call(pet,"Do","stand");
        for(int f=0;f<26;f++)Pulse();
        Release(SelectPixel(.12),Expect.Move);presses++;Pulse();
        Check(Activity()=="aside","start timed presses");
        // Three of every four frames land with the button held. The body is
        // frozen for dragging, but a series of clicks must not borrow that time.
        for(int i=0;i<18;i++){
            Call(pet,"BeginPress",SelectPixel(i%2==0?.49:.87));
            Set(pet,"pressedFrames",3*tick);
            Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);presses++;
            Pulse();
            if(i==13)Check(Activity()=="aside","gesture finished too early");
            if(i>=15)Check(Activity()=="stand","held frames prolonged the gesture");
        }
        Pulse();
        Check(Read<string>(pet,"reactionPose")==null&&Activity()=="stand","late click replay");
        Call(pet,"Do","desk");
        for(int f=0;f<26;f++)Pulse();
        Release(SelectPixel(.3),Expect.Move);presses++;Pulse();
        Check(Read<string>(pet,"eyePose")=="desk","start timed blink");
        for(int i=0;i<8;i++){
            Call(pet,"BeginPress",SelectPixel(i%2==0?.40:.79));
            Set(pet,"pressedFrames",3*tick);
            Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);presses++;
            Pulse();
        }
        Pulse();
        Check(Read<string>(pet,"eyePose")==null&&Activity()=="desk","press delayed eye reopening");
    }
    // The same hold must work after dismissal, yield to a new item and
    // stay seated during pause. Exercise the real release and paint paths.
    static void HoldAcrossVideos(int id){
        Init();Prepare(id,false);
        Call(life,"Focus",0);Call(pet,"Do","stand");
        Video(life,"Playing",1);
        Frames(31);
        Call(life,"SetWatching",false);
        Video(life,"Paused",2);Video(life,"Playing",3);
        Frames(31);
        Check(Activity()=="stand","same video undid dismissal");
        Action<string> hold=expected=>{
            Call(pet,"BeginPress",SelectPixel(.45));
            Set(pet,"pressTime",-.60);
            Call(pet,"UpdatePress",Read<Point>(pet,"initial")+new Vector(3,0),false);
            Frames(16);
            Check(Activity()==expected,"hold across videos "+id+" expected "+expected+" got "+Activity());
        };
        hold("hand");
        Video(life,"Next",4);
        Frames(31);
        Check(Activity()=="knees"&&Read<double>(actor,"HeartUntil")==0,"stale hand on next video");
        Video(life,"Paused",5);
        hold("knees");
        Video(life,"Ended",6);
        Frames(31);
        hold("hand");
        pet.Close();
        frozen.Close();
    }
    static void WatchSwitch(int id,bool manual){
        Init();Prepare(id,false);
        Call(life,"Focus",0);Call(pet,"Do","stand");
        if(manual)Call(life,"SetWatching",true);
        Video(life,"Playing",1);
        for(int f=0;f<26;f++)Pulse();
        var playing=new HashSet<string>();var paused=new HashSet<string>();
        for(int i=0;i<12;i++){
            for(int f=0;f<30;f++)WatchFrame();
            var hit=SelectPixel(i%2==0?.8:.13);
            Call(pet,"BeginPress",hit);
            bool pause=i%2==0;
            Video(life,pause?"Paused":"Playing",i+2);
            int version=Read<int>(life,"BubbleVersion");
            Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);presses++;
            Call(pet,"Service",.30,false);
            Check(Read<int>(life,"BubbleVersion")==version+1&&message.Text==Read<string>(life,"Bubble"),"playback release missed");
            WatchFrame();
            string line=Read<string>(life,"Bubble");
            Check(line!=""&&line==message.Text&&!line.Contains("。"),"no reply for playback switch");
            if(pause){
                Check(line.Contains("等你")||line.Contains("歇")||line.Contains("不着急"),"late playback line "+line);
                if(paused.Count<4)Check(paused.Add(line),"pause repeated before completing a round");
            }else{
                Check(line.Contains("看")||line.Contains("这一段"),"late pause line "+line);
                Check(playing.Add(line),"watch repeated before completing a round");
            }
            watchSwitches++;
        }
        for(int f=0;f<30;f++)WatchFrame();
        ClickAt(.5);
        if(manual)Call(life,"SetWatching",false);
        Video(life,"Ended",20);
        for(int f=0;f<26;f++)Pulse();
        Check(Activity()=="stand"&&Read<string>(pet,"reactionPose")==null,"tap survived watch exit");
    }
    static int watchChecks;
    static void WatchFrame(){
        Pulse();
        Check(Read<bool>(life,"WatchSession")&&Read<string>(life,"Pose")=="knees"&&Activity()=="knees"&&
              Read<string>(pet,"reactionPose")==null&&Read<double>(actor,"HeartUntil")==0,
              "left the watch pose: "+Activity());
        watchChecks++;
    }
    static void Watch(int id,bool manual,bool immediate){
        Prepare(id,false);
        Call(life,"Focus",0);Call(pet,"Do","stand");
        Set(life,"remindWhileWatching",immediate);
        Set(life,"RestMinutes",1);Set(life,"WaterMinutes",1);
        Call(Read<object>(life,"WaterReminder"),"Reset");
        Call(Read<object>(life,"RestReminder"),"Reset");
        for(int i=0;i<25;i++)Pulse();
        ClickAt(.8);Pulse();
        Check(Read<string>(pet,"reactionPose")=="aside","standing precondition");
        if(manual)Call(life,"SetWatching",true);
        Video(life,"Playing",1);
        for(int i=0;i<26;i++)Pulse();
        WatchFrame();
        int stamp=Read<int>(life,"Generation");
        string previous="";
        for(int i=0;i<6;i++){
            if(i==2)Pulse(61);
            if(i==3)Video(life,"Paused",71);
            if(i==4)Video(life,"Playing",73);
            if(i%2==0)ClickAt(i==0?.12:.86);
            else{
                Call(pet,"BeginPress",SelectPixel(.49));
                Call(pet,"Service",.72,true);
                Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
            }
            WatchFrame();
            string words=Read<string>(life,"Bubble");
            Check(words!=""&&words!=previous&&message.Text==words,"missing or repeated watch line "+words);
            if(i==3)Check(words.Contains("等你")||words.Contains("歇")||words.Contains("不着急"),"wrong pause line");
            else Check(words.Contains("看")||words.Contains("这一段"),"not about watching: "+words);
            previous=words;
            for(int f=0;f<78;f++)WatchFrame();
        }
        int initial=Read<int>(life,"BubbleVersion");
        for(int i=0;i<12;i++){
            ClickAt(i%2==0?.08:.82);
            for(int f=0;f<18;f++)WatchFrame();
            Check(message.Text!=""&&message.Text!=previous&&message.Text==Read<string>(life,"Bubble")&&!message.Text.Contains("。"),"unchanged watch dialogue");
            previous=message.Text;
        }
        Check(Read<int>(life,"BubbleVersion")-initial==12&&Read<int>(life,"Generation")==stamp,"lost a watch line or changed the body");
        foreach(var key in new[]{"RestReminder","WaterReminder"}){
            var card=Read<object>(life,key);
            Check(Read<bool>(card,"Pending"),"missing reminder");
            Call(card,"Complete");
        }
        if(manual)Call(life,"SetWatching",false);
        Video(life,"Ended",100);
        for(int i=0;i<25;i++)Pulse();
        Check(!Read<bool>(life,"Watching")&&Activity()=="stand","lost original standing pose");
    }
    static int sameSpotTaps,sameSpotLines,pairs;
    static void SameSpot(int id,string pose,int count,int framesBetween){
        Prepare(id,false);
        Call(life,"Focus",0);
        bool watching=pose=="watch"||pose=="pause";
        Call(pet,"Do",watching?"stand":pose);
        if(watching){
            Video(life,"Playing",1);
            if(pose=="pause")Video(life,"Paused",2);
        }
        for(int f=0;f<26;f++)Pulse();
        var hit=SelectPixel(.45);
        int opened=Read<int>(pet,"openCount"),stamp=Read<int>(life,"BubbleVersion");
        string previous=message.Text;
        int shown=0;
        for(int f=0;f<count*framesBetween+80;f++){
            if(f<count*framesBetween&&f%framesBetween==0)Release(hit,f<2*framesBetween?Expect.Pending:Expect.Immediate);
            Pulse();
            if(watching)Check(Activity()=="knees"&&Read<string>(pet,"reactionPose")==null,"standing during same-spot burst");
            if(message.Text!=previous){
                Check(message.Text!=""&&message.Text==Read<string>(life,"Bubble")&&!message.Text.Contains("。"),"bad repeat line");
                Check(bubble.Visibility==Visibility.Visible,"invisible repeat line");
                previous=message.Text;shown++;
            }
        }
        FlushShortcut();
        Check(shown==count-2&&Read<int>(life,"BubbleVersion")==stamp+count-2,
            pose+" same point, expected "+(count-2)+" replies, saw "+shown);
        Check(Read<int>(pet,"openCount")==opened,"spurious chat");
        Check(Activity()==(watching?"knees":pose),"late animation");
        sameSpotTaps+=count;sameSpotLines+=shown;
        if(count==12){FrozenBurst(32);Shortcut(hit,watching);}
        if(watching)Video(life,"Ended",9);
    }
    static int noFrame;
    static void FrozenBurst(int count){
        var hit=SelectPixel(.45);
        int version=Read<int>(life,"BubbleVersion"),opened=Read<int>(pet,"openCount");
        int scenes=Read<int>(pet,"reactionVersion");
        double start=Read<double>(pet,"phase");
        for(int i=0;i<count;i++){
            Release(hit,i<2?Expect.Pending:Expect.Immediate);
            Check(Read<int>(life,"BubbleVersion")==version+Math.Max(0,i-1)&&Read<double>(pet,"phase")==start,"skipped a same-frame release");
            Check(Read<int>(pet,"reactionVersion")<=scenes+1,"restarted a gesture");
            noFrame++;
        }
        string final=message.Text;
        FlushShortcut();
        for(int f=0;f<76;f++)Pulse();
        Check(message.Text==final&&Read<int>(life,"BubbleVersion")==version+count-2&&
            Read<int>(pet,"openCount")==opened&&Read<string>(pet,"reactionPose")==null,"replayed after frozen burst");
    }
    static int confirmedDoubles,shortRuns;
    static void FlushShortcut(){
        // The simulated pet has a stopped clock. Check the public behavior
        // against real offsets after release, independently of its deadline.
        Call(pet,"Service",.281,false);
        Call(pet,"Service",1.0,false);
    }
    static void Shortcut(Point hit,bool watching){
        int opened=Read<int>(pet,"openCount");
        Release(hit);
        FlushShortcut();
        Check(Read<int>(pet,"openCount")==opened,"single tap opened chat");
        int stamp=Read<int>(life,"BubbleVersion");
        string pose=Activity();
        string first=message.Text;
        Release(hit,Expect.Pending);Pulse();
        Release(hit,Expect.Pending);
        Call(pet,"Service",.279,false);
        Check(Read<int>(pet,"openCount")==opened,"premature double-click shortcut");
        FlushShortcut();
        Check(Read<int>(pet,"openCount")==opened+1&&Read<int>(life,"BubbleVersion")==stamp&&
            message.Text==first&&Activity()==pose,"double-click must open once without replacing the line");
        if(watching)Check(pose=="knees"&&Read<string>(pet,"reactionPose")==null,"shortcut interrupted watching");
        confirmedDoubles++;
    }
    static void LongerRuns(Point hit){
        int opened=Read<int>(pet,"openCount");
        foreach(int count in new[]{3,4,5,6,7,8,12,33}){
            for(int i=0;i<count;i++)Release(hit,i<2?Expect.Pending:Expect.Immediate);
            FlushShortcut();
            Check(Read<int>(pet,"openCount")==opened,"last two of "+count+" opened chat");
            shortRuns++;
        }
        Release(hit,Expect.Pending);
        int versionBefore=Read<int>(life,"BubbleVersion");
        Call(pet,"BeginPress",SelectPixel(.83));
        Check(Read<int>(life,"BubbleVersion")==versionBefore+1,"separate press lost first single");
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);FlushShortcut();
        Check(Read<int>(life,"BubbleVersion")==versionBefore+2,"separate press lost second single");
        Check(Read<int>(pet,"openCount")==opened,"separate locations opened chat");
        // A second press becomes a hold only on release, and must keep its own reply.
        Release(hit,Expect.Pending);
        string beforeHold=message.Text;
        int version=Read<int>(life,"BubbleVersion");
        Call(pet,"BeginPress",hit);Call(pet,"Service",.72,true);
        Check(message.Text==beforeHold&&Read<int>(life,"BubbleVersion")==version,"early hold reply");
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);FlushShortcut();
        Check(message.Text!=beforeHold&&Read<int>(life,"BubbleVersion")==version+1&&Read<int>(pet,"openCount")==opened,
              "hold on second press became a shortcut");
        // The third button-down crossed the deadline while still held.
        Release(hit,Expect.Pending);Release(hit,Expect.Pending);
        Call(pet,"BeginPress",hit);
        Call(pet,"Service",.30,true);
        Call(pet,"CancelPress");FlushShortcut();
        Check(Read<int>(pet,"openCount")==opened,"cancelled third press opened chat");
        Release(hit,Expect.Pending);Release(hit,Expect.Pending);Call(pet,"BeginPress",hit);
        Call(pet,"Service",1.0,true);
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);FlushShortcut();
        Check(Read<int>(pet,"openCount")==opened,"hold opened chat");
        foreach(string flag in new[]{"menuOpen","hidden","fullscreen","rightPressed"})
        foreach(bool pair in new[]{false,true}){
            int caption=Read<int>(life,"BubbleVersion");
            Release(hit,Expect.Pending);
            if(pair)Release(hit,Expect.Pending);
            Set(pet,flag,true);Call(pet,"Service",0.0,false);Set(pet,flag,false);
            FlushShortcut();
            Check(Read<int>(pet,"openCount")==opened&&Read<int>(life,"BubbleVersion")==caption,flag+" left input pending");
        }
        Release(hit,Expect.Pending);Release(hit,Expect.Pending);Call(pet,"OpenChat","quick");FlushShortcut();
        Check(Read<int>(pet,"openCount")==opened+1,"explicit shortcut opened twice");
    }
    static void DoubleAndDrag(int id){
        Prepare(id,false);Call(pet,"Do","desk");
        for(int f=0;f<26;f++)Pulse();
        var hit=SelectPixel(.38);
        int opened=Read<int>(pet,"openCount"),stamp=Read<int>(life,"BubbleVersion");
        Release(hit,Expect.Pending);
        Call(pet,"BeginPress",hit);
        var from=Read<Point>(pet,"initial");
        Call(pet,"UpdatePress",from+new Vector(8,0),true);
        Call(pet,"UpdatePress",from,false);
        FlushShortcut();
        Check(Read<int>(life,"BubbleVersion")==stamp&&Read<int>(pet,"openCount")==opened,"second press became drag but triggered tap");
        Release(hit,Expect.Pending);Release(hit,Expect.Pending);
        Check(Read<int>(pet,"openCount")==opened&&Read<int>(life,"BubbleVersion")==stamp,"double must not touch the pet");
        pairs++;
        string first=message.Text;
        Call(pet,"BeginPress",hit);
        var home=Read<Point>(pet,"initial");
        Call(pet,"UpdatePress",home+new Vector(14,0),true);
        Call(pet,"UpdatePress",home,false);
        FlushShortcut();
        Check(Read<int>(pet,"openCount")==opened&&Read<int>(life,"BubbleVersion")==stamp&&
            message.Text==first,"a drag changed the previous reply");
        Release(hit,Expect.Pending);Release(hit,Expect.Pending);Release(hit,Expect.Immediate);Pulse();
        FlushShortcut();Release(hit,Expect.Pending);
        Call(life,"Reply","我在这里。");
        for(int f=0;f<36;f++)Pulse();
        FlushShortcut();Pulse();
        Check(message.Text=="我在这里","a delayed tap replaced fresh dialogue");
        LongerRuns(hit);
    }
    // Replay device-pixel positions and elapsed seconds without sleeping.
    // The time between presses and the quiet gap after release vary separately.
    static void CheckClickTiming(){
        object clicks=Make("QuickChatClicks");
        Point at=new Point(851,610);
        Func<double,bool> down=t=>(bool)Call(clicks,"Press",t,at);
        Func<double,bool> up=t=>(bool)Call(clicks,"Release",t);
        Func<double,string> result=t=>Call(clicks,"Take",t).ToString();
        int pairs=0,ordinary=0,runs=0;
        int systemMs=System.Windows.Forms.SystemInformation.DoubleClickTime;
        int limit=Math.Min(300,systemMs);
        foreach(int held in new[]{0,25,50,90,150,230,400})
        foreach(int gap in new[]{0,30,80,120,160,190,199,201,230,279,281,340,480})
        foreach(int last in new[]{10,60,180,350}){
            double second=(held+gap)/1000.0,release=second+last/1000.0;
            Check(!down(0),"previous tap leaked");
            int replies=up(held/1000.0)?1:0;
            // Simulate a busy UI: press can arrive before an overdue timer.
            if(down(second))replies++;
            Check(result(release)=="None","reply while pressed");
            if(up(release))replies++;
            bool pair=gap<200&&held<limit&&held+gap<=limit;
            string early=result(release+.279),late=result(release+.281);
            if(early=="Reply")replies++;
            Check(early!="Chat"&&(late=="Chat")==pair,"bad shortcut for "+held+"/"+gap+"/"+last);
            Check(replies==(pair?0:2),"incorrect reply count for "+held+"/"+gap+"/"+last);
            Check(result(release+2)=="None","replayed a click");
            if(pair)pairs++;else ordinary++;
        }
        foreach(int delay in new[]{0,20,90,140,185,199,201,225,250,270,279})
        foreach(int count in new[]{3,4,5,8,13,32})
        foreach(bool move in new[]{false,true}){
            double now=0;
            for(int i=0;i<count;i++){
                var pixel=i==2&&move?new Point(at.X+23,at.Y-43):at;
                Check(!(bool)Call(clicks,"Press",now,pixel),"spurious previous reply");
                now+=i==2?.34:.041;
                Check(result(now)=="None","shortcut fired during press "+i);
                Check(up(now)==(i>=2),"expected replies starting with third press");
                now+=(i==0?Math.Min(100,Math.Max(0,systemMs-42)):delay)/1000.0;
                Check(result(now)=="None","opened between consecutive taps");
            }
            Check(result(now+1)=="None","shortcut after longer sequence");
            runs++;
        }
        double start=43200.123,span=limit/1000.0;
        down(start);up(start+span*.6);down(start+span);up(start+span+.03);
        Check(result(start+span+.32)=="Chat","pair at the press limit");
        down(0);up(.02);down(.03);up(.04);down(.05);up(.06);
        down(.36);up(.37);down(.38);up(.39);
        Check(result(.68)=="Chat","fresh pair after continuous tapping");
        down(0);up(.01);down(.02);up(.03);Call(clicks,"Cancel");
        Check(result(1)=="None","cancelled shortcut replayed");
        down(0);up(.02);
        Check(!(bool)Call(clicks,"MovedAway",new Point(at.X+1,at.Y)),"jitter committed single");
        Check((bool)Call(clicks,"MovedAway",new Point(at.X+512,at.Y))&&result(1)=="None","travel failed to confirm single once");
        down(0);up(.01);down(.02);up(.03);
        Check(!(bool)Call(clicks,"MovedAway",new Point(at.X+512,at.Y))&&result(.311)=="Chat","motion stole shortcut");
        down(0);up(.01);
        double single=Math.Min(.21,span);
        Check(result(single-.001)=="None"&&result(single+.001)=="Reply"&&result(.31)=="None","single timing");
        Console.WriteLine("Timing: {0} silent doubles, {1} ordinary pairs, {2} bursts, 199/201 and 279/281 ms, travel and rearm OK",pairs,ordinary,runs);
    }
    static void CheckRounds(){
        Init();
        var groups=TapLines();
        int count=0;
        foreach(var item in groups){
            string previous="";
            for(int round=0;round<4;round++){
                var remaining=new HashSet<string>(item.Value);
                Check(remaining.Count==item.Value.Length&&remaining.Count>=4,"insufficient variety "+item.Key);
                for(int i=0;i<item.Value.Length;i++){
                    var line=(string)Call(life,"NextTapLine",item.Key);
                    Check(!string.IsNullOrWhiteSpace(line)&&!line.Contains("。")&&line!=previous&&remaining.Remove(line),
                        "unexpected line in "+item.Key+": "+line);
                    Call(life,"Say",line);previous=line;count++;
                }
            }
        }
        Console.WriteLine("Dialogue: {0} activities, {1} lines through four rounds, no duplicate within a round or adjacent repeat",groups.Count,count);
    }
    // A contact sheet from the same WPF visual that the assertions inspect.
    static void CaptureWatch(){
        Init();Prepare(0,false);
        Call(life,"Focus",0);Call(pet,"Do","desk");Video(life,"Playing",1);
        for(int f=0;f<26;f++)Pulse();
        Set(life,"rng",new Random(438));
        Point hit=SelectPixel(.45);
        const int width=732,height=408;
        var board=new DrawingVisual();
        using(var dc=board.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(239,244,250)),null,new Rect(0,0,width,height));
            for(int row=0;row<2;row++){
                if(row==1){FlushShortcut();Video(life,"Paused",5);for(int f=0;f<30;f++)WatchFrame();}
                string heading=(row==0?"播放中":"暂停时")+"  ·  连点四次，前两下保持原样，第三下开始回应";
                var title=new FormattedText(heading,System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                    FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),15,
                    new SolidColorBrush(Color.FromRgb(32,59,90)),1.5);
                dc.DrawText(title,new Point(23,13+row*200));
                var shown=new HashSet<string>();
                for(int i=0;i<4;i++){
                    string prior=message.Text;
                    Release(hit,i<2?Expect.Pending:Expect.Immediate);
                    for(int f=0;f<4;f++)WatchFrame();
                    Check(i<2?message.Text==prior:bubble.Visibility==Visibility.Visible&&shown.Add(message.Text),"wrong caption in preview");
                    var frame=Render(root,pet.Width,pet.Height,2);
                    const int crop=132;
                    if(bubble.Visibility==Visibility.Visible)Check(bubble.TransformToAncestor(root).Transform(new Point()).Y>=crop,"preview cut off a caption");
                    var shot=new CroppedBitmap(frame,new Int32Rect(0,crop*2,frame.PixelWidth,frame.PixelHeight-crop*2));
                    int x=19+i*176,y=44+row*200;
                    dc.DrawRoundedRectangle(Brushes.White,null,new Rect(x,y,166,151),10,10);
                    dc.DrawImage(shot,new Rect(x,y,pet.Width,pet.Height-crop));
                }
            }
        }
        Save(Render(board,width,height,1.5),"tap-lines.png");
    }
    // Unlike the direct Tap tests, keep the actual physical press, release,
    // double-click grace period and slowest part of the posture change.
    static void Frames(int count){for(int i=0;i<count;i++)Pulse();}
    static void HoldStill(){
        int before=Read<int>(life,"BubbleVersion");
        var position=new Point(pet.Left,pet.Top);
        Call(pet,"BeginPress",SelectPixel(.4));
        var down=Read<Point>(pet,"initial");
        Call(pet,"UpdatePress",down+new Vector(2,-2),true);
        Call(pet,"Service",.704,true);
        Set(pet,"pressedFrames",.704);
        Call(pet,"ApplyPassThrough");
        Check(!Read<bool>(pet,"drag")&&pet.Cursor==System.Windows.Input.Cursors.Hand&&
              Read<int>(life,"BubbleVersion")==before,"hold looked like a drag or replied early");
        Call(pet,"UpdatePress",down+new Vector(-4,3),false);
        FlushShortcut();
        Check(Read<int>(life,"BubbleVersion")==before+1&&new Point(pet.Left,pet.Top)==position,
              "jitter cancelled the hold or moved the pet");
    }
    static void ExpectFeedback(string expected,string after){
        int version=Read<int>(life,"BubbleVersion"),enters=0,visible=0;
        bool wasVisible=false;
        var art=Read<object>(actor,"Art");
        var expectedFrame=Call(art,"React",expected=="hand"?7:expected=="offer"?6:expected=="hair"?4:10);
        double top=0;
        for(int i=0;i<88;i++){
            Pulse();
            if(i==0)top=TextTop();
            Check(Math.Abs(TextTop()-top)<.01&&message.Text!=""&&Read<int>(life,"BubbleVersion")==version,
                  "delayed, repeated or shifted caption "+expected);
            bool shown=Activity()==expected&&Call(actor,"Drawing",0)==expectedFrame;
            if(shown){
                if(!wasVisible)enters++;
                if(expected=="hand")Check(Read<double>(actor,"HeartUntil")>Read<double>(actor,"Time"),"missing hearts");
                visible++;
            }
            wasVisible=shown;
        }
        Check(enters==1&&visible>=36&&Activity()==after&&Read<double>(actor,"HeartUntil")==0,
              expected+" showed "+visible+" frames in "+enters+" runs, returned to "+Activity());
    }
    static void OverlappingActions(int id){
        Init();Prepare(id,false);
        Set(pet,"blinkAt",1000.0);
        Call(pet,"Do","stand");Frames(26);
        Release(SelectPixel(.4));Frames(12);
        Check(Activity()=="aside","missing initial glance");
        HoldStill();ExpectFeedback("hand","stand");
        Call(pet,"Do","pat");Frames(8);
        Check(Activity()=="hair","missing initial pat");
        HoldStill();ExpectFeedback("hand","stand");
        Call(pet,"Do","desk");Frames(26);Call(pet,"Do","stand");Frames(3);
        Release(SelectPixel(.4));FlushShortcut();Frames(24);
        Check(Activity()=="stand","unrequested turn after rising");
        Release(SelectPixel(.4));FlushShortcut();Frames(20);
        Check(Activity()=="aside","tap after rising did not turn");
        foreach(string from in new[]{"desk","knees"}){
            Call(pet,"Do",from);Frames(26);
            Call(pet,"Do","stand");Frames(3);
            Check(Activity()=="rise","not rising from "+from);
            HoldStill();ExpectFeedback("hand","stand");
        }
        foreach(string target in new[]{"read","drink"}){
            Call(pet,"Do","stand");Frames(26);
            Call(pet,"Do",target);Frames(3);
            Check(Activity()=="seat","not sitting down for "+target);
            Release(SelectPixel(.4),Expect.Pending);Frames(6);FlushShortcut();
            ExpectFeedback(target=="read"?"listen":"offer",target);
        }
        // A true single may take longer to resolve than the final sip.
        Call(pet,"Do","read");Frames(26);Call(pet,"Do","drink");Frames(26);
        Set(life,"actionLeft",.08);
        double focus=Read<double>(life,"FocusLeft");
        Release(SelectPixel(.4),Expect.Pending);Frames(6);
        Check(Activity()=="drink"&&Read<double>(life,"FocusLeft")<focus-.18,"cup expired or focus timer froze");
        FlushShortcut();ExpectFeedback("offer","read");
        Call(pet,"Do","stand");Frames(26);
        // Both pat paths must show the hair artwork. Seated pats keep the book.
        Call(pet,"Do","pat");ExpectFeedback("hair","stand");
        foreach(string pose in new[]{"stand","read","knees","desk"}){
            Call(pet,"Do",pose);Frames(26);
            Rect r=Read<Rect>(actor,"Target");
            double now=Read<double>(pet,"nextStroke")+1;
            int version=Read<int>(life,"BubbleVersion");
            foreach(int dx in new[]{-10,0,10,0,-10})
                Call(pet,"TrackStroke",new Point(pet.Left+r.Left+.47*r.Width+dx,pet.Top+r.Top+.1*r.Height),now+=.04);
            Check(Read<int>(life,"BubbleVersion")==version+1,"stroke did not respond "+pose);
            if(pose=="stand"){ExpectFeedback("hair","stand");continue;}
            double blink=0;
            for(int f=0;f<31;f++){
                Pulse();blink=Math.Max(blink,Read<double>(actor,"Blink"));
                Check(Activity()==pose,"pat changed "+pose);
            }
            Check(blink>.9,"no pat blink "+pose);
        }
        // Later input must invalidate any as-yet unseen response.
        foreach(string interrupt in new[]{"text","watch","nap","drag"}){
            Call(pet,"Do","desk");Frames(26);Call(pet,"Do","stand");Pulse();
            HoldStill();
            if(interrupt=="watch")Call(life,"SetWatching",true);
            if(interrupt=="nap")Call(pet,"Do","nap");
            if(interrupt=="text")Call(life,"Reply","新的消息");
            if(interrupt=="drag"){
                Call(pet,"BeginPress",SelectPixel(.4));
                var from=Read<Point>(pet,"initial");
                Call(pet,"UpdatePress",from+new Vector(12,0),true);
                Call(pet,"UpdatePress",from,false);
            }
            for(int i=0;i<93;i++){
                Pulse();
                Check(Activity()!="hand"&&Read<double>(actor,"HeartUntil")==0,"stale hold after "+interrupt);
            }
            if(interrupt=="watch")Call(life,"SetWatching",false);
        }
        Check(Read<int>(pet,"openCount")==0,"overlapping actions opened chat");
        pet.Close();frozen.Close();
    }
    static void Run(){
        foreach(int id in baseline?new[]{0,23}:Appearances()){
            foreach(string pose in new[]{"desk","stand","knees","read"}){
                Stream(id,pose,false);Stream(id,pose,true);
            }
        }
        if(!baseline)foreach(int id in Appearances())foreach(bool manual in new[]{false,true})
            foreach(bool immediate in new[]{false,true})Watch(id,manual,immediate);
        if(!baseline)foreach(int id in Appearances()){
            foreach(string pose in new[]{"desk","stand","knees","read","drink","eat"})Rapid(id,pose);
            PressDuration(id);
            WatchSwitch(id,false);WatchSwitch(id,true);
            foreach(string activity in new[]{"stand","desk","read","knees","watch","pause"}){
                SameSpot(id,activity,3,5);
                SameSpot(id,activity,12,3);
            }
            DoubleAndDrag(id);
        }
        if(!baseline){
            foreach(int id in Appearances()){OverlappingActions(id);HoldAcrossVideos(id);}
            Console.WriteLine("All appearances: jitter, turn then hold, rise, sitting, final sip, hair, seated pats and cancellation OK");
            CheckClickTiming();CheckRounds();CaptureWatch();
        }
        Console.WriteLine("Same spot: {0} taps, {1} caption changes, {2} pairs followed by a drag",sameSpotTaps,sameSpotLines,pairs);
        Console.WriteLine("Shortcut: {0} isolated doubles opened once, {1} longer runs stayed closed",confirmedDoubles,shortRuns);
        Console.WriteLine("Replies on confirmation: {0}/{1}. Silent pending clicks: {2}. Same-frame releases: {3}",instant,releases,reserved,noFrame);
        Console.WriteLine("{0} streams + {1} rapid, {2} clicks, {3} watch frames, {4} playback changes during press",
            streams,rapidStreams,presses,watchChecks,watchSwitches);
    }
}
