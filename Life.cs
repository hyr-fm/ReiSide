using System;
using System.Collections.Generic;
using System.Globalization;

// Durations use elapsed time. The schedule and rituals consult local time.
internal sealed partial class Life
{
    public bool Napping;
    public bool Talking;
    public int RestMinutes=45,WaterMinutes=90,Talk=1;
    public double Affection {get;private set;}
    public string Nick="";
    public ChatStore Care;
    public int Days=1;
    public string Bubble {get;private set;}
    public int BubbleVersion {get;private set;}
    internal readonly AppActivity Apps=new AppActivity();
    bool automaticWords;
    internal bool AppReading {get{return Apps.Read&&!manualPose&&temporary==null&&!Focusing&&!focusDue&&!Napping&&!WatchSession;}}
    enum WatchMode { Idle, Manual, Playing, Paused, Dismissed }
    WatchMode watch;
    VideoSignal video;
    bool manualBreak;
    double lastVideo;
    bool VideoPresent {get{return video==VideoSignal.Playing||video==VideoSignal.Paused;}}
    public bool Watching {get{return watch==WatchMode.Manual||watch==WatchMode.Playing;}}
    public bool WatchPaused {get{return watch==WatchMode.Paused;}}
    // Pause releases the reminder cards, not the seated companion.
    internal bool WatchSession {get{return Watching||WatchPaused;}}
    int watchLine=-1;
    public event Action WatchingChanged;
    public string Pose {
        get{
            if(WatchSession)return "knees";
            if(Napping)return "sleep";
            if(AppReading)return "read";
            return temporary??usual;
        }
    }
    public double Remaining {get{return Math.Max(0,actionLeft);}}
    public int Generation {get;private set;}
    public Action<string> Record=delegate{};
    public Func<DateTime> Clock=()=>DateTime.Now;
    readonly Random rng=new Random();
    string usual="desk",temporary,lastLine="";
    double postureLeft,actionLeft,bubbleLeft,talkLeft,checkLeft,active,
        lastTouch=-100,lastMeal=-100,lastBond=-100,lastGesture=-100;
    int streak,meals,unanswered,spoken,baseInterval,normalTalk=1;
    const double WelcomeAfterSeconds=5*60;
    double lockedAt;
    bool sessionLocked,displayOff,welcomeDue,watchFeedback;
    public bool Suspended {get{return sessionLocked||displayOff;}}
    // Each notification updates just one signal. Only a real lock/unlock
    // pair measures absence, even when the display wakes before the unlock.
    public void SetSession(bool? locked,bool? displayOn,double now){
        bool wasSuspended=Suspended;
        if(locked.HasValue&&sessionLocked!=locked.Value){
            sessionLocked=locked.Value;
            if(sessionLocked){lockedAt=now;welcomeDue=false;}
            else welcomeDue=now-lockedAt>=WelcomeAfterSeconds&&!WatchSession&&!Napping&&!Focusing&&!focusDue;
        }
        if(displayOn.HasValue)displayOff=!displayOn.Value;
        if(Suspended&&!wasSuspended){
            if(Care!=null&&Care.CarePending)Care.CancelCare();
            busyFor=0;ClearBubble();
        }
    }
    readonly Dictionary<string,string> dates=new Dictionary<string,string>();
    static readonly string[] rituals={"morning","lunch","home","night","anniv","yesterday","siesta"};
    public Life(Dictionary<string,string> data){
        Remind=Flag(data,"Remind",true);Napping=Flag(data,"Napping",false);
        RestMinutes=Number(data,"RestMinutes",45,1,240);WaterMinutes=Number(data,"WaterMinutes",90,1,240);
        foreach(string key in rituals)dates[key]=Value(data,"date_"+key);
        double score;
        if(double.TryParse(Value(data,"Affection"),NumberStyles.Float,CultureInfo.InvariantCulture,out score)&&!double.IsNaN(score))
            Affection=Math.Max(0,Math.Min(100,score));
        normalTalk=Number(data,"normalTalk",1,1,3);
        Bubble="";HoldPose("desk");checkLeft=32;Configure(data);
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
        schedule=DailySchedule.Load(d);
        int level=Number(d,"talk",Talk,0,3);
        remindWhileWatching=Flag(d,"remindWhileWatching",false);
        if(level!=Talk||unanswered==0)SetTalk(level);
    }
    public void Greet(){GreetOnLaunch(false);}
    internal bool GreetOnLaunch(bool firstMeeting){
        if(VoicePaused||Resting||Apps.BlocksGreeting)return false;
        var now=Clock();
        string text;
        if(schedule.Night.Includes(now)){text="还没休息吗？我陪你一会儿";launchCue=null;}
        else if(now.Hour>=6&&now.Hour<12){text="早安，今天也慢慢来";launchCue=LocalVoice.Morning;}
        else if(firstMeeting){text="我是"+CompanionName.Display;launchCue=LocalVoice.Name;}
        else{ text=now.Hour<18?"欢迎回来，我在这里":"欢迎回来，今天辛苦了";launchCue=LocalVoice.Welcome;}
        Say(Address(text));automaticWords=true;launchBubble=BubbleVersion;
        // Do not follow the startup greeting with a second automatic line.
        checkLeft=talkLeft;
        return launchCue!=null;
    }
    public void Save(Dictionary<string,string> d){
        d["talk"]=Talk.ToString();d["normalTalk"]=normalTalk.ToString();
        schedule.Save(d);
        d["Remind"]=Remind.ToString();
        d["remindWhileWatching"]=remindWhileWatching?"1":"0";
        d["RestMinutes"]=RestMinutes.ToString();d["WaterMinutes"]=WaterMinutes.ToString();
        d["Affection"]=Affection.ToString("R",CultureInfo.InvariantCulture);d["Napping"]=Napping.ToString();
        foreach(string key in rituals)d["date_"+key]=dates[key];
    }
    string Address(string line){return string.IsNullOrWhiteSpace(Nick)?line:Nick+"，"+line;}
    void Say(string line){
        BubbleVersion++;
        automaticWords=false;
        Bubble=DialogueText.Format(line)??"";bubbleLeft=Bubble.Length>16?7:Bubble.Length>8?5.5:3.6;
        if(Bubble.Length>0)lastLine=Bubble;
    }
    public void ClearBubble(){Say("");}
    string Pick(params string[] options){
        int i=rng.Next(options.Length);
        if(DialogueText.Format(options[i])==lastLine)i=(i+1)%options.Length;
        return options[i];
    }
    void SetTalk(int level){
        Talk=level;
        if(level!=0)normalTalk=level;
        ResetTalk();
    }
    void ResetTalk(){
        if(Care!=null&&Care.CarePending)Care.CancelCare();
        unanswered=0;
        if(Talk==0){baseInterval=0;talkLeft=double.PositiveInfinity;return;}
        int min=Talk==1?30:Talk==2?15:6,max=Talk==1?60:Talk==2?30:14;
        baseInterval=rng.Next(min*60,max*60+1);
        talkLeft=baseInterval;
    }
    void Play(string pose,double seconds){
        temporary=pose;actionLeft=seconds;Generation++;
    }
    void Bond(double n){
        if(active-lastBond<6)return;
        Affection=Math.Min(100,Affection+n);lastBond=active;
    }
    public void ResetBond(){
        Affection=0;lastBond=lastTouch=lastMeal=-100;streak=meals=0;ResetTalk();
        Nick="";lastMood="calm";Days=1;HoldPose("desk");FocusLeft=0;focusDue=false;Say("");
        foreach(string k in rituals)dates[k]="";
    }
    public void Reconnect(){welcomeDue=false;lastGesture=active;ResetTalk();}
    // Watching is a session override. Leave the user's settings and usual
    // posture live, including changes made in Options while watching.
    public void SetWatching(bool enabled){
        if(Suspended)return;
        ChangeWatch(enabled?WatchMode.Manual:VideoPresent?WatchMode.Dismissed:WatchMode.Idle);
        Reconnect();
        Say(CareRequest.WatchReply(enabled));watchFeedback=true;
    }
    public void ObserveVideo(VideoSignal signal,double now){
        if(Suspended)return;
        // An explicit exit belongs to the video that was on screen. A new
        // item may start without an intervening stop (e.g. the next tab).
        if(signal==VideoSignal.Next){
            if(watch==WatchMode.Dismissed)ChangeWatch(WatchMode.Idle);
            signal=VideoSignal.Playing;
        }
        // A player may briefly withdraw its session while seeking or buffering.
        if(signal==VideoSignal.Missing&&now-lastVideo<VideoSessions.MissingSeconds)return;
        // A manual watch outlives the player. A confirmed pause or stop can
        // still release its reminders. No signal alone is not a manual exit.
        if(watch==WatchMode.Manual){
            bool wasBreak=manualBreak;
            if(signal==VideoSignal.Playing)manualBreak=false;
            else if(video==VideoSignal.Playing&&(signal==VideoSignal.Paused||signal==VideoSignal.Ended))manualBreak=true;
            if(wasBreak!=manualBreak){
                if(watchLine==BubbleVersion)ClearBubble();
                if(WatchingChanged!=null)WatchingChanged();
            }
        }
        video=signal;
        if(VideoPresent)lastVideo=now;
        if(watch==WatchMode.Manual)return;
        if(!VideoPresent){ChangeWatch(WatchMode.Idle);return;}
        if(watch==WatchMode.Dismissed)return;
        if(signal==VideoSignal.Paused){
            if(Watching)ChangeWatch(WatchMode.Paused);
        }else if(WatchPaused||!Napping&&!Focusing&&!focusDue&&!Talking){
            ChangeWatch(WatchMode.Playing);
        }
    }
    void ChangeWatch(WatchMode next){
        if(watch==next)return;
        bool activeBefore=Watching,pausedBefore=WatchPaused;
        if(watchLine==BubbleVersion)ClearBubble();
        watch=next;
        manualBreak=false;
        if(activeBefore!=Watching){
            if(Watching&&Care!=null&&Care.CarePending)Care.CancelCare();
            StopReminderGesture();
            temporary=null;actionLeft=0;
            postureLeft=Math.Max(postureLeft,15);
            busyFor=0;
            welcomeDue=false;
            checkLeft=Math.Max(checkLeft,30);talkLeft=Math.Max(talkLeft,30);
            if(watch==WatchMode.Playing){ClearBubble();watchFeedback=false;}
        }
        if((activeBefore!=Watching||pausedBefore!=WatchPaused)&&WatchingChanged!=null)WatchingChanged();
    }
    public void Reply(string text){
        if(Suspended)return;
        Reconnect();Bond(.5);
        Say(text);
    }
    // Tone can change a later reply, never the pose the user was watching.
    string lastMood="calm";
    DateTime moodAt;
    public void Emotion(string mood){lastMood=mood??"calm";moodAt=Clock();}
    // Only the user's own words can cue a gesture. Replies never execute commands.
    public bool ReactToMessage(string text){return ReactToReply(text,null);}
    internal bool ReactToReply(string text,string reply){
        if(Suspended)return false;
        if(CareRequest.Calling(text)){Speak(LocalVoice.Name,reply);return false;}
        string command=CareRequest.Normalize(text);
        if(command=="")return false;
        var mode=CareRequest.Parse(command);
        if(mode!=null){
            if(mode.Watch.HasValue)SetWatching(mode.Watch.Value);
            else if(mode.Quiet.HasValue)Quiet(mode.Quiet.Value);
            else if(mode.Minutes>0||Focusing||focusDue)Focus(mode.Minutes);
            else Say(mode.Reply);
            return true;
        }
        if(!Napping&&!WatchSession)RequestedAction(command,reply);
        return false;
    }
    internal const string ChibiGreeting="变小了...";
    internal void ChangedToChibi(){
        if(Suspended||Pose=="sleep")return;
        Reconnect();
        Say(ChibiGreeting);
    }

