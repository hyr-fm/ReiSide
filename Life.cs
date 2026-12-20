using System;
using System.Collections.Generic;
using System.Globalization;

// All timers use active elapsed time. Only dated rituals consult local wall time.
internal sealed partial class Life
{
    public bool Roam=true,Remind=true,Napping;
    public bool Talking;
    public int RestMinutes=45,WaterMinutes=90,Talk=1,MinWalk=10,MaxWalk=20,MinSpan=Trail.DefaultMinSeconds,MaxSpan=Trail.DefaultMaxSeconds;
    public double Affection {get;private set;}
    public string Nick="",Yesterday="";
    public int Days=1;
    public string Bubble {get;private set;}
    public string Pose {get{return Napping||away?"sleep":temporary=="walk"&&!Roam?usual:temporary??usual;}}
    public double Remaining {get{return Math.Max(0,actionLeft);}}
    public int Generation {get;private set;}
    public Action<string> Record=delegate{};
    public Func<DateTime> Clock=()=>DateTime.Now;
    readonly Random rng=new Random();
    string usual="desk",temporary,lastLine="";
    double postureLeft,strollLeft,actionLeft,bubbleLeft,restElapsed,waterElapsed,talkLeft,checkLeft,active,
        lastTouch=-100,lastMeal=-100,lastBond=-100,lastGesture=-100,lastIdle=-10,busyFor,busyCooldown,ignoreTime;
    int streak,meals,ignored,spoken;
    bool away;
    readonly Dictionary<string,string> dates=new Dictionary<string,string>();
    static readonly string[] rituals={"morning","lunch","home","night","anniv","yesterday"};
    public Life(Dictionary<string,string> data){
        Roam=Flag(data,"Roam",true);Remind=Flag(data,"Remind",true);Napping=Flag(data,"Napping",false);
        RestMinutes=Number(data,"RestMinutes",45,1,240);WaterMinutes=Number(data,"WaterMinutes",90,1,240);
        foreach(string key in rituals)dates[key]=Value(data,"date_"+key);
        double score;
        if(double.TryParse(Value(data,"Affection"),NumberStyles.Float,CultureInfo.InvariantCulture,out score)&&!double.IsNaN(score))
            Affection=Math.Max(0,Math.Min(100,score));
        Bubble="";postureLeft=rng.Next(90,181);checkLeft=32;Configure(data);
    }
    public static string Value(Dictionary<string,string> d,string k){string v;return d!=null&&d.TryGetValue(k,out v)?v:"";}
    public static int Number(Dictionary<string,string> d,string k,int fallback,int min,int max){
        int n;return int.TryParse(Value(d,k),out n)?Math.Max(min,Math.Min(max,n)):fallback;
    }
    static bool Flag(Dictionary<string,string> d,string k,bool def){
        string s=Value(d,k);bool b;
        return s=="1"||s=="0"?s=="1":bool.TryParse(s,out b)?b:def;
    }
    public void Configure(Dictionary<string,string> d){
        Talk=Number(d,"talk",1,0,3);
        MinWalk=Number(d,"walkMin",10,1,120);MaxWalk=Math.Max(MinWalk,Number(d,"walkMax",20,1,120));
        MinSpan=Number(d,"spanMin",Trail.DefaultMinSeconds,10,180);MaxSpan=Math.Max(MinSpan,Number(d,"spanMax",Trail.DefaultMaxSeconds,10,180));
        ResetStroll();ResetTalk();
    }
    public void Greet(){
        if(Napping||Talk==0)return;
        var now=Clock();
        string text=now.Hour<5?"夜深了。我陪你一会儿。":now.Hour<12?"早。今天也慢慢来。":now.Hour<18?"……我在这里。":"晚上好。今天辛苦了。";
        Say(Address(text));
    }
    public void Save(Dictionary<string,string> d){
        d["Roam"]=Roam.ToString();d["Remind"]=Remind.ToString();
        d["RestMinutes"]=RestMinutes.ToString();d["WaterMinutes"]=WaterMinutes.ToString();
        d["Affection"]=Affection.ToString("R",CultureInfo.InvariantCulture);d["Napping"]=Napping.ToString();
        foreach(string key in rituals)d["date_"+key]=dates[key];
    }
    string Address(string line){return string.IsNullOrWhiteSpace(Nick)?line:Nick+"，"+line;}
    void Say(string line){
        Bubble=line??"";bubbleLeft=Bubble.Length>16?7:Bubble.Length>8?5.5:3.6;
        if(Bubble.Length>0)lastLine=Bubble;
    }
    public void ClearBubble(){Say("");}
    string Pick(params string[] options){
        int i=rng.Next(options.Length);
        if(options[i]==lastLine)i=(i+1)%options.Length;
        return options[i];
    }
    void ResetStroll(){strollLeft=rng.Next(MinWalk*60,MaxWalk*60+1);}
    void ResetTalk(){
        int min=new[]{60,30,15,6}[Talk],max=new[]{90,60,30,14}[Talk];
        talkLeft=rng.Next(min*60,max*60)*(1+Math.Min(3,ignored)*.65);
    }
    void Play(string pose,double seconds){
        temporary=pose;actionLeft=seconds;Generation++;
    }
    void Bond(double n){
        if(active-lastBond<6)return;
        Affection=Math.Min(100,Affection+n);lastBond=active;
    }
    public void ResetBond(){
        Affection=0;lastBond=lastTouch=lastMeal=-100;ignored=streak=meals=0;
        Nick=Yesterday="";lastMood="calm";Days=1;temporary=null;usual="desk";FocusLeft=0;focusDue=false;Say("");
        foreach(string k in rituals)dates[k]="";
    }
    public void Reconnect(){ignoreTime=0;ignored=0;lastGesture=active;ResetTalk();}
    public void Reply(string text){
        Reconnect();Bond(.5);Say(text);
    }
    // Tone can change a later reply, never the pose the user was watching.
    string lastMood="calm";
    public void Emotion(string mood){lastMood=mood??"calm";}
    // Only the user's own words can cue a gesture. Replies never execute commands.
    public void ReactToMessage(string text){
        if(Napping||away||string.IsNullOrWhiteSpace(text)||text.Length>85)return;
        RequestedAction(text);
    }
    // Allow a normal reply to finish before any idle pose change. The character
    // keeps reading, resting, or following her existing route during a touch.
    public void Touch(string zone){
        Reconnect();
        if(Napping||away||Pose=="sleep"){Say("……嗯。我还在。");return;}
        postureLeft=Math.Max(postureLeft,12);
        strollLeft=Math.Max(strollLeft,12);
        if(zone=="book"){
            Say(Pick("雨停了，猫还在檐下。","要一起看吗？我读慢一点。","这句话我很喜欢。明天也有明天的风。","这一页，我想念给你听。"));
            Record("book");return;
        }
        if(zone=="cup"){
            Say(Pick("你也喝点水吧。","和我一起喝一口吗？","还温着。"));Record("drink");return;
        }
        if(zone=="shoulder"){
            Say(Pick("叫我吗？","嗯，我在听。","有事情想告诉我？","……我在这里。"));Bond(.5);Record("touch");return;
        }
        if(zone=="hand"||zone=="hold"){
            Say(zone=="hold"?Pick("……很暖。","陪你待一会儿。","嗯。慢慢来。"):Pick("手有些凉吗？","……嗯。","你也歇一会儿吧。"));
            Bond(1);Record("touch");return;
        }
        streak=active-lastTouch>11?1:streak+1;lastTouch=active;Bond(1);
        int trust=Affection<8?0:Affection<22?1:Affection<45?2:Affection<75?3:4;
        string line;
        switch(streak){
            case 1:
                line=lastMood=="concern"?"……好一点了吗？":Pick("嗯？","……怎么了？","我在。",new[]{"你好。","又是你啊。","你回来了。","陪我一会儿吗？","看到你，就安心了。"}[trust]);break;
            case 2:line=Pick("是想说点什么吗？","……又碰了一下。","头发翘起来了吗？");break;
            case 3:line=Pick("嗯。很轻。","这样就好。","有点暖。");break;
            case 4:line=Pick("有点痒。","脸……好像有点热。","……头发会乱的。");break;
            case 5:line=Pick("还要继续吗？","……好像习惯了。","今天也辛苦了。");break;
            case 6:line=Pick("……不用急着说话。","想安静地待一会儿吗？","你的手很暖。");break;
            case 7:line="安心一点了吗？我还在。";break;
            default:line=Pick("……嗯。","慢慢来就好。","我听着呢。","我会陪着你。","今天过得怎么样？");break;
        }
        if(trust>=2&&streak==3)line=trust==2?"……这样，好像也不错。":trust==3?"今天……也会陪着我吗？":"你在这里，我就很安心。";
        Say(line);Record("pat");
    }
    public void Act(string a){
        if(a=="pat"){Touch("head");return;}
        Reconnect();
        if(a=="nap"){FocusLeft=0;focusDue=false;Napping=true;temporary=null;restElapsed=waterElapsed=0;Say("……晚安。");return;}
        if(a=="wake"||a=="auto"){
            bool waking=Pose=="sleep";Napping=away=false;temporary=null;usual="desk";postureLeft=rng.Next(90,181);
            ResetStroll();Say(waking?"……醒了。你还在呀。":"");return;
        }
        if(Napping)return;
        away=false;
        switch(a){
            case "stand":case "desk":case "knees":case "read":
                usual=a;temporary=null;postureLeft=rng.Next(180,301);strollLeft=Math.Max(strollLeft,postureLeft);Say("");break;
            case "walk":if(Roam)StartWalk();break;
            case "settle":SitHere();break;
            case "sleep":Play("sleep",120);Say("……休息一会儿。");break;
            case "stretch":Play(a,5);Say("一起伸个懒腰吧。");break;
            case "drink":Play(a,7);Say("你也喝点水吧。");Record(a);break;
            case "eat":
                meals=active-lastMeal<80?meals+1:1;lastMeal=active;
                if(meals>2){Play("shy",5);Say(Pick("已经吃饱了。下一个留给你。","……真的装不下了。","先帮我留到明天吧。"));break;}
                Play(a,7);Bond(2);Say(meals==2?"最后一个，分你一半。":Affection>=30?"一起吃吧。":"……谢谢。");Record(a);break;
            case "wave":Play("wave",4);Say("我在这里。");break;
            case "drawing":Play(a,8);Say("送你。今天画的小猫。");Record("drawing");break;
            case "pillow":Play(a,20);Say("……我陪你。");break;
            case "goodbye":Play("wave",3);Say("下次见。路上小心。");break;
        }
    }
    void StartWalk(){
        Play("walk",rng.Next(MinSpan,MaxSpan+1));ResetStroll();Say("");Record("walk");
    }
    public void SettleWalk(){
        if(temporary!="walk")return;
        int pick=rng.Next(10);
        usual=Focusing?"read":pick<5?"desk":pick<8?"read":"knees";
        postureLeft=rng.Next(135,241);
        temporary=null;actionLeft=0;Generation++;ResetStroll();
    }
    void SitHere(){
        usual="desk";postureLeft=180;ResetStroll();Play("desk",3);
        Say("……那就坐在这里吧。");
    }
    void NextPosture(){
        string next;
        do{int r=rng.Next(10);next=r<4?"desk":r<7?"read":r<9?"knees":"stand";}while(next==usual);
        usual=next;postureLeft=rng.Next(95,226);
    }
    bool Once(string key,DateTime date){
        string day=date.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
        if(dates[key]==day)return false;dates[key]=day;return true;
    }
    void Proactive(string pose,string words,int seconds){
        Play(pose,seconds);if(Talk!=0){Say(words);ignoreTime=60;spoken++;}
        ResetTalk();
    }
    bool Ritual(DateTime now){
        int hour=now.Hour;
        if((Days==7||Days==30||Days==100||Days>0&&Days%365==0)&&Once("anniv",now)){
            Proactive("flowers","第 "+Days+" 天了。花是给你的。",10);return true;
        }
        if(hour>=11&&hour<14&&Once("lunch",now)){
            Proactive("eat","午饭时间到了。要分你一半吗？",10);return true;}
        if(hour>=18&&hour<21&&Once("home",now)){
            Proactive("wave",Address("今天辛苦了。可以歇歇了。"),7);return true;}
        if((hour>=23||hour<5)&&Once("night",now.AddHours(-5))){
            Proactive("pillow","还在忙吗？我抱着枕头陪你。",65);return true;}
        if(Yesterday=="累"&&Once("yesterday",now)){
            Proactive("listen","昨天你说有些累。今天好些了吗？",7);return true;}
        return false;
    }
    public void Tick(double dt,uint idle,bool paused){
        if(dt<0||double.IsNaN(dt)||double.IsInfinity(dt))dt=0;
        // Focus is a timer explicitly requested by the user. It still counts
        // while hidden. A full-screen app never gets interrupted by the result.
        if(Focusing){FocusLeft=Math.Max(0,FocusLeft-dt);if(!Focusing)focusDue=true;}
        if(paused)return;
        active+=dt;
        bubbleLeft-=dt;if(bubbleLeft<=0)Bubble="";
        if(Napping)return;
        if(focusDue&&idle<60){FinishFocus();return;}
        if(Focusing||focusDue){
            actionLeft-=dt;
            if(temporary=="walk"&&(actionLeft<=0||!Roam))SettleWalk();
            if(actionLeft<=0)temporary=null;
            return;
        }
        if(idle>=300){
            away=true;temporary=null;restElapsed=waterElapsed=0;Bubble="";busyFor=0;return;
        }
        if(away){
            away=false;usual="desk";postureLeft=120;ResetStroll();Record("welcome");
            Proactive("wave",Address("欢迎回来。"),5);return;
        }
        if(ignoreTime>0&&(ignoreTime-=dt)<=0){ignored++;ResetTalk();}
        actionLeft-=dt;
        if(temporary=="walk"&&(actionLeft<=0||!Roam))SettleWalk();
        if(actionLeft<=0)temporary=null;
        if(Remind){restElapsed+=dt;waterElapsed+=dt;}else{restElapsed=waterElapsed=0;}
        postureLeft-=dt;if(Roam)strollLeft-=dt;
        talkLeft-=dt;checkLeft-=dt;busyCooldown-=dt;
        if(idle==0)lastIdle=active;
        busyFor=active-lastIdle>3?0:busyFor+dt;
        if(temporary!=null||Talking||active-lastGesture<8&&Bubble.Length>0)return;
        double rest=60*Math.Max(1,RestMinutes),water=60*Math.Max(1,WaterMinutes);
        bool takeBreak=restElapsed>=rest,drink=waterElapsed>=water;
        if(takeBreak||drink){
            if(takeBreak)restElapsed%=rest;if(drink)waterElapsed%=water;
            Play(drink?"offer":"stretch",7);
            Say(drink?(takeBreak?"喝口水，也休息一下吧。":"水，记得喝。"):"……休息一下吧。");return;
        }
        if(busyFor>35){
            if(busyCooldown<=0){usual="read";postureLeft=180;busyCooldown=240;}
            return;
        }
        if(checkLeft<=0&&Bubble==""&&active-lastGesture>15){
            checkLeft=60;
            if(Ritual(Clock()))return;
        }
        if(talkLeft<=0 && Talk>0 && idle<120){
            if(Affection>=8 && spoken%4==2)Proactive("drawing","我画了一只猫。想送给你。",9);
            else if(Affection>=22 && spoken%5==3)Proactive("flowers","刚才，想到了你。",7);
            else{
                var poses=new[]{"look","tilt","offer","smile","listen","wave","yawn"};
                var lines=new[]{"你忙吧。我在。","今天过得怎么样？","温水放在这里了。","刚刚听见风了。","如果想说什么，我会听。","……我还在这里。","眼睛累了吗？看看远处吧。"};
                int i=rng.Next(poses.Length);if(lines[i]==lastLine)i=(i+1)%poses.Length;
                Proactive(poses[i],lines[i],6);
            }
            return;
        }
        if(Roam&&strollLeft<=0){StartWalk();return;}
        if(postureLeft<=0)NextPosture();
    }
}
