using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

internal static partial class Probe {
    // Use real settings controls without showing a window or opening AppData.
    static Dictionary<string,string> ShiftedHours(){
        var values=new Dictionary<string,string>();
        var options=(Window)Make("Options",values);
        Call(options,"Page",2);
        Func<string,TextBox> field=key=>(TextBox)LogicalTreeHelper.FindLogicalNode(options,key);
        field("nightStart").Text="24:00";
        Check(!(bool)Call(options,"TrySave")&&values.Count==0,"invalid hour saved");
        field("nightStart").Text="8：15";
        field("nightEnd").Text="12:60";
        Check(!(bool)Call(options,"TrySave")&&values.Count==0,"invalid minute saved");
        field("nightEnd").Text="12:00";
        field("lunchStart").Text="23:40";
        field("lunchEnd").Text="09:00";
        Check(!(bool)Call(options,"TrySave")&&values.Count==0,"overlap across midnight saved");
        field("lunchEnd").Text="01:20";
        Check((bool)Call(options,"TrySave"),"valid shifted hours rejected");
        options.Close();

        var saved=new Dictionary<string,string>();
        var current=Make("Life",new Dictionary<string,string>());
        Call(current,"Configure",values);
        Call(current,"Save",saved);
        options=(Window)Make("Options",saved);
        Call(options,"Page",2);
        Check(field("nightStart").Text=="08:15"&&field("nightEnd").Text=="12:00"&&
            field("lunchStart").Text=="23:40"&&field("lunchEnd").Text=="01:20","settings on reopen");
        field("nightStart").Text="09:00";
        options.Close();
        Check(saved["nightStart"]=="08:15","cancel changed schedule");
        saved["Remind"]="0";
        return saved;
    }

    // Use a fresh idle session for each boundary. An explicit action restarts the care interval.
    static string FirstRitual(object o,DateTime at){
        Set(o,"Clock",(Func<DateTime>)(()=>at));
        for(uint i=1;i<100;i++){
            Tick(o,1,i);
            if(Pose(o)!="desk")return Pose(o);
        }
        return Pose(o);
    }
    static void CheckHours(Dictionary<string,string> saved){
        var day=new DateTime(2026,6,5);
        var o=Make("Life",saved);
        Check(FirstRitual(o,day.AddHours(8))=="desk","early night start");
        Call(o,"Save",saved);o=Make("Life",saved);
        Check(FirstRitual(o,day.AddHours(8).AddMinutes(15))=="pillow","custom night start");
        Check(FirstRitual(Make("Life",saved),day.AddHours(12))=="desk","night end or old lunch");
        Call(o,"Save",saved);o=Make("Life",saved);
        Check(FirstRitual(o,day.AddHours(23).AddMinutes(40))=="eat","custom lunch start");
        Call(o,"Save",saved);
        Check(FirstRitual(Make("Life",saved),day.AddDays(1))=="desk","second meal after midnight");
        Check(FirstRitual(Make("Life",saved),day.AddDays(2))=="eat","next day's meal");
        var disabled=new Dictionary<string,string>(saved);
        disabled["nightEnd"]=disabled["nightStart"];
        disabled["lunchStart"]=disabled["lunchEnd"]="00:00";
        var nextDay=day.AddDays(3);
        Check(FirstRitual(Make("Life",disabled),nextDay.AddHours(9))=="desk"&&
              FirstRitual(Make("Life",disabled),nextDay)=="desk","equal endpoints should disable");
        disabled["nightEnd"]="bad";
        Check(FirstRitual(Make("Life",disabled),nextDay.AddHours(12))=="eat","damaged settings fallback");
        Console.WriteLine("Settings | invalid time and overlap rejected, shifted hours on reopen, midnight, cancellation and disabled periods OK");
    }

    static object TimedLife(Dictionary<string,string> settings,int seed){
        var o=Make("Life",settings);
        Set(o,"rng",new Random(seed));
        Call(o,"Act","auto");
        return o;
    }
    static void ComparePeriods(string label,DateTime start,Dictionary<string,string> settings,bool work,bool lunch,bool night){
        int books=0,desks=0,walks=0,naps=0,yawns=0;
        const int runs=6;
        for(int run=0;run<runs;run++){
            var o=TimedLife(settings,1400+run);
            int sec=0,changed=0,rests=0;
            Set(o,"Clock",(Func<DateTime>)(()=>start.AddSeconds(sec)));
            string last=Pose(o);
            for(sec=1;sec<=3600;sec++){
                // Brief typing pauses, or an already quiet, unlocked desktop.
                uint idle=work?(uint)Math.Max(0,sec%90-82):(uint)(300+sec);
                Tick(o,1,idle);
                string pose=Pose(o);
                Check(Words(o)=="",label+" unexpected speech");
                if(pose=="read")books++;
                if(pose=="desk")desks++;
                if(work)Check(pose=="read"||pose=="desk"||night&&pose=="yawn","movement during work");
                if(pose==last)continue;
                if(last=="desk"||last=="knees"||last=="read")
                    Check(sec-changed>15,"immediate change from "+last+" to "+pose);
                if(pose=="walk")walks++;
                if(pose=="sleep"){rests++;naps++;}
                if(pose=="yawn")yawns++;
                changed=sec;last=pose;
            }
            if(lunch)Check(rests==1,"missed or repeated siesta");
            if(night&&!work)Check(rests>0,"no rest at night");
        }
        Check(desks>0&&(!work||books>0),"missing quiet activity");
        if(lunch||night)Check(walks==0&&(!night||yawns>0)&&(!work||naps==0),"unexpected rest pattern");
        else Check(naps==0&&walks==0&&books>0,"unexpected day pattern");
        Console.WriteLine("{0} | {1} x 1h | desk {2}s, read {3}s, walks {4}, naps {5}, yawns {6}",label,runs,desks,books,walks,naps,yawns);
    }

