using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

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
    static void SecondMorning(){
        // Fresh fictional branch: tell her we are feeling better *before* the
        // first care bubble. Do not reset Life or the daily flags in between.
        var store=Make("ChatStore",Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")));
        Call(store,"SetProfile","阿梨","爱喝茶");
        Send(store,"今天有点累。");PreviousDay(store);
        var o=NewLife();Set(o,"Yesterday",Read<string>(store,"YesterdayMood"));
        Call(o,"Greet");
        for(int i=1;i<=100;i++){
            if(i==6){
                string input="今天已经好多了。";
                string answer=Send(store,input);
                Call(o,"ReactToMessage",input);Call(o,"Reply",answer);
                Set(o,"Yesterday",Read<string>(store,"YesterdayMood"));
            }
            Tick(o,1,(uint)Math.Max(0,i-6));
            if(i==6||i==31||i==32||i==45||i==99)Describe(i+"s | early resolution",o);
        }
        var saved=new Dictionary<string,string>();
        Call(o,"Save",saved);
        var restarted=Make("Life",saved);
        Set(restarted,"Clock",Read<Func<DateTime>>(o,"Clock"));Set(restarted,"Yesterday","累");
        int repeated=0;
        for(int i=1;i<=260;i++){Tick(restarted,1,(uint)(i%125));if(Words(restarted).Contains("昨天"))repeated++;}
        Console.WriteLine("Same-day restart with saved settings | follow-up seconds "+repeated);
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
            Call(q,"Touch","book");Describe("book +"+(i*21)+"s",q);
            for(int j=1;j<=21;j++)Tick(q,1,(uint)j);
        }
    }
    static void PauseSurvey(){
        const int seeds=32;
        int preempt=0,moves=0,reading=0,workTalk=0,quietMoves=0;
        var raw=new List<string>{"seed,follow_up_during_typing,pose_before_pause,pause_at_4s,focus_pause_at_4s"};
        for(int i=0;i<seeds;i++){
            var yesterday=NewLife();
            Set(yesterday,"rng",new Random(7740+i));
            Set(yesterday,"Yesterday","累");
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
        Set(o,"Yesterday",mood);Set(o,"Nick",Read<string>(store,"Nickname"));
        Call(o,"Greet");Describe("00s | open desktop",o);
        for(int i=1;i<=90;i++){
            Tick(o,1);
            if(i==32||i==36||i==40||i==90)Describe(i+"s | uninterrupted typing",o);
        }
        Send(store,"早安");
        Send(store,"今天已经好多了。");
        string preference=Send(store,"你还记得我喜欢什么吗？");
        Check(preference.Contains("桂花乌龙"),"lost preference");
        o=NewLife();Set(o,"Yesterday",Read<string>(store,"YesterdayMood"));
        for(int i=1;i<=32;i++)Tick(o,1,(uint)i);
        Describe("32s | after saying I'm better, fresh session",o);
        Send(store,"以后叫我阿梨。");
        store=Make("ChatStore",dir);
        Send(store,"我是谁？");
        foreach(object d in Read<IEnumerable>(store,"Diary"))Console.WriteLine("Diary | "+Read<string>(d,"Text"));
        o=NewLife();Set(o,"Yesterday",mood);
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
        Check(alerts==0,"unexpected speech");
        o=NewLife();Call(o,"Act","read");
        for(int i=0;i<7;i++){Call(o,"Touch","head");Describe("touch "+(i+1),o);Tick(o,1);}
        Call(o,"Touch","book");Describe("tap book",o);
        Check(Pose(o)=="read","book interrupted");
        for(int i=1;i<=301;i++)Tick(o,1,(uint)i);
        Describe("301s away",o);Tick(o,.1);Describe("back",o);
        Call(o,"Focus",15);Describe("requested 15min",o);
        for(int i=1;i<900;i++)Tick(o,1);
        Describe("899s",o);Tick(o,2,0,true);Describe("901s | full screen",o);
        Tick(o,.08);Describe("full screen ended",o);Check(Pose(o)=="offer","lost reminder");
        o=NewLife();Set(o,"Yesterday",mood);
        for(int i=1;i<=260;i++){
            Tick(o,1,(uint)(i%115));
            if(i==32||i==38||i==45||i==92||i==185||i==260)Describe(i+"s | no response",o);
        }
        SecondMorning();
        OngoingDay();
        PauseSurvey();
        Console.WriteLine("Offline-only. No system date changes, real desktop preferences or personal files.");
    }
}
