using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

// A disposable, local-only profile and a simulated clock, never the system clock.
internal static partial class Probe {
    static object NewLife(int hour=9,int talk=1){
        var cfg=new Dictionary<string,string>{{"talk",talk.ToString()},{"Remind","0"}};
        var o=Make("Life",cfg);
        // Replay the same daily schedule in the two published builds.
        Set(o,"rng",new Random(627));
        Set(o,"postureLeft",145.0);
        Call(o,"Configure",cfg);
        Set(o,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,hour,14,0)));
        return o;
    }
    static string Pose(object o){return Read<string>(o,"Pose");}
    static string Words(object o){return Read<string>(o,"Bubble");}
    static void Tick(object o,double seconds,uint idle=0,bool pause=false){Call(o,"Tick",seconds,idle,pause);}
    static void Describe(string label,object o){Console.WriteLine(label+" | "+Pose(o)+" | "+Words(o));}
    // Use normal settings and observe cards, actions and speech, not elapsed counters.
    static bool Card(object o,string kind){return Read<bool>(Read<object>(o,kind+"Reminder"),"Expanded");}
    static void WatchProgress(object o,int second){
        if(second!=2399&&second!=2400&&second!=3299&&second!=3300&&second!=7200)return;
        Check(Read<bool>(Read<object>(o,"RestReminder"),"Pending")==(second>=2400)&&
            Read<bool>(Read<object>(o,"WaterReminder"),"Pending")==(second>=3300)&&
            !Card(o,"Rest")&&!Card(o,"Water"),"watch markers at "+second);
    }
    static void CheckCatchup(object o){
        bool seated=Read<bool>(o,"WatchPaused");
        Check(Card(o,"Water")&&Card(o,"Rest")&&Pose(o)==(seated?"knees":"offer")&&Words(o)=="","missing water or rest card");
        Tick(o,7);
        Check(Pose(o)==(seated?"knees":"stretch")&&Words(o)=="","second reminder pose");
        Tick(o,7);
        Check(Pose(o)==(seated?"knees":"read")&&Words(o)=="","replayed reminder or lost seat");
        Tick(o,6);
        Check(!Card(o,"Water")&&!Card(o,"Rest")&&Read<bool>(o,"ShowReminders"),"missing folded markers");
    }
    static object Reading(int rest,int water,int talk=0){
        var o=Make("Life",new Dictionary<string,string>{
            {"RestMinutes",rest.ToString()},{"WaterMinutes",water.ToString()},
            {"Remind","1"},{"Roam","0"},{"talk",talk.ToString()}});
        Set(o,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,8,0,0)));
        Call(o,"Act","read");
        return o;
    }
    static void LongReading(){
        var o=Reading(40,55,3);
        var start=new DateTime(2026,6,5,8,0,0);
        int sec=0;
        Set(o,"Clock",(Func<DateTime>)(()=>start.AddSeconds(sec)));
        var seen=new List<string>();
        for(sec=1;sec<=7200;sec++){
            bool silent=Words(o)=="";
            Tick(o,1,(uint)sec);
            if(baseline){
                if(silent&&Words(o)!="")seen.Add(sec+" "+Pose(o));
            }else if(Card(o,"Rest")||Card(o,"Water")){
                seen.Add(sec+" "+Pose(o));
                Check(Words(o)==""&&Card(o,"Rest")==(Pose(o)=="stretch")&&Card(o,"Water")==(Pose(o)=="offer"),"reading gesture");
                if(sec<7200)Call(Read<object>(o,Card(o,"Rest")?"RestReminder":"WaterReminder"),"Complete");
            }
            if(!baseline)Check(Pose(o)!="sleep","bright reading mistaken for absence at "+sec+"s");
        }
        Tick(o,.1);
        Console.WriteLine("Reading 2h | "+string.Join(", ",seen)+" | first input "+Pose(o));
        if(baseline)return;
        Check(string.Join(", ",seen)=="2400 stretch, 3300 offer, 4800 stretch, 6600 offer, 7200 stretch","reading reminder schedule");
        Check(Pose(o)=="stretch"&&Card(o,"Rest"),"mouse displaced a reminder");

        // No media metadata or playback signal, including while full screen.
        foreach(bool full in new[]{false,true}){
            o=Reading(125,130,3);
            if(full){
                Session(o,0,locked:true);Tick(o,600,600);
                Session(o,600,locked:false);
            }
            for(sec=1;sec<=7200;sec++){
                Call(o,"TickDesktop",1.0,(uint)sec,false,full);
                Check(Words(o)==""&&Pose(o)!="sleep","interrupted an unknown player");
            }
            Tick(o,0);
            Check(Pose(o)!="wave"&&Words(o)=="","stale welcome after unknown player");
            Tick(o,299,299);Check(!Read<bool>(o,"ShowReminders")&&Words(o)=="","early rest");
            Tick(o,1,300);Check(Pose(o)=="stretch"&&Card(o,"Rest"),"lost rest time");
            Tick(o,300,600);Check(Pose(o)=="offer"&&Card(o,"Water"),"lost water time");
        }
        o=Reading(1,2);
        Session(o,0,locked:true);Tick(o,600,600);
        Session(o,600,locked:false);
        Call(o,"TickDesktop",65.0,65u,false,true);
        Check(Words(o)=="","visible full-screen reminder");
        Tick(o,0,65);Check(Pose(o)=="stretch","lost deferred rest");
        Tick(o,55,120);Check(Pose(o)=="offer","lost independent water progress");
        Console.WriteLine("Unknown player 2h, windowed and full screen after unlock | rest at 125m, water at 130m | no stale welcome");
    }
    static void Session(object o,double time,bool? locked=null,bool? displayOn=null){
        Call(o,"SetSession",locked,displayOn,time);
    }
    static void ManualWatch(){
        var store=Make("ChatStore",Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")));
        foreach(bool full in new[]{false,true}){
            var o=Reading(40,55,3);
            Set(o,"Days",7);WithYesterday(o);
            var records=new List<string>();
            Set(o,"Record",(Action<string>)records.Add);
            var start=new DateTime(2026,6,5,10,55,0);
            int sec=0;
            Set(o,"Clock",(Func<DateTime>)(()=>start.AddSeconds(sec)));
            string request=full?"丽，请你陪我看一会儿吧！":"陪我看会儿";
            string answer=Send(store,request);
            Call(o,"ReactToMessage",request);
            Check(Words(o)==answer&&answer.Length>0&&answer.Length<=16,"missing or inconsistent watch reply");
            Call(o,"Reply",answer);
            for(sec=1;sec<=7200;sec++){
                Call(o,"TickDesktop",1.0,(uint)sec,false,full);
                Check(Read<bool>(o,"Watching")&&Pose(o)=="knees"&&!Read<bool>(o,"Suspended"),"lost watch at "+sec);
                Check(sec<=6||Words(o)=="","interruption at "+sec);
                WatchProgress(o,sec);
            }
            Tick(o,.1);
            Check(Words(o)==""&&Pose(o)=="knees"&&records.Count==0,"watch mistaken for absence or activity");
            Call(o,"ReactToMessage","开始陪看");
            Call(o,"ReactToMessage","不要结束陪看");
            Call(o,"ReactToMessage","他说结束陪看");
            Call(o,"ReactToMessage","换个地方走走");
            Check(Read<bool>(o,"Watching")&&records.Count==0,"interrupted watch");
            string stop=full?"退出陪看模式":"结束陪看";
            string done=Send(store,stop);
            Call(o,"ReactToMessage",stop);Call(o,"Reply",done);
            Tick(o,.1);
            Check(!Read<bool>(o,"Watching")&&Pose(o)=="read"&&Words(o)==done&&done.Length>0&&done.Length<=16&&done!=answer,"lost exit reply or prior seat");
            Check(Read<int>(o,"Talk")==3&&Read<bool>(o,"Remind"),"changed preferences");
            Check(Card(o,"Water")&&Card(o,"Rest"),"cards delayed by exit reply");
            Tick(o,5);
            CheckCatchup(o);
            Console.WriteLine("Manual watch 2h | full screen "+full+" | knees, markers at 40m and 55m, both cards once on exit");
        }
        foreach(bool quietBefore in new[]{false,true}){
            var o=NewLife(12,quietBefore?0:3);
            Call(o,"Act","desk");
            foreach(string words in new[]{"不要陪我看会儿","她说陪我看会儿","「陪我看会儿」","陪我看会儿书","怎么开启陪看模式？"})
                Call(o,"ReactToMessage",words);
            Call(o,"Reply","陪我看会儿");
            Check(!Read<bool>(o,"Watching")&&Pose(o)=="desk","quoted or negated command");
            Call(o,"SetWatching",true);
            if(!quietBefore)Call(o,"Configure",new Dictionary<string,string>{{"talk","0"}});
            Session(o,0,locked:true);Tick(o,600,600);Session(o,600,locked:false);
            Tick(o,1);Check(Words(o)==""&&Pose(o)=="knees","unlock broke watch");
            Call(o,"SetWatching",false);
            Check(Read<int>(o,"Talk")==0&&Pose(o)=="desk","discarded explicit quiet");
            for(int i=1;i<=7200;i++){
                Tick(o,1,(uint)(i%60));
                Check(i<=6||Words(o)=="","started speaking despite quiet");
            }
        }
        var timed=NewLife();
        Call(timed,"Focus",1);Call(timed,"SetWatching",true);Tick(timed,65);
        Check(Words(timed)==""&&Pose(timed)=="knees","focus interrupted watch");
        Call(timed,"SetWatching",false);Tick(timed,.1);
        Check(Words(timed)!=""&&Pose(timed)=="read","focus hid exit reply");
        Tick(timed,8);Check(Pose(timed)=="offer","lost focus completion");
        Call(timed,"Act","nap");Call(timed,"ReactToMessage","陪我看会儿");
        Check(Pose(timed)=="knees","watch during nap");
        Call(timed,"ReactToMessage","结束陪看");
        Check(Pose(timed)=="sleep","watch woke a manual nap");
        Console.WriteLine("Quiet before/during, quoted and negated requests, unlock, focus and nap restored OK");

        // A local test endpoint counts connection attempts, without credentials
        // or a model. Switching must finish without waiting for a server.
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        try{
            Call(store,"Configure",true,"Local","http://"+listener.LocalEndpoint,"watch-probe","");
            foreach(string request in new[]{"陪我看会儿","结束陪看"}){
                var response=(Task<string>)Call(store,"ReplyAsync",request);
                Check(response.Wait(2000)&&!listener.Pending()&&Read<bool>(store,"Online"),"watch contacted provider or disabled chat");
                var history=Read<IList>(store,"History");
                Check(Read<string>(history[history.Count-1],"Text")==response.Result,"local reply lost");
            }
        }finally{listener.Stop();}
        Console.WriteLine("Watch commands handled locally with online option enabled, zero provider connections");
    }
    static void AutomaticWatch(){
        // The player reports type and status only. With or without audio the
        // input is identical. Replay both windowed and full-screen viewing.
        foreach(bool full in new[]{false,true}){
            var o=Reading(40,55,3);
            Set(o,"Days",7);
            var records=new List<string>();
            Set(o,"Record",(Action<string>)records.Add);
            for(int sec=1;sec<=7200;sec++){
                Video(o,"Playing",sec);
                Call(o,"TickDesktop",1.0,(uint)sec,false,full);
                Check(Pose(o)=="knees"&&Words(o)==""&&Read<bool>(o,"Watching"),"interrupted video at "+sec);
                WatchProgress(o,sec);
            }
            Tick(o,.1);
            Check(Pose(o)=="knees"&&Words(o)==""&&records.Count==0,"greeting after long video");
            Video(o,full?"Ended":"Paused",7201);
            Tick(o,.1);
            Check(!Read<bool>(o,"Watching"),"automatic watch did not stop");
            CheckCatchup(o);
            Console.WriteLine("Automatic watch 2h | full screen "+full+" | markers at 40m and 55m, both cards once on "+(full?"end":"pause"));
        }

        var seat=Reading(120,150,3);
        WithYesterday(seat);Set(seat,"Days",7);
        Video(seat,"Paused",0);
        Check(!Read<bool>(seat,"WatchPaused")&&Pose(seat)=="read","unrelated paused session");
        for(int i=1;i<=100;i++){
            Video(seat,"Playing",2*i);Tick(seat,1);
            Check(Pose(seat)=="knees"&&Words(seat)=="","greeting on resume");
            Video(seat,"Paused",2*i+1);Tick(seat,1);
            Check(Pose(seat)=="knees"&&Words(seat)==""&&Read<bool>(seat,"WatchPaused"),"greeting on pause");
        }
        Video(seat,"Ended",202);Tick(seat,1);
        Check(!Read<bool>(seat,"WatchPaused")&&Pose(seat)=="read"&&Words(seat)=="","end while paused");
        Video(seat,"Playing",203);Video(seat,"Missing",205);
        Check(Pose(seat)=="knees","brief dropout broke watch");
        Video(seat,"Paused",206);
        Check(Read<bool>(seat,"WatchPaused")&&Pose(seat)=="knees","pause lost after a dropout");
        Video(seat,"Playing",207);Video(seat,"Missing",215);
        Check(Pose(seat)=="read"&&Words(seat)=="","missing signal kept automatic override");
        Call(seat,"ReactToMessage","陪我看会儿");
        Video(seat,"Missing",235);Video(seat,"Paused",236);Video(seat,"Ended",237);
        Check(Pose(seat)=="knees","manual fallback was cancelled by media");
        Video(seat,"Playing",238);Call(seat,"SetWatching",false);
        Video(seat,"Paused",239);Video(seat,"Playing",240);
        Check(Pose(seat)=="read","manual exit was overridden");
        Video(seat,"Ended",241);Video(seat,"Playing",242);
        Check(Pose(seat)=="knees","new video did not rearm");
        Call(seat,"SetWatching",false);
        Video(seat,"Missing",243);Video(seat,"Playing",244);
        Check(!Read<bool>(seat,"WatchSession"),"dropped sample cancelled dismissal");
        Video(seat,"Next",245);
        Check(Read<bool>(seat,"Watching")&&Pose(seat)=="knees"&&Words(seat)=="","quick switch missed after menu exit");
        Video(seat,"Paused",246);Call(seat,"ReactToMessage","结束陪看");
        Video(seat,"Paused",600);Video(seat,"Playing",601);
        Check(!Read<bool>(seat,"WatchSession"),"same video returned after chat exit");
        Video(seat,"Next",602);
        Check(Read<bool>(seat,"Watching")&&Pose(seat)=="knees","next video missed after chat exit");
        Call(seat,"SetWatching",true);Video(seat,"Next",603);Video(seat,"Ended",604);
        Check(Pose(seat)=="knees","manual takeover lost");
        Console.WriteLine("100 pause/resume cycles, dropout, dismissal, next video without stop, chat exit and manual takeover OK");

        var other=Reading(180,210);
        for(int sec=1;sec<=7200;sec++){
            Video(other,"Missing",sec);
            Call(other,"TickDesktop",1.0,(uint)sec,false,true);
            Check(!Read<bool>(other,"Watching")&&Words(other)=="","full screen game triggered watch");
        }
        Call(other,"Act","nap");Video(other,"Playing",7201);
        Check(Pose(other)=="sleep","video woke a nap");
        Call(other,"Focus",15);Video(other,"Playing",7202);
        Check(Pose(other)=="read"&&Read<bool>(other,"Focusing"),"video preempted focus");
        Call(other,"Focus",0);Call(other,"Act","desk");Session(other,7203,locked:true);
        Video(other,"Playing",7210);Check(Pose(other)=="desk","video started while locked");
        Session(other,7250,locked:false);Video(other,"Playing",7251);
        Session(other,7252,displayOn:false);Video(other,"Ended",7253);
        Session(other,8000,displayOn:true);Video(other,"Playing",8001);Tick(other,.1);
        Check(Pose(other)=="knees"&&Words(other)=="","video lost after display wake");
        Console.WriteLine("Full screen game 2h, no signal, nap, focus, lock and display wake OK");
    }
    static void LockAndDisplay(){
        // Activity on the lock screen cannot complete a gesture or restart the clock.
        var o=Reading(1,2,1);
        Tick(o,50,7200);
        Session(o,50,locked:true);
        Tick(o,200,0);TouchLife(o);Call(o,"Act","eat");
        Call(o,"ReactToMessage","挥挥手");Call(o,"Reply","收到");
        Check(Pose(o)=="read"&&Words(o)=="","interaction while locked");
        Session(o,250,displayOn:false);
        Tick(o,99,99);Session(o,349,locked:false);
        Tick(o,600,0);Check(Words(o)=="","unlock lit a powered-off display");
        Session(o,949,displayOn:true);Tick(o,9);
        Check(Pose(o)=="read"&&Words(o)=="","short lock included earlier idle or later display-off time");
        Tick(o,1);Check(Pose(o)=="stretch"&&Card(o,"Rest"),"rest progress across a lock");
        Tick(o,60,60);Check(Pose(o)=="offer"&&Card(o,"Water"),"water progress across a lock");

        o=Reading(45,90,1);
        Session(o,0,displayOn:false);
        Tick(o,7200,7200);Session(o,7200,displayOn:true);Tick(o,.1);
        Check(Pose(o)=="read"&&Words(o)=="","display alone caused a welcome or a reminder");
        Session(o,7201,locked:true);
        Tick(o,200,200);Session(o,7401,locked:true,displayOn:false);
        Tick(o,99,299);Session(o,7500,displayOn:true);Tick(o,1,0);
        Check(Words(o)==""&&Pose(o)=="read","screen woke while still locked");
        Session(o,7501,locked:false);Tick(o,.1,7200);
        Check(Pose(o)=="wave"&&Words(o)!="","300s lock should greet without waiting for mouse input");
        Session(o,7502,locked:false);Tick(o,10);
        Check(Pose(o)!="wave"&&Words(o)=="","duplicate welcome");
        Session(o,7512,locked:true,displayOn:false);
        Tick(o,360,360);Session(o,7872,locked:false);Tick(o,10);
        Check(Words(o)=="","greeted before display woke");
        Session(o,7882,displayOn:true);Tick(o,.1);
        Check(Pose(o)=="wave"&&Words(o)!="","missed welcome after display woke");
        Console.WriteLine("Lock 299s / 300s | short silent, long greets once | both display orders, repeated events, off-only 2h OK");

        o=Reading(45,90,1);Call(o,"Act","sleep");
        Tick(o,121,7200);Tick(o,.1);
        Check(Pose(o)!="sleep"&&Pose(o)!="wave"&&Words(o)=="","own sleep counted as absence");
        Call(o,"Act","nap");Session(o,122,locked:true);
        Tick(o,600,600);Session(o,722,locked:false);Tick(o,10);
        Check(Pose(o)=="sleep"&&Words(o)=="","unlock interrupted manual nap");
        Call(o,"Act","wake");Tick(o,10);
        Check(Pose(o)!="wave"&&Words(o)=="","delayed welcome after nap");
        Call(o,"Focus",5);Session(o,743,locked:true);Tick(o,400,400);
        Check(Words(o)=="","focus interrupted lock");
        Session(o,1143,locked:false);Tick(o,.1,400);
        Check(Pose(o)=="offer"&&Words(o)!="","unlock displaced focus completion");
        Tick(o,10);Check(Pose(o)!="wave"&&Words(o)=="","greeting after focus");
        Call(o,"Focus",5);Tick(o,300,300);
        Check(Pose(o)=="offer"&&Words(o)!="","focus needs input during reading");
        Console.WriteLine("Sleep, manual nap, focus while locked and focus while reading OK");
    }
    static string Send(object o,string s){
        Check(!Read<bool>(o,"Online")&&!Read<bool>(o,"HasKey"),"offline only");
        var reply=((Task<string>)Call(o,"ReplyAsync",s)).GetAwaiter().GetResult();
        Console.WriteLine(s+"  ->  "+reply);
        return reply;
    }
    static void PreviousDay(object o){
        // Age only the synthetic session. Reopen via the normal JSON store.
        object state=Read<object>(o,"state");
        Set(state,"Met",DateTime.Today.AddDays(-1));
        foreach(string k in new[]{"Lines","Notes","Journal"}){
            string key=k=="Journal"?"Date":"Time";
            foreach(object item in Read<IEnumerable>(state,k))Set(item,key,Read<DateTime>(item,key).AddDays(-1));
        }
        Call(o,"Commit",true);
    }
    static void ConnectCare(object o,object store){
        if(Has(o,"Yesterday"))Set(o,"Yesterday",Read<string>(store,"YesterdayMood"));
        else {
            // PreviousDay uses yesterday relative to the test machine. Replay
            // the same morning hour against that day on the current build.
            TimeSpan hour=Read<Func<DateTime>>(o,"Clock")().TimeOfDay;
            Set(o,"Clock",(Func<DateTime>)(()=>DateTime.Today+hour));
            Call(store,"ConnectCare",o);
        }
    }
    static void SecondMorning(){
        // Fresh fictional branch: tell her we are feeling better *before* the
        // first care bubble. Do not reset Life or the daily flags in between.
        var store=Make("ChatStore",Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")));
        Call(store,"SetProfile","阿梨","爱喝茶");
        Send(store,"今天有点累。");PreviousDay(store);
        var o=NewLife();ConnectCare(o,store);
        Call(o,"Greet");
        for(int i=1;i<=100;i++){
            if(i==6){
                string input="今天已经好多了。";
                string answer=Send(store,input);
                Call(o,"ReactToMessage",input);Call(o,"Reply",answer);
                ConnectCare(o,store);
            }
            Tick(o,1,(uint)Math.Max(0,i-6));
            if(i==6||i==31||i==32||i==45||i==99)Describe(i+"s | early resolution",o);
        }
        var saved=new Dictionary<string,string>();
        Call(o,"Save",saved);
        var restarted=Make("Life",saved);
        Set(restarted,"Clock",Read<Func<DateTime>>(o,"Clock"));ConnectCare(restarted,store);
        int repeated=0;
        for(int i=1;i<=260;i++){Tick(restarted,1,(uint)(i%125));if(Words(restarted).Contains("昨天"))repeated++;}
        Console.WriteLine("Same-day restart with saved settings | follow-up seconds "+repeated);
        if(!Has(restarted,"Yesterday"))Check(repeated==0,"renewed concern after recovery");
    }
    static void OngoingDay(){
        // What happens *during* a long uninterrupted stretch of work?
        var o=NewLife(9);
        int seconds=0,walk=0,reading=0;
        for(int i=1;i<=1800;i++){
            Tick(o,1);
            if(Words(o).Length>0)seconds++;
            if(Pose(o)=="walk")walk++;
            if(Pose(o)=="read")reading++;
        }
        Console.WriteLine("Typing 30 min | speaking {0}s | walking {1}s | reading {2}s | end {3}",seconds,walk,reading,Pose(o));
        for(int i=1;i<=90;i++){
            string previous=Pose(o);Tick(o,1,(uint)i);
            if(previous!=Pose(o)||i==1)Describe("idle +"+i+"s",o);
        }
        var q=NewLife(9);Call(q,"Act","read");
        for(int i=0;i<5;i++){
            TouchLife(q);Describe("book +"+(i*21)+"s",q);
            for(int j=1;j<=21;j++)Tick(q,1,(uint)j);
        }
    }
    // Historical releases exposed only the original location-based API.
    static void TouchLife(object o,bool stroke=false){
        if(baseline&&o.GetType().GetMethod("Pat",flags)==null)Call(o,"Touch",stroke?"head":"book");
        else if(stroke)Call(o,"Pat");
        else Call(o,"Tap",false);
    }
    static void PauseSurvey(){
        const int seeds=32;
        int preempt=0,moves=0,reading=0,workTalk=0,quietMoves=0;
        var raw=new List<string>{"seed,follow_up_during_typing,pose_before_pause,pause_at_4s,focus_pause_at_4s"};
        var store=Make("ChatStore",Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")));
        Send(store,"今天有点累。");PreviousDay(store);
        for(int i=0;i<seeds;i++){
            var yesterday=NewLife();
            Set(yesterday,"rng",new Random(7740+i));
            ConnectCare(yesterday,store);
            for(int sec=0;sec<32;sec++)Tick(yesterday,1);
            bool prompt=Words(yesterday).Contains("昨天");
            if(prompt)preempt++;
            var o=NewLife();
            Set(o,"rng",new Random(4630+i));
            Call(o,"Configure",new Dictionary<string,string>());
            for(int sec=0;sec<1800;sec++){Tick(o,1);if(Words(o)!="")workTalk++;}
            string before=Pose(o);if(before=="read")reading++;
            for(int j=1;j<=4;j++)Tick(o,1,(uint)j);
            if(Pose(o)=="walk")moves++;
            var focus=NewLife();Call(focus,"Focus",45);
            for(int sec=0;sec<1800;sec++)Tick(focus,1);
            for(int j=1;j<=4;j++)Tick(focus,1,(uint)j);
            if(Pose(focus)=="walk")quietMoves++;
            raw.Add(i+","+(prompt?1:0)+","+before+","+Pose(o)+","+Pose(focus));
        }
        File.WriteAllLines("pause-survey.csv",raw);
        Console.WriteLine("Pause survey | {0} schedules, yesterday follow-up while typing {1}, fresh profiles speaking {2}s, pre-pause reading {3}, walked within 4s of stopping {4}, focus control walks {5}",seeds,preempt,workTalk,reading,moves,quietMoves);
    }
    // Measure visible speech against simulated active seconds. A bubble that
    // stays on screen for several seconds is still a single response.
    static void ShortReply(string answer,string label){
        Check(answer.Length>0&&answer.Length<=25,label+" needs one brief reply");
    }
    static void StayQuiet(object o,int seconds,string label){
        string initial=Words(o);
        for(int i=1;i<=seconds;i++){
            Tick(o,1,5);
            string words=Words(o);
            if(words=="")initial="";
            else Check(i<8&&words==initial,label+" interrupted at "+i+"s: "+words);
        }
    }
    static int NextCare(object o,int min,int max){
        bool clear=Words(o)=="";
        for(int i=1;i<=max;i++){
            Tick(o,1,5);
            if(Words(o)=="")clear=true;
            else if(clear){
                Check(i>=min,"care too soon: "+i+"s, minimum "+min);
                return i;
            }
        }
        throw new InvalidOperationException("no care within "+max+"s");
    }
    static void WithYesterday(object o){
        var store=Make("ChatStore",Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")));
        Send(store,"今天有点累。");PreviousDay(store);
        ConnectCare(o,store);
    }
    static void CareIntervals(){
        var startup=NewLife(12,3);
        WithYesterday(startup);
        Call(startup,"Greet");ShortReply(Words(startup),"greeting");
        StayQuiet(startup,120,"stacked greetings on launch");
        for(int level=1;level<=3;level++){
            int min=new[]{0,30,15,6}[level]*60,max=new[]{0,60,30,14}[level]*60;
            object o=NewLife(9,level);

            foreach(string s in new[]{"他说先别打扰我","不要开启安静模式","如果我说「别说话」呢","我不想安静"})
                Call(o,"ReactToMessage",s);
            var gaps=new List<int>{NextCare(o,min,max)};
            // A scheduled greeting must not break through the cooldown.
            WithYesterday(o);
            for(int n=1;n<=3;n++)gaps.Add(NextCare(o,gaps[n-1]+1,4*max));
            TouchLife(o);
            int touch=NextCare(o,min,max);
            Call(o,"ReactToMessage","你好");Call(o,"Reply","嗯。");
            int chat=NextCare(o,min,max);
            Console.WriteLine("Care {0} | gaps {1}s | after tap {2}s | after chat {3}s",level,string.Join(", ",gaps),touch,chat);
        }
    }
    static void SendMode(Window panel,object store,object o,string input){
        int before=Read<IList>(store,"History").Count;
        Call(panel,"Send",input);
        var frame=new DispatcherFrame();
        panel.Dispatcher.BeginInvoke(DispatcherPriority.SystemIdle,new Action(()=>frame.Continue=false));
        Dispatcher.PushFrame(frame);
        var history=Read<IList>(store,"History");
        Check(history.Count==before+2&&!Read<bool>(history[before+1],"IsUser"),"wrong reply count for "+input);
        ShortReply(Read<string>(history[before+1],"Text"),input);
        Check(panel.IsVisible&&Words(o)=="","duplicate desktop reply for "+input);
    }
    static void QuietRequests(){
        string dir=Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N"));
        var store=Make("ChatStore",dir);
        Call(store,"SetProfile","小满","");
        // Use the real Send callbacks, without activating a window or opening
        // a real profile. A visible thread already contains the confirmation.
        var desktop=(Window)Make("Pet",true);
        Set(desktop,"store",store);
        var o=Read<object>(desktop,"life");
        Call(o,"Configure",new Dictionary<string,string>{{"talk","3"}});
        Set(o,"Remind",false);
        Set(o,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,12,0,0)));
        Call(desktop,"EnsureChat");
        var panel=Read<Window>(desktop,"chat");
        try{
            panel.Opacity=0;panel.ShowActivated=false;
            Call(panel,"Navigate","chat");panel.Show();
            SendMode(panel,store,o,"进入安静模式");
            SendMode(panel,store,o,"退出安静模式");
            SendMode(panel,store,o,"一起专注二十五分钟");
            SendMode(panel,store,o,"结束专注");
            SendMode(panel,store,o,"一起专注一分钟");
            SendMode(panel,store,o,"先别打扰我");
        }finally{desktop.Close();}
        StayQuiet(o,120,"focus expiry in quiet");
        TouchLife(o);ShortReply(Words(o),"direct tap");
        foreach(string s in new[]{"我回来了","不要退出安静模式","她说可以说话了","我没有说结束安静","你好"})
            Call(o,"ReactToMessage",s);
        Call(o,"Reply",Send(store,"你好"));
        StayQuiet(o,7200,"quiet after interaction");
        Call(o,"ReactToMessage","一起专注十五分钟");ShortReply(Words(o),"manual focus");
        Tick(o,10,5);
        Call(o,"ReactToMessage","结束专注");ShortReply(Words(o),"manual stop");
        var cfg=new Dictionary<string,string>();
        Call(o,"Save",cfg);
        o=Make("Life",cfg);
        Set(o,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,12,0,0)));
        WithYesterday(o);
        Call(o,"Greet");Check(Words(o)=="","quiet restart greeting");
        StayQuiet(o,3600,"quiet after restart");

        Call(o,"ReactToMessage","丽，请退出安静模式吧。");ShortReply(Words(o),"exit quiet");
        int resumed=NextCare(o,6*60,14*60);
        o=NewLife(9,0);
        Call(o,"ReactToMessage","可以说话了");ShortReply(Words(o),"legacy quiet exit");
        NextCare(o,30*60,60*60);
        Console.WriteLine("Quiet | one reply, timer, tap, conversation, restart, explicit exit OK | restored after {0}s",resumed);
    }
    static void QuietWork(){
        var o=Make("Life",new Dictionary<string,string>{{"talk","2"},{"RestMinutes","1"},{"WaterMinutes","2"},{"Remind","1"}});
        Set(o,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,9,0,0)));
        Tick(o,40,5);
        Call(o,"ReactToMessage","丽，先别打扰我，好吗？");ShortReply(Words(o),"polite quiet");
        StayQuiet(o,10,"before focus");
        Call(o,"Focus",1);Tick(o,60,0,true);Tick(o,0);
        Check(Words(o)=="","automatic focus exit while quiet");
        Set(o,"Talking",true);
        StayQuiet(o,9,"rest not due yet");
        Tick(o,1,5);Check(Pose(o)=="stretch"&&Card(o,"Rest")&&Words(o)=="","rest lost after focus");
        Set(o,"Talking",false);
        StayQuiet(o,59,"water not due yet");
        Tick(o,1,5);Check(Pose(o)=="offer"&&Card(o,"Water")&&Words(o)=="","water lost in quiet");
        Console.WriteLine("Quiet | existing rest and water schedule continued after hidden focus timer");
    }
    static void Run(){
        string dir=Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N"));
        object store=Make("ChatStore",dir);
        Check(Read<bool>(store,"FirstRun"),"fresh");
        Call(store,"SetProfile","小满","喜欢雨声");
        Send(store,"记住，我喜欢桂花乌龙。");
        Send(store,"今天有点累。");
        Send(store,"先陪我工作吧。");
        Call(store,"Record","book");
        PreviousDay(store);
        store=Make("ChatStore",dir);
        string mood=Read<string>(store,"YesterdayMood");
        Console.WriteLine("Restart | day "+Read<int>(store,"Days")+" | "+Read<string>(store,"Nickname")+" | "+mood);
        Check(mood=="累"&&Read<int>(store,"Days")==2,"overnight");
        object o=NewLife();
        ConnectCare(o,store);Set(o,"Nick",Read<string>(store,"Nickname"));
        Call(o,"Greet");Describe("00s | open desktop",o);
        for(int i=1;i<=90;i++){
            Tick(o,1);
            if(i==32||i==36||i==40||i==90)Describe(i+"s | uninterrupted typing",o);
        }
        Send(store,"早安");
        Send(store,"今天已经好多了。");
        string preference=Send(store,"你还记得我喜欢什么吗？");
        Check(preference.Contains("桂花乌龙"),"lost preference");
        o=NewLife();ConnectCare(o,store);
        for(int i=1;i<=32;i++)Tick(o,1,(uint)i);
        Describe("32s | after saying I'm better, fresh session",o);
        Send(store,"以后叫我阿梨。");
        store=Make("ChatStore",dir);
        Send(store,"我是谁？");
        foreach(object d in Read<IEnumerable>(store,"Diary"))Console.WriteLine("Diary | "+Read<string>(d,"Text"));
        o=NewLife();ConnectCare(o,store);
        Call(o,"ReactToMessage","先别说话");Describe("先别说话",o);
        Call(o,"ReactToMessage","别打扰我");Describe("别打扰我",o);
        Call(o,"Reply","好。");
        for(int i=1;i<=96;i++){
            Tick(o,1,(uint)i);
            if(i==74||i==75||i==81||i==95)Describe(i+"s | asked for quiet",o);
        }
        o=NewLife(12,0);
        int alerts=0,changes=0,reads=0,walks=0;
        for(int i=1;i<=3600;i++){
            string before=Pose(o);
            Tick(o,1,(uint)(i%60));
            if(Pose(o)!=before){
                if(i<130)Describe(i+"s | quiet",o);
                changes++;
                if(Pose(o)=="walk")walks++;
                if(Pose(o)=="read")reads++;
            }
            if(Words(o).Length>0)alerts++;
        }
        Console.WriteLine("Quiet hour | speech seconds "+alerts+", changes "+changes+", walks "+walks+", reading "+reads);
        Check(alerts==0&&walks==0,"unexpected speech or movement");
        o=NewLife();Call(o,"Act","read");
        for(int i=0;i<7;i++){TouchLife(o,true);Describe("stroke "+(i+1),o);Tick(o,1);}
        TouchLife(o);Describe("tap book",o);
        Check(Pose(o)=="read","book interrupted");
        for(int i=1;i<=301;i++)Tick(o,1,(uint)i);
        Describe("301s without input",o);Tick(o,.1);Describe("first input",o);
        if(!baseline)Check(Pose(o)!="wave"&&Words(o)=="","welcome on mouse movement");
        Call(o,"Focus",15);Describe("requested 15min",o);
        for(int i=1;i<900;i++)Tick(o,1);
        Describe("899s",o);Tick(o,2,0,true);Describe("901s | full screen",o);
        Tick(o,.08);Describe("full screen ended",o);Check(Pose(o)=="offer","lost reminder");
        if(!baseline)ShortReply(Words(o),"automatic focus exit");
        o=NewLife();ConnectCare(o,store);
        for(int i=1;i<=260;i++){
            Tick(o,1,(uint)(i%115));
            if(i==32||i==38||i==45||i==92||i==185||i==260)Describe(i+"s | no response",o);
        }
        SecondMorning();
        OngoingDay();
        PauseSurvey();
        LongReading();
        if(!baseline){LockAndDisplay();DailyRhythm();ManualWatch();AutomaticWatch();QuietRequests();QuietWork();CareIntervals();}
        Console.WriteLine("Offline-only. No system date changes, real desktop preferences or personal files.");
    }
}