    public event Action Patted;
    void RecordPat(string line){
        Record("pat");Speak(LocalVoice.Pat,line);
        if(Patted!=null)Patted();
    }
    // A menu command or a back-and-forth stroke advances the pat dialogue.
    internal void Pat(){
        if(Suspended)return;
        if(WatchSession){Tap(false);return;}
        Reconnect();
        if(Pose=="sleep"){Say("……嗯，我还在");return;}
        postureLeft=Math.Max(postureLeft,12);
        streak=active-lastTouch>11?1:streak+1;lastTouch=active;Bond(1);
        int trust=Affection<8?0:Affection<22?1:Affection<45?2:Affection<75?3:4;
        string line;
        switch(streak){
            case 1:
                line=lastMood=="concern"&&moodAt>Clock().AddHours(-2)?"……好一点了吗？":Pick("嗯？","……怎么了？","我在",new[]{"你好","又是你啊","你回来了","陪我一会儿吗？","看到你，就安心了"}[trust]);lastMood="calm";break;
            case 2:line=Pick("是想说点什么吗？","……又碰了一下","头发翘起来了吗？");break;
            case 3:line=Pick("嗯，很轻","这样就好","有点暖","……很开心");break;
            case 4:line=Pick("有点痒","脸……好像有点热","……头发会乱的");break;
            case 5:line=Pick("还要继续吗？","……好像习惯了","今天也辛苦了");break;
            case 6:line=Pick("……不用急着说话","想安静地待一会儿吗？","你的手很暖");break;
            case 7:line="安心一点了吗？我还在";break;
            default:line=Pick("……嗯","慢慢来就好","我听着呢","我会陪着你","今天过得怎么样？");break;
        }
        if(trust>=2&&streak==3)line=trust==2?"……这样，好像也不错":trust==3?"今天……也会陪着我吗？":"你在这里，我就很安心";
        if(streak==1&&line!="……好一点了吗？")
            line=VoicedLine(LocalVoice.Pat,"嗯，很轻","……很开心")??line;
        Say(line);RecordPat(Bubble);
    }
    public void Act(string a){
        if(Suspended||WatchSession)return;
        if(a=="pat"){Pat();return;}
        Reconnect();
        if(a=="nap"){
            if(Napping)return;
            FocusLeft=0;focusDue=false;Napping=true;temporary=null;RestartIntervals();
            Say("……晚安");Speak(LocalVoice.Night,Bubble);return;
        }
        if(a=="wake"||a=="auto"){
            bool waking=Resting;HoldPose("desk");Napping=false;
            Say(waking?"……醒了，你还在呀":"");return;
        }
        if(Napping)return;
        switch(a){
            case "stand":case "desk":case "knees":case "read":
                HoldPose(a,true);Say("");break;
            case "sleep":Play("sleep",120);Say("……休息一会儿");break;
            case "stretch":Play(a,5);Say("一起伸个懒腰吧");break;
            case "drink":Play(a,7);Say("你也喝点水吧");Record(a);break;
            case "eat":
                meals=active-lastMeal<80?meals+1:1;lastMeal=active;
                if(meals>2){Play("shy",5);Say(Pick("已经吃饱了，下一个留给你","……真的装不下了","先帮我留到明天吧"));break;}
                Play(a,7);Bond(2);
                Say(meals==2?"……好吃，最后一个，分你一半":Affection>=30?
                    Pick("谢谢，一起吃吧","好吃，一起吃吧"):Pick("……谢谢","给我的吗？"));
                Record(a);Speak(LocalVoice.Food,Bubble);break;
            case "wave":Play("wave",4);Say("我在这里");break;
            case "smile":Play("smile",5);Say("……给你");break;
            case "flowers":Play("flowers",8);Say("这束花，送给你");break;
            case "drawing":Play(a,8);Say("今天画的小猫，送你");Record("drawing");break;
            case "pillow":Play(a,20);Say("……我陪你");break;
            case "goodbye":case "spokenGoodbye":
                Play("wave",3);Say(a=="spokenGoodbye"?LocalVoice.FarewellCaption:"下次见，路上小心");break;
        }
    }
    void SitHere(){
        HoldPose("desk",true);Play("desk",3);
        Say("……那就坐在这里吧");
    }
    bool Once(string key,DateTime date){
        string day=date.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
        if(dates[key]==day)return false;dates[key]=day;return true;
    }
    // Scheduled small talk observes the cooldown. A real unlock has its own trigger.
    bool CanSpeakFirst {get{return Talk!=0&&(talkLeft<=0||unanswered==0&&lastGesture<0);}}
    void Proactive(string pose,string words,int seconds){
        Play(pose,seconds);
        if(!CanSpeakFirst)return;
        Say(words);
        if(pose=="listen")Speak(LocalVoice.Care,Bubble);
        automaticWords=true;WaitForNextCare();
    }
    void WaitForNextCare(){
        spoken++;
        // A reply cancels this wait via Reconnect. Use the same random draw
        // throughout an unanswered run so the next wait can never get shorter.
        unanswered=Math.Min(3,unanswered+1);
        talkLeft=baseInterval*(1+unanswered*.65);
    }
    bool Ritual(DateTime now){
        int hour=now.Hour;
        if((Days==7||Days==30||Days==100||Days>0&&Days%365==0)&&Once("anniv",now)){
            Proactive("flowers","第 "+Days+" 天了，花是给你的",10);return true;
        }
        bool lunch=schedule.Lunch.Includes(now),night=schedule.Night.Includes(now);
        if(lunch&&Once("lunch",schedule.Lunch.Day(now))){
            Proactive("eat","歇一会儿吧，饭团分你一半？",10);return true;}
        if(!lunch&&!night&&hour>=18&&hour<21&&Once("home",now)){
            Proactive("wave",Address("今天辛苦了，可以歇歇了"),7);return true;}
        if(night&&Once("night",schedule.Night.Day(now))){
            Proactive("pillow","还在忙吗？我抱着枕头陪你",65);return true;}
        return false;
    }
    public void Tick(double dt,uint idle,bool paused){
        TickDesktop(dt,idle,paused,false);
    }
    public void TickDesktop(double dt,uint idle,bool paused,bool fullscreen){
        if(dt<0||double.IsNaN(dt)||double.IsInfinity(dt))dt=0;
        if(Care!=null&&Care.CarePending&&(paused||WatchSession||Suspended||fullscreen||Talking||Talk==0||Napping||Focusing||focusDue||idle>=120))
            Care.CancelCare();
        // Focus is a timer explicitly requested by the user. It still counts
        // while hidden. A full-screen app never gets interrupted by the result.
        if(Focusing){
            FocusLeft=Math.Max(0,FocusLeft-dt);
            if(!Focusing){
                focusDue=true;
                if(paused)ClearBubble(); // The starting confirmation may be frozen.
            }
        }
        if(Suspended)return;
        // A greeting only makes sense on return. Do not queue it behind a
        // full-screen movie or a manually hidden window like a work reminder.
        bool welcome=welcomeDue;
        welcomeDue=false;
        if(paused)return;
        // Both intervals continue while watching, including hidden full screen.
        TickReminders(dt,fullscreen);
        // Let a short acknowledgement expire even if the player hides us.
        if(fullscreen&&!WatchSession&&!watchFeedback)return;
        active+=dt;
        bubbleLeft-=dt;if(bubbleLeft<=0){Bubble="";watchFeedback=false;}
        if(fullscreen||WatchSession||Napping)return;
        if(focusDue){if(!watchFeedback)FinishFocus();return;}
        if(Focusing){AdvanceAction(dt);return;}
        if(welcome&&!Talking&&!Resting){
            if(!manualPose)HoldPose("desk");
            Record("welcome");
            Play("wave",5);
            if(Talk!=0){
                Say(Address("欢迎回来"));ResetTalk();checkLeft=talkLeft;
                ArrivalVoice(true);
            }
            return;
        }
        if(Apps.Quiet&&automaticWords&&(BubbleVersion!=launchBubble||Apps.BlocksGreeting))ClearBubble();
        if(temporary!=null)AdvanceAction(dt);
        else if(!Talking&&(!Apps.Read&&!Apps.Dim||manualPose))postureLeft-=dt;
        bool showingCard=PlayReminderGesture();
        ObserveInput(dt,idle);
        if(!Apps.Quiet&&!Working&&idle<120)talkLeft-=dt;
        if(!Apps.Quiet)checkLeft-=dt;
        if(Care!=null&&Care.CarePending&&(showingCard||Apps.Quiet||Working||manualPose||Resting))Care.CancelCare();
        if(ActionInProgress||showingCard||Talking||Bubble.Length>0&&active-lastGesture<8)return;
        // When both are due, a scheduled event gets the first suitable pause.
        // An automatic posture change must not reset the conversation grace period first.
        if(Apps.Quiet||Working||manualPose||usual=="sleep"||active<nextGesture){
            if(postureLeft<=0)NextPosture(Clock());
            return;
        }
        if(Care!=null&&Care.CarePending){
            if(idle<3)return;
            string reply=Care.FinishCare(Clock());
            if(reply!=null){Play("listen",7);Say(reply);automaticWords=true;Speak(LocalVoice.Care,Bubble);}
            return;
        }
        // A lunch greeting must not restart the conversation interval ahead
        // of a due plan. Check both at the first pause and when talk is due.
        bool canTalk=Talk>0&&idle<120&&talkLeft<=0;
        if(CanSpeakFirst&&(canTalk||checkLeft<=0)&&Bubble==""&&active-lastGesture>15){
            checkLeft=60;
            DateTime now=Clock();
            string care;
            if(Care!=null&&idle>=3&&idle<120&&Care.TryStartCare(now,out care)){
                if(care==null)WaitForNextCare();
                else Proactive("listen",care,7);
                return;
            }
            if(Ritual(now))return;
        }
        if(canTalk){
            if(Affection>=8 && spoken%4==2)Proactive("drawing","我画了一只猫，想送给你",9);
            else if(Affection>=22 && spoken%5==3)Proactive("flowers","刚才，想到了你",7);
            else{
                var poses=new[]{"look","tilt","offer","smile","listen","wave","yawn"};
                var lines=new[]{"你忙吧，我在","今天过得怎么样？","温水放在这里了","刚刚听见风了","如果想说什么，我会听","……我还在这里","眼睛累了吗？看看远处吧"};
                int i=rng.Next(poses.Length);
                if(poses[i]=="listen")lines[i]=Pick(lines[i],"有什么我能做的吗？","你在做什么？","我在这里的时候会帮你");
                if(lines[i]==lastLine)i=(i+1)%poses.Length;
                Proactive(poses[i],lines[i],6);
            }
            return;
        }
        if(postureLeft<=0)NextPosture(Clock());
    }
}
