using System;
using System.Collections.Generic;
using System.Text;

// These partials only exist in the standalone test build. No window or user data
// is opened. Exercise the actual UI mood mapper and the actual Life scheduler.
internal sealed partial class ChatWindow {
    internal static string MoodForTest(string text) { return Mood(text); }
}
internal sealed partial class Life {
    internal int TouchNumberForTest { get { return streak; } }
}

internal static class TouchProbe {
    static int checks, clicks, chats, sequences;
    static readonly string[] zones={"head","shoulder","hand","book","cup","hold"};
    static readonly string[] poses={"read","walk","desk","stand","knees"};
    static void Verify(bool ok,string description) {
        ++checks;
        if (!ok) throw new InvalidOperationException(description);
    }
    static Life SetUp(string pose, int affection) {
        var data=new Dictionary<string,string> {
            {"spanMin","120"}, {"spanMax","120"}, {"Affection",affection.ToString()},
            {"Remind","false"}, {"talk","0"}
        };
        var l=new Life(data);
        l.Clock=()=>new DateTime(2026,11,16,10,10,0);
        if (pose=="offer") l.ReactToMessage("一起喝水吧");
        else l.Act(pose);
        Verify(l.Pose==pose,"setup "+pose);
        return l;
    }
    static void Stable(Life l,string pose,int generation,double remaining,string key) {
        string prefix=pose+" / "+key+" ";
        Verify(l.Pose==pose,prefix+"unexpected pose "+l.Pose);
        Verify(l.Generation==generation,prefix+"animation generation changed");
        Verify(Math.Abs(l.Remaining-remaining)<1e-7,prefix+"temporary animation timer changed");
    }
    static string Click(Life l,string zone) {
        string old=l.Pose;
        int generation=l.Generation;
        double remaining=l.Remaining;
        l.ClearBubble();
        l.Touch(zone);
        Stable(l,old,generation,remaining,zone);
        Verify(!string.IsNullOrWhiteSpace(l.Bubble),old+" / "+zone+" missing bubble");
        string line=l.Bubble;
        l.Tick(.08,0,false);
        Stable(l,old,generation,Math.Max(0,remaining-.08),zone+" next tick");
        Verify(l.Bubble==line,old+" / "+zone+" bubble lost");
        clicks++;
        return line;
    }
    static void Sequence(string pose,int affection,double duration) {
        var l=SetUp(pose,affection);
        int generation=l.Generation;
        var lines=new List<string>();
        for(int i=1;i<=7;i++) {
            string line=Click(l,"head");
            Verify(l.TouchNumberForTest==i,"tap streak "+pose+" / "+i);
            Verify(!lines.Contains(line),"repeated reply "+pose+" / "+i);
            lines.Add(line);
            l.Tick(duration-.08,0,false);
        }
        Verify(l.Pose==pose && l.Generation==generation,"seven-tap chain pose "+pose);
        // No input during cooldown. Reporting idle=0 for this entire pause
        // would incorrectly simulate over 35 seconds of uninterrupted typing.
        l.Tick(12,12,false);
        Verify(l.Bubble=="",pose+" bubble timeout");
        Click(l,"head");
        Verify(l.TouchNumberForTest==1,"touch cooldown "+pose);
        Verify(l.Pose==pose && l.Generation==generation,"cooldown pose "+pose);
        if(affection==0 && duration==.8)
            Console.WriteLine(pose+" | "+string.Join(" / ",lines));
        sequences++;
    }
    static void Chat(string pose) {
        var l=SetUp(pose,30);
        int generation=l.Generation;
        l.Talking=true;
        var tones=new HashSet<string>();
        foreach(string message in new[]{"今天很开心","我好累","现在好多了","我有点难过","有点想你","你在想什么？","嗯","今天有好多事","不要牵手","谢谢","摸摸头"}) {
            double remaining=l.Remaining;
            string mood=ChatWindow.MoodForTest(message);
            tones.Add(mood);
            l.ClearBubble();
            l.Emotion(mood);
            Stable(l,pose,generation,remaining,"Emotion "+message);
            l.ReactToMessage(message);
            Stable(l,pose,generation,remaining,"ReactToMessage "+message);
            const string reply="嗯，我在听。";
            l.Reply(reply);
            Stable(l,pose,generation,remaining,"Reply "+message);
            Verify(l.Bubble==reply,pose+" reply text");
            l.Tick(.25,0,false);
            Stable(l,pose,generation,Math.Max(0,remaining-.25),"chat next tick");
            chats++;
        }
        Verify(tones.SetEquals(new[]{"happy","tired","relax","concern","shy","curious","calm"}),"mood coverage "+string.Join("/",tones));
    }
    static void BusyBoundary() {
        foreach(string pose in poses) {
            foreach(string zone in zones) {
                Life l=SetUp(pose,10);
                for(int i=0;i<349;i++) l.Tick(.1,0,false);
                Verify(l.Pose==pose,"before busy threshold "+pose);
                Click(l,zone);
                l.Tick(.1,0,false);
                Verify(l.Pose==pose && l.Bubble.Length>0,"busy threshold after click "+pose+"/"+zone+" -> "+l.Pose);
            }
            var held=SetUp(pose,10);
            for(int i=0;i<36;i++){
                Click(held,"hold");
                held.Tick(1.7,0,false);
                Verify(held.Pose==pose,"busy switch during long press "+pose);
            }
        }
        Life normal=SetUp("desk",0);
        for(int i=0;i<500;i++) normal.Tick(.1,0,false);
        Verify(normal.Pose=="read","busy switch without any touch");
    }
    static void Requests() {
        string[] neutral={
            "他说晚安","听说你会画一只猫","我刚才喝水了","为什么要喝水？","我今天去散步了",
            "我想换个地方工作","我刚刚戴上帽子了","我回来的路上下雨了","我不想坐下来",
            "如果你陪我工作呢","我刚才和朋友牵手了","我在学画只猫","请不要牵手","不要画只猫",
            "我不想说话","不要挥挥手","你为什么要歪头？","如果要转头看看呢","能不能别喝水",
            "我只是说『一起专注25分钟』","如果回到出发点会怎样","她叫我停一下","我忘记放下帽子了",
            "我摸摸头发","我不想换个地方","不要开始专注","你喝水了吗","你今天吃饭团了吗",
            "我没说要结束专注","我不想取消专注","不要结束专注","我不想结束专注","别结束专注",
            "一起专注0分钟","一起专注121分钟","一起专注三小时","你今天有点不专注了",
            "昨天我给你一个饭团","牵手是什么意思","坐下来好难","散步的时候别停","一起工作过吗",
            "我回来了之后又出门了","好久不见的朋友今天来了","请问怎样退出专注","聊聊“牵手”",
            "你能不能别把帽子摘下来？","可以不要放下帽子吗","不要回到出发点","不要散步以外的活动"
        };
        int events=0;
        foreach(string pose in poses) {
            Life l=SetUp(pose,20);
            l.DeskRequest=l.Record=delegate {events++;};
            int g=l.Generation;
            double r=l.Remaining;
            foreach(string msg in neutral) {
                l.ReactToMessage(msg);
                Stable(l,pose,g,r,msg);
                Verify(!l.Focusing && events==0,"spurious event "+msg);
            }
            if(pose!="walk") {
                foreach(string msg in new[]{"不要动","先别走","停一下","停下来","别散步了"}) {
                    l.ReactToMessage(msg);Stable(l,pose,g,r,msg);
                }
                l.Roam=false;
                foreach(string msg in new[]{"走走","换个地方","散步一会儿","丽，请你换个地方走走吧。"}) {
                    l.ReactToMessage(msg);Stable(l,pose,g,r,msg);
                    Verify(events==0,"walk disabled "+msg);
                }
            }
        }
        foreach(string stop in new[]{"先别走","不要动","停下来","停一停","丽，别走了！"}) {
            Life l=SetUp("walk",0);
            l.ReactToMessage(stop);
            Verify(l.Pose=="desk","stop while moving "+stop);
        }
        foreach(var request in new Dictionary<string,string>{
            {"晚安","pillow"},{"我回来啦！","wave"},{"请你给我画只猫","drawing"},{"丽，可以牵手吗？","hand"},
            {"能不能给我画一只小猫呀？","drawing"},{"我想和你喝水","offer"},{"一起喝水吧。","offer"},
            {"给你一个饭团","eat"},{"请你吃饭团","eat"},{"送我一朵花","flowers"},{"丽，转头看看。","aside"},
            {"转一下头","aside"},{"歪一下头","tilt"},{"可以歪歪头吗","tilt"},{"挥挥手","wave"},
            {"笑一笑","smile"},{"你能不能陪我工作？","read"},{"来这边坐坐","desk"},{"一起散散步吧","walk"},
            {"麻烦你换个地方走走，好吗？","walk"},{"散步一会儿","walk"},{"丽，陪我学习。","read"}
        }) {
            Life l=SetUp("stand",0);
            l.ReactToMessage(request.Key);
            Verify(l.Pose==request.Value && !l.Focusing,request.Key+" unexpected "+l.Pose);
        }
        foreach(var request in new Dictionary<string,string>{
            {"回到出发点","home"},{"麻烦你回到原位吧","home"},{"把帽子放下来","down"},
            {"小丽，放下帽子好吗？","down"},{"戴上帽子","up"},{"请你把帽子戴上","up"}
        }) {
            Life l=SetUp("stand",0);
            string command="";
            l.DeskRequest=x=>command+=x;
            l.ReactToMessage(request.Key);Verify(command==request.Value,request.Key);
        }
        foreach(var timer in new Dictionary<string,int>{
            {"一起专注25分钟",25},{"一起专注１５分钟",15},{"一起专注四十五分钟",45},
            {"一起专注半小时",30},{"丽，陪我学习 20 分钟吧！",20},{"一起专注一百零五分钟",105},
            {"和我一起专注半小时",30},{"开始专注",25},{"请陪我专注两小时",120}
        }) {
            Life l=SetUp("stand",0);
            l.ReactToMessage(timer.Key);
            int g=l.Generation;
            Verify(l.Pose=="read" && l.FocusLeft==timer.Value*60,timer.Key+" focus "+l.FocusLeft);
            foreach(string msg in neutral) {
                l.ReactToMessage(msg);
                Verify(l.Pose=="read" && l.Generation==g && l.FocusLeft==timer.Value*60,timer.Key+" interrupted "+msg);
            }
            l.ReactToMessage(timer.Value%2==0?"取消专注":"请结束专注。");
            Verify(!l.Focusing,"explicit stop "+timer.Key);
        }
        Console.WriteLine("Intent checks passed: "+neutral.Length+" passive phrases across 5 poses, 9 timer lengths and positive controls.");
    }
    [STAThread]
    static int Main() {
        Console.OutputEncoding=Encoding.UTF8;
        try {
            foreach(string pose in poses) {
                foreach(string zone in zones) {
                    Life l=SetUp(pose,10);
                    Click(l,zone);
                    // Companion.Service maps a held hand to "hold", while all
                    // other long presses retain the clicked zone, then repeat.
                    for(int k=0;k<2;k++){
                        l.Tick(k==0?.64:1.78,0,false);
                        Click(l,zone=="hand"?"hold":zone);
                    }
                    Verify(l.Pose==pose,"long press "+zone);
                }
                foreach(int trust in new[]{0,10,30,60,90})
                    foreach(double interval in new[]{.8,1.85,4.25}) Sequence(pose,trust,interval);
                Chat(pose);
            }
            foreach(string pose in new[]{"offer","drink","sleep"}) {
                var l=SetUp(pose,10);
                foreach(string zone in zones) Click(l,zone);
                Verify(l.Pose==pose,pose+" temporary pose stability");
            }
            var sleeping=SetUp("desk",10);
            sleeping.Act("nap");
            foreach(string zone in zones) Click(sleeping,zone);
            Verify(sleeping.Napping,"sleep interrupted");
            foreach(var pair in new Dictionary<string,string>{{"我回来啦","wave"},{"陪我工作","read"},{"牵牵手","hand"},{"给我画只猫","drawing"},{"换个地方走走","walk"},{"坐下来吧","desk"},{"歪歪头","tilt"}}) {
                Life l=SetUp("stand",0);
                l.Emotion(ChatWindow.MoodForTest(pair.Key));
                l.ReactToMessage(pair.Key);
                l.Reply("嗯。");
                Verify(l.Pose==pair.Value,"explicit request "+pair.Key);
            }
            Requests();
            BusyBoundary();
            Console.WriteLine("PASS. Assertions "+checks+", touches "+clicks+", 7-tap sequences "+sequences+", chat turns "+chats);
            return 0;
        } catch(Exception e) { Console.WriteLine("FAILED: "+e.GetType().Name+" "+e.Message);return 1; }
    }
}
