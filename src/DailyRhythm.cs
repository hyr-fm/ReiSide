using System;
using System.Collections.Generic;
using System.Globalization;

// Local times are half-open ranges. Equal endpoints disable that range.
internal sealed class DailySchedule
{
    internal struct Window
    {
        public readonly int Start,End;
        public Window(int start,int end){Start=start;End=end;}
        bool Contains(int minute){
            return Start<=End ? minute>=Start&&minute<End : minute>=Start||minute<End;
        }
        public bool Includes(DateTime now){return Contains(now.Hour*60+now.Minute);}
        public bool Overlaps(Window other){
            return Start!=End&&other.Start!=other.End&&(Contains(other.Start)||other.Contains(Start));
        }
        // Both sides of midnight belong to the day the window opened.
        public DateTime Day(DateTime now){
            return now.Hour*60+now.Minute<Start ? now.Date.AddDays(-1) : now.Date;
        }
    }
    internal readonly Window Lunch,Night;
    internal static readonly DailySchedule Default=new DailySchedule(12*60,14*60,23*60,6*60);
    internal DailySchedule(int lunchStart,int lunchEnd,int nightStart,int nightEnd){
        Lunch=new Window(lunchStart,lunchEnd);
        Night=new Window(nightStart,nightEnd);
    }
    internal static string Format(int minute){
        return TimeSpan.FromMinutes(minute).ToString(@"hh\:mm",CultureInfo.InvariantCulture);
    }
    internal static bool TryTime(string text,out int minute){
        DateTime time;
        bool ok=DateTime.TryParseExact((text??"").Trim().Replace('：',':'),"H:mm",
            CultureInfo.InvariantCulture,DateTimeStyles.NoCurrentDateDefault,out time);
        minute=time.Hour*60+time.Minute;
        return ok;
    }
    internal static DailySchedule Load(Dictionary<string,string> data){
        int a,b,c,d;
        if(!TryTime(Life.Value(data,"lunchStart"),out a)||!TryTime(Life.Value(data,"lunchEnd"),out b)||
           !TryTime(Life.Value(data,"nightStart"),out c)||!TryTime(Life.Value(data,"nightEnd"),out d))return Default;
        var schedule=new DailySchedule(a,b,c,d);
        return schedule.Lunch.Overlaps(schedule.Night)?Default:schedule;
    }
    internal void Save(Dictionary<string,string> data){
        data["lunchStart"]=Format(Lunch.Start);data["lunchEnd"]=Format(Lunch.End);
        data["nightStart"]=Format(Night.Start);data["nightEnd"]=Format(Night.End);
    }
}

internal sealed partial class Life
{
    DailySchedule schedule;
    bool manualPose;
    double busyFor,nextGesture,nextRest,nextStand;
    const double SettleSeconds=30;
    bool Working {get{return busyFor>=20;}}
    // A water or stretch reminder can briefly cover a natural nap.
    public bool Resting {get{return Napping||usual=="sleep"||temporary=="sleep";}}

    void ObserveInput(double dt,uint idle){
        // A short pause in typing is not a cue to start a conversation.
        if(idle<=3)busyFor+=dt;
        else if(!Working||idle>=SettleSeconds)busyFor=0;
        // A ritual missed during long reading should not fire on the first
        // mouse movement. This grace period doesn't affect work reminders.
        if(idle>=120)nextGesture=active+SettleSeconds;
    }

    // Trial durations, in seconds. A change of period or input state only
    // affects the next choice. Direct requests can always replace this pose.
    int DurationFor(string pose){
        switch(pose){
            case "read":return rng.Next(5*60,20*60+1);
            case "knees":return rng.Next(3*60,10*60+1);
            case "stand":return rng.Next(30,3*60+1);
            case "sleep":return rng.Next(10*60,30*60+1);
            default:return rng.Next(2*60,8*60+1);
        }
    }
    void HoldPose(string pose,bool manual=false){
        if(Resting)nextRest=active+10*60;
        if(usual=="stand")nextStand=active+5*60;
        usual=pose;manualPose=manual;temporary=null;actionLeft=0;
        postureLeft=DurationFor(pose);
        if(manual)postureLeft=Math.Max(postureLeft,180);
        nextGesture=active+SettleSeconds;
    }
    // Keep an object such as the cup under the pointer until a tap resolves.
    // The focus countdown, reminders and other clocks continue normally.
    internal bool HoldAction,WaitingForTap;
    bool ActionInProgress { get { return temporary!=null||WaitingForTap||HoldAction; } }
    void AdvanceAction(double dt){
        if(temporary==null||HoldAction)return;
        actionLeft-=dt;
        if(actionLeft<=0){
            // The first release is still a possible double-click. Pin only
            // the last frame so ordinary taps do not extend the whole timer.
            if(WaitingForTap){actionLeft=0;return;}
            temporary=null;
            // Let the restored pose settle before an overdue gesture.
            // A delayed dispatcher tick may cross both the end of the action
            // and the entire settling period. Only keep the remaining delay.
            double delay=Math.Max(0,SettleSeconds+actionLeft);
            postureLeft=Math.Max(postureLeft,delay);
            nextGesture=active+delay;
        }
    }
    void NextPosture(DateTime now){
        bool night=schedule.Night.Includes(now),lunch=schedule.Lunch.Includes(now);
        if(Working||Apps.Quiet){
            HoldPose(usual=="read"?"desk":"read");
            if(!Apps.Quiet&&night&&usual=="desk"&&active>=nextRest)Play("yawn",6);
            return;
        }
        if(usual=="sleep"){
            HoldPose(rng.Next(3)==0?"knees":"desk");
            return;
        }
        if(active>=nextRest&&(night||lunch&&Once("siesta",schedule.Lunch.Day(now)))){
            HoldPose("sleep");
            if(night)Play("yawn",6);
            return;
        }
        string next;
        do{
            int pick=rng.Next(night||lunch||active<nextStand?9:10);
            next=pick<4?"desk":pick<7?"read":pick<9?"knees":"stand";
        }while(next==usual);
        HoldPose(next);
    }
}