    static void Priorities(){
        var cfg=new Dictionary<string,string>{{"talk","3"},{"Remind","0"},{"walkMin","1"},{"walkMax","1"}};
        var morning=new DateTime(2026,6,5,8,0,0);
        foreach(string pose in new[]{"desk","read","knees","stand"}){
            var still=TimedLife(cfg,381);
            Set(still,"Clock",(Func<DateTime>)(()=>morning));
            Call(still,"Act",pose);
            for(uint sec=1;sec<=3600;sec++){
                Tick(still,1,sec+300);
                Check(Pose(still)!="walk","legacy settings started a walk");
                if(sec<180)Check(Pose(still)==pose,"manual pose cut short");
            }
        }
        var petLife=TimedLife(cfg,373);
        var time=morning;
        Set(petLife,"Clock",(Func<DateTime>)(()=>time));
        Call(petLife,"Act","knees");
        time=time.AddHours(16);
        for(int i=0;i<100;i++){Tick(petLife,1);Check(Pose(petLife)=="knees"&&Words(petLife)=="","manual pose displaced");}
        Call(petLife,"Focus",15);
        Tick(petLife,899,899);Check(Pose(petLife)=="read","night interrupted focus");
        Tick(petLife,1,900);Check(Pose(petLife)=="offer"&&Words(petLife)!="","focus end lost");
        for(uint i=1;i<=3600&&Pose(petLife)!="sleep";i++)Tick(petLife,1,900+i);
        Check(Pose(petLife)=="sleep"&&!Read<bool>(petLife,"Napping"),"natural rest became manual sleep");
        Call(petLife,"Tap",false);Check(Words(petLife)!=""&&Pose(petLife)=="sleep","tap while resting");
        Call(petLife,"ClearBubble");
        Call(petLife,"Reply","听见了。");Check(Words(petLife)!="","chat while resting");
        Call(petLife,"ReactToMessage","挥挥手");Check(Pose(petLife)=="wave","request while resting");
        Call(petLife,"Act","read");Check(Pose(petLife)=="read","manual reading while resting");
        Call(petLife,"Act","nap");Tick(petLife,7200,7200);
        Check(Pose(petLife)=="sleep"&&Read<bool>(petLife,"Napping"),"manual nap expired");
        Console.WriteLine("Priority | retired movement settings ignored, manual pose and focus win, night interactions OK");
    }
    static void ReadingAndRest(){
        var cfg=new Dictionary<string,string>{{"Remind","0"}};
        var o=TimedLife(cfg,151);
        var start=new DateTime(2026,6,5,11,59,0);
        int sec=0;
        Set(o,"Clock",(Func<DateTime>)(()=>start.AddSeconds(sec)));
        for(sec=1;sec<=65;sec++)Tick(o,1,(uint)(400+sec));
        Tick(o,.1,0);
        Check(Pose(o)=="desk"&&Words(o)=="","first input triggered a missed lunch");
        for(;sec<=3600&&Pose(o)!="sleep";sec++)Tick(o,1,(uint)(400+sec));
        Check(Pose(o)=="sleep","no lunch rest after reading");
        Set(o,"RestMinutes",1);Set(o,"WaterMinutes",2);Set(o,"Remind",true);
        for(int i=1;i<=120;i++){
            Tick(o,1,(uint)(400+sec++));
            if(i==60||i==120)Check(Pose(o)==(i==60?"stretch":"offer")&&Card(o,i==60?"Rest":"Water"),"reminder during siesta");
            if(i==75)Check(Pose(o)=="sleep","rest lost after reminder");
        }
        Check(Read<bool>(o,"Resting"),"wake menu unavailable during reminder");
        Call(o,"Act","wake");
        Check(Pose(o)=="desk"&&Words(o)!="","manual wake during siesta");
        Call(o,"Save",cfg);
        cfg["Remind"]="0";
        var restarted=TimedLife(cfg,151);
        Set(restarted,"Clock",(Func<DateTime>)(()=>start.AddSeconds(sec)));
        for(int i=1;i<=3600;i++){
            Tick(restarted,1,(uint)(400+sec++));
            Check(Pose(restarted)!="sleep","same siesta repeated after restart");
        }
        Console.WriteLine("Reading across lunch | no greeting on first input, both reminders during rest, wake and restart OK");
    }
    static void DailyRhythm(){
        var normal=new Dictionary<string,string>{{"Remind","0"},{"talk","3"}};
        var date=new DateTime(2026,6,5);
        ComparePeriods("Typing",date.AddHours(9),normal,true,false,false);
        ComparePeriods("Reading without input",date.AddHours(9),normal,false,false,false);
        ComparePeriods("Lunch",date.AddHours(12),normal,false,true,false);
        ComparePeriods("Night",date.AddHours(23.5),normal,false,false,true);
        ComparePeriods("Night typing",date.AddHours(23.5),normal,true,false,true);
        var saved=ShiftedHours();
        ComparePeriods("Shifted night",date.AddHours(9),saved,false,false,true);
        ComparePeriods("Shifted lunch",date.AddHours(23.75),saved,false,true,false);
        CheckHours(saved);
        Priorities();
        ReadingAndRest();
    }
}
