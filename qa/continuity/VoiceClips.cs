using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Simulated clock, random draws and output device. Never open a user's clips
// or their chat profile. The native playback probes only use silent PCM.
internal static partial class Probe
{
    static readonly List<string> events=new List<string>();
    static DateTime time=new DateTime(2026,12,26,8,0,0);
    static readonly string dir=Path.Combine(Environment.CurrentDirectory,"voice-"+Guid.NewGuid().ToString("N"));
    static readonly string audio=Path.Combine(dir,"语音");
    static int roll,stopped;
    static bool ready=true,deviceAvailable;
    static string Wave(string name,int bytes=9600){
        string file=Path.Combine(audio,name+".wav");
        using(var w=new BinaryWriter(File.Create(file))){
            w.Write(0x46464952);w.Write(36+bytes);w.Write(0x45564157);
            w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);
            w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);
            w.Write(0x61746164);w.Write(bytes);w.Write(new byte[bytes]);
        }
        return file;
    }
    static object Pack(){
        return Make("LocalVoice",dir,(Func<string,bool>)(file=>{
            if(!ready)return false;
            events.Add(Path.GetFileNameWithoutExtension(file));return true;
        }),(Action)(()=>stopped++),(Func<int,int>)(n=>n==100?roll:0),false);
    }
    static void Expect(params string[] expected){
        Check(string.Join("/",events)==string.Join("/",expected),
            "expected ["+string.Join("/",expected)+"], received ["+string.Join("/",events)+"]");
        events.Clear();
    }
    static bool Play(object pack,string cue,double now,string caption){
        return (bool)Call(pack,"TryPlay",cue,now,caption);
    }
    static void Playback(){
        var p=Pack();
        Check(!Play(p,"早安",0,"早安"),"missing pack");
        Directory.CreateDirectory(audio);
        string bad=Wave("早安");
        byte[] bytes=File.ReadAllBytes(bad);
        bytes[20]=3;File.WriteAllBytes(bad,bytes);
        Check(!Play(p,"早安",0,"早安"),"non-PCM file");
        File.WriteAllBytes(bad,new byte[24]);
        Check(!Play(p,"早安",0,"早安"),"truncated file");
        string clip=Wave("早安-2");
        Wave("轻点");Wave("轻点-2");Wave("晚安");Wave("摸头");
        Check(!Play(p,@"..\轻点",0,"怎么了？"),"non-cue path");
        ready=false;
        Check(!Play(p,"轻点",1,"怎么了？"),"no output device");
        ready=true;
        Check(Play(p,"轻点",2,"……怎么了？"),"device recovery");
        Check(!Play(p,"摸头",6.999,"嗯"),"five-second cooldown");
        Check(Play(p,"轻点",7,"找我有事吗？"),"end of cooldown");
        Check(!Play(p,"晚安",7.05,"晚安"),"do not interrupt a different clip");
        Check(Play(p,"早安",8,"早安，今天也慢慢来"),"morning priority");
        Check(Play(p,"晚安",9,"晚安"),"night priority");
        Check(!Play(p,"晚安",9.05,"晚安"),"overlap");
        Expect("轻点","轻点-2","早安-2","晚安");
        Call(p,"Stop");Call(p,"Stop");Check(stopped==1,"stop once");
        var captions=new Dictionary<string,string>{{"呼唤","嗯"},{"喂食","谢谢"},{"收礼","谢谢"},
            {"轻点","怎么了？"},{"摸头","嗯"},{"牵手","握手"},{"关心","有什么我能做的吗？"},
            {"欢迎回来","欢迎回来"},{"计时结束","时间到了，喝口水歇一会儿吧"}};
        foreach(var pair in captions){
            Wave(pair.Key);p=Pack();int played=0;
            for(roll=0;roll<100;roll++)
                if(Play(p,pair.Key,roll*5d,pair.Value))played++;
            Check(played==100,"no second probability gate "+pair.Key);
            events.Clear();
        }
        roll=0;
        p=Pack();
        var settings=new Dictionary<string,string>{{"voicePace","0"}};
        Call(p,"RememberVariants",settings);
        Check(Play(p,"早安",0,"早安")&&Play(p,"轻点",.2,"怎么了？"),"startup does not block the first tap");
        Check(!Play(p,"摸头",30.19,"嗯")&&Play(p,"摸头",30.2,"嗯"),"quiet pace");
        settings["voicePace"]="2";
        Check(!Play(p,"牵手",30.25,"握手")&&Play(p,"牵手",30.31,"握手"),"eager pace waits for playback");
        settings["voicePace"]="invalid";
        Check(!Play(p,"摸头",35.30,"嗯")&&Play(p,"摸头",35.32,"嗯"),"invalid pace defaults to natural");
        Expect("早安-2","轻点","摸头","牵手","摸头");
        var factory=assembly.GetType("LocalVoice").GetMethod("BesideExecutable",BindingFlags.Static|BindingFlags.NonPublic);
        object real=factory.Invoke(null,null);
        Check(Read<string>(real,"folder")==Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"语音"),"relative folder");
        var start=Read<Func<string,bool>>(real,"play");
        clip=Wave("静音测试",28800);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        Check(start(clip),"schedule native playback");
        var output=Read<MediaPlayer>(start.Target,"current");
        bool ended=false,failed=false;
        output.MediaEnded+=delegate{ended=true;};
        output.MediaFailed+=delegate{failed=true;};
        Check(output.SpeedRatio==1,"speed must match original PCM");
        var frame=new DispatcherFrame();
        var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
        poll.Tick+=delegate{
            if(!(bool)Call(real,"IsPlaying",0d)||timer.ElapsedMilliseconds>5000)frame.Continue=false;
        };
        poll.Start();Dispatcher.PushFrame(frame);poll.Stop();
        Check(!(bool)Call(real,"IsPlaying",0d)&&(ended||failed),"silent PCM did not finish");
        deviceAvailable=ended;
        if(ended)Check(timer.ElapsedMilliseconds>=260,"player returned before the last samples");
        Console.WriteLine("Windows silent PCM playback: "+(ended?timer.ElapsedMilliseconds+" ms for 300 ms":"no audio output; device test skipped"));
        Check(start(clip),"restart after completion");
        Read<Action>(real,"stop")();
        Check(!(bool)Call(real,"IsPlaying",0d),"mute did not release the player");
        Console.WriteLine("Pack, corrupt files, device recovery, three paces, no overlap and 900 eligible interactions OK");
    }
    static void AcrossRestarts(){
        var shell=assembly.GetType("Shell");
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        string file=Path.Combine(dir,"settings.ini");
        var saved=new Dictionary<string,string>();
        string second=Wave("早安-3");
        foreach(string expected in new[]{"早安-2","早安-3","早安-2"}){
            object p=Pack();
            Call(p,"RememberVariants",saved);
            Check(Play(p,"早安",1,"早安"),"morning after restart");
            Expect(expected);
            Check(saved.Count==1&&saved["voiceSlot_早安"]==expected.Substring(expected.Length-1),
                "only the slot number is persisted");
            shell.GetMethod("SaveSettings",flags).Invoke(null,new object[]{file,saved});
            saved=(Dictionary<string,string>)shell.GetMethod("LoadSettings",flags).Invoke(null,new object[]{file});
        }
        File.WriteAllBytes(second,new byte[5]);
        object fallback=Pack();
        Call(fallback,"RememberVariants",saved);
        Check(Play(fallback,"早安",1,"早安"),"corrupt alternative");
        Expect("早安-2");
        saved["voiceSlot_早安"]=Path.Combine(audio,"晚安.wav");
        File.Delete(Path.Combine(audio,"早安-2.wav"));
        Check(!Play(fallback,"早安",10,"早安"),"settings are never paths");
        Expect();
        Wave("早安-2");
        Console.WriteLine("Restart rotation, settings round trip, corrupt alternative and untrusted slot OK");
    }
    static object Session(Dictionary<string,string> saved=null){
        var o=Make("Life",saved??new Dictionary<string,string>());
        Set(o,"Clock",(Func<DateTime>)(()=>time));
        Set(o,"Voice",(Func<string,string,bool>)((cue,line)=>{events.Add(cue);return ready;}));
        return o;
    }
    static void Unlock(object o,double duration){
        Call(o,"SetSession",true,null,0d);
        Call(o,"SetSession",false,null,duration);
        Call(o,"Tick",.01,0u,false);
    }
    static void Daily(){
        time=time.Date.AddHours(6).AddSeconds(-1);
        var o=Session();Call(o,"Greet");
        Call(o,"ArrivalVoice",false);Expect();
        time=time.AddSeconds(1);
        o=Session();Call(o,"Greet");
        Call(o,"ArrivalVoice",false);Call(o,"ArrivalVoice",false);Expect("早安");
        var saved=new Dictionary<string,string>();
        Call(o,"Save",saved);
        Check(saved["date_morning"]=="20261226","morning date");
        o=Session(saved);Call(o,"Greet");Call(o,"ArrivalVoice",false);Expect("早安");
        Call(o,"ArrivalVoice",false);Unlock(o,299.99);Expect();
        Unlock(o,300);Expect("欢迎回来");
        Check(Read<string>(o,"Bubble")=="欢迎回来","return caption");
        time=time.Date.AddDays(1).AddHours(11).AddMinutes(59);
        Unlock(o,300);Expect("早安");
        Check(Read<string>(o,"Bubble")=="早安，欢迎回来","morning on unlock");
        foreach(int hour in new[]{12,17,18,22,23,0,5}){
            time=time.Date.AddHours(hour);
            o=Session();Call(o,"Greet");Call(o,"ArrivalVoice",false);Call(o,"ArrivalVoice",false);
            if(hour>=12&&hour<23){
                Check(Read<string>(o,"Bubble").StartsWith("欢迎回来"),"return greeting "+hour);
                Expect("欢迎回来");
            }else Expect();
        }
        time=time.Date.AddHours(16);
        o=Session();Call(o,"GreetOnLaunch",true);Call(o,"ArrivalVoice",false);
        Check(Read<string>(o,"Bubble")=="我是绫波丽","first meeting");Expect("呼唤");
        time=time.Date.AddHours(8);
        o=Session(new Dictionary<string,string>{{"lunchStart","12:00"},{"lunchEnd","14:00"},
            {"nightStart","23:00"},{"nightEnd","09:00"}});
        Call(o,"Greet");Call(o,"ArrivalVoice",false);Expect();
        o=Session();Call(o,"Greet");ready=false;Call(o,"ArrivalVoice",false);ready=true;Call(o,"ArrivalVoice",false);
        Expect("早安","早安");
        Call(o,"Act","pillow");Call(o,"Proactive","pillow","晚安",65);
        Call(o,"Act","nap");Call(o,"Act","nap");Call(o,"Pat");
        Check(Read<bool>(o,"Napping"),"stay asleep");Expect("晚安");
        o=Session();Call(o,"Proactive","listen","你在做什么？",7);Expect("关心");
        Call(o,"Focus",1);Call(o,"Tick",59d,0u,false);Expect();
        Call(o,"Tick",1d,0u,false);Expect("计时结束");
        Call(o,"Focus",1);Call(o,"Focus",0);Expect();
        Console.WriteLine("Morning boundaries, overnight schedule, persistence, unlock, care, missing clip and explicit nap OK");
    }
    static void Messages(){
        var o=Session();
        foreach(string s in new[]{"丽","小丽，在吗？","绫波丽！","凌波丽","Rei","レイ","綾波レイ、いる？"}){
            Call(o,"ReactToReply",s,"嗯，我在");
        }
        Expect("呼唤","呼唤","呼唤","呼唤","呼唤","呼唤","呼唤");
        foreach(string s in new[]{"早啊","早安，丽！","绫波丽，早上好","おはよう","レイ、おはようございます。"})
            Call(o,"ReactToReply",s,"早安");
        Expect("早安","早安","早安","早安","早安");
        foreach(string s in new[]{"明天再说早安","「早安」","おはようって何？","早就到了","早上好怎么说"})
            Call(o,"ReactToReply",s,"早安");
        Expect();
        foreach(string s in new[]{"绫波丽，晚安。","晚安，丽！","欧亚斯密","おやすみ","レイ、おやすみなさい",
            "我回来了","ただいま","给你一个饭团","送你一份礼物","送你一束花","牵手","摸摸头"})
            Call(o,"ReactToReply",s,"回应");
        Expect("晚安","晚安","晚安","晚安","晚安","欢迎回来","欢迎回来","喂食","收礼","收礼","牵手","摸头");
        foreach(string s in new[]{"明天再说晚安","「晚安」","今天不说晚安","不要摸头","她说我回来了","送我花","画只猫",
            "抱抱我","我准备睡了","おやすみって何？","你认识绫波丽吗？","把晚安翻译成日语","我关心的是明天"})
            Call(o,"ReactToReply",s,"晚安");
        Call(o,"Reply","晚安");Call(o,"Reply","欢迎回来");Expect();
        Call(o,"Act","eat");Call(o,"Act","eat");Call(o,"Act","eat");
        Check(Read<string>(o,"Pose")=="shy","satiation");
        Expect("喂食","喂食");
        Call(o,"Quiet",true);Call(o,"ReactToReply","晚安","晚安");Call(o,"Pat");
        Check(Read<string>(o,"Bubble").Length>0,"text in quiet mode");
        Call(o,"Quiet",false);Call(o,"Focus",10);Call(o,"ReactToReply","绫波丽","嗯");
        Call(o,"Focus",0);Video(o,"Playing",0);Call(o,"Pat");Call(o,"ReactToReply","丽","嗯");
        Video(o,"Paused",1);Call(o,"ReactToReply","丽","嗯");
        Video(o,"Ended",2);Call(o,"SetSession",true,null,3d);Call(o,"ReactToReply","丽","嗯");
        Expect();
        Console.WriteLine("Chinese/Japanese calls, gifts, commands, ordinary chat, quoted text, quiet/focus/watch/paused/locked OK");
    }
    static void Click(){
        Call(pet,"BeginPress",new Point(60,70));
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
    }
    static void Clicks(){
        Init();Set(life,"Voice",(Func<string,string,bool>)((cue,line)=>{
            Check(line==Read<string>(life,"Bubble"),"tap and hold must keep the visible caption");
            events.Add(cue);return true;}));
        Click();Check(message.Text.Length==0,"no tap before double click ruled out");Expect();
        Call(pet,"Service",1.5,false);Call(pet,"Service",2d,false);Expect("轻点");
        Check(message.Text.Length>0,"confirmed single caption");
        int version=Read<int>(life,"BubbleVersion");
        Click();Click();Call(pet,"Service",1.5,false);Expect();
        Check(Read<int>(life,"BubbleVersion")==version,"double did not consume a line");
        Check(Read<int>(pet,"openCount")==1,"double click");
        Click();Click();Click();Call(pet,"Service",1.5,false);Expect();
        Check(Read<int>(pet,"openCount")==1,"triple click");
        Click();Call(life,"Reply","别的话");Call(pet,"Service",1.5,false);Expect();
        Click();Call(pet,"CancelPress");Call(pet,"Service",1.5,false);Expect();
        Call(pet,"Do","stand");
        Call(pet,"BeginPress",new Point(60,70));Set(pet,"longPress",true);
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
        Call(pet,"Service",1.5,false);Expect("牵手");
        Console.WriteLine("Confirmed single, quiet double/triple, replaced caption, cancel and hand hold OK");
    }
    static void Startup(){
        Init();
        Set(life,"Clock",(Func<DateTime>)(()=>time));Call(pet,"ConnectVoice",Pack());
        Call(pet,"BeginGreeting",false);
        Call(pet,"UpdateVoice",.1,false);Expect();
        Call(pet,"UpdateVoice",.25,true);Call(pet,"UpdateVoice",2d,true);Expect("早安-2");
        Check(Read<double>(pet,"saveAt")>0,"schedule date save");
        int before=stopped;Call(life,"SetWatching",true);
        Check(stopped==before+1,"cancel in-flight audio");
        Call(life,"SetWatching",false);
        Call(pet,"ConnectVoice",Pack());
        var settings=Read<Dictionary<string,string>>(pet,"cfg");
        settings["localVoice"]="0";Call(life,"ReactToReply","摸摸头","……嗯");Expect();
        settings["localVoice"]="1";Set(pet,"hidden",true);Call(life,"ReactToReply","摸摸头","……嗯");Expect();
        Set(pet,"hidden",false);Set(pet,"fullscreen",true);Call(life,"ReactToReply","摸摸头","……嗯");Expect();
        Set(pet,"fullscreen",false);Call(life,"ReactToReply","摸摸头","……嗯");Expect("摸头");
        Init();Call(pet,"ConnectVoice",Pack());
        Set(life,"Clock",(Func<DateTime>)(()=>time));Call(pet,"BeginGreeting",false);
        Video(life,"Playing",.3);Call(pet,"UpdateVoice",.3,true);
        Video(life,"Ended",2);Call(pet,"UpdateVoice",3d,true);Expect();
        var options=new Dictionary<string,string>();
        var window=(Window)Make("Options",options);
        var switches=Read<Dictionary<string,CheckBox>>(window,"toggles");
        Check(switches["localVoice"].IsChecked==true,"default on for optional pack");
        var pace=Read<ComboBox>(window,"voicePace");
        Check(switches["voiceOnLaunch"].IsChecked==true&&switches["voiceOnExit"].IsChecked==true&&pace.SelectedIndex==1,"default greeting, goodbye and pace");
        switches["voiceOnLaunch"].IsChecked=false;switches["voiceOnExit"].IsChecked=false;
        pace.SelectedIndex=2;
        switches["localVoice"].IsChecked=false;
        Check(!pace.IsEnabled&&!switches["voiceOnLaunch"].IsEnabled&&!switches["voiceOnExit"].IsEnabled,"dependent options disabled");
        Check((bool)Call(window,"TrySave")&&options["localVoice"]=="0","mute persisted");
        Call(window,"Populate",options);
        Check(options["voiceOnLaunch"]=="0"&&options["voiceOnExit"]=="0"&&options["voicePace"]=="2"&&pace.SelectedIndex==2,"voice prefs round trip");
        switches["localVoice"].IsChecked=true;
        Check(pace.IsEnabled&&switches["voiceOnLaunch"].IsEnabled&&switches["voiceOnExit"].IsEnabled,"voice prefs restored");
        Call(window,"Populate",options);
        Check(switches["localVoice"].IsChecked==false&&Read<Button[]>(window,"tabs").Length==4,"reload and page count");
        window.Close();
        Init(options);Call(pet,"ConnectVoice",Pack());Set(life,"Clock",(Func<DateTime>)(()=>time));
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");cfg["localVoice"]="1";
        Call(pet,"BeginGreeting",false);
        Call(pet,"UpdateVoice",2d,true);Expect();
        Call(life,"ReactToReply","晚安","晚安");Expect("晚安");
        Console.WriteLine("Media probe, interrupt, mute, visibility, settings persistence and existing pages OK");
    }
    static Dictionary<string,string> GreetingSession(string app,int hour){
        var data=new Dictionary<string,string>{{"appCategory","1"},{"talk","2"}};
        Init(data);
        time=new DateTime(2026,12,26,hour,0,0);
        Set(life,"Clock",(Func<DateTime>)(()=>time));
        Set(pet,"foreground",(Func<uint>)(()=>100u));
        Set(pet,"processName",(Func<uint,string>)(id=>app));
        Call(pet,"RefreshApps",0d);
        Call(pet,"ConnectVoice",Pack());
        return data;
    }
    static void AppGreetings(){
        var prior=time;
        foreach(string app in new[]{"explorer","unknown-app","WinWord","cs2"}){
            bool blocked=app=="WinWord"||app=="cs2";
            foreach(int hour in new[]{8,19}){
                GreetingSession(app,hour);
                object apps=Read<object>(life,"Apps");
                Check(Read<bool>(apps,"Quiet"),"must retain the initial pause for ordinary messages");
                Call(pet,"BeginGreeting",false);
                Call(pet,"UpdateVoice",.1,false);
                Call(life,"TickDesktop",.1,0u,false,false);
                Expect();
                string line=Read<string>(life,"Bubble");
                Check(blocked?line=="":line.StartsWith(hour==8?"早安":"欢迎回来"),app+" lost greeting "+line);
                Call(pet,"UpdateVoice",.3,true);Call(pet,"UpdateVoice",1.4,true);
                if(blocked)Expect();else Expect(hour==8?"早安-2":"欢迎回来");
                Check(Read<bool>(apps,"Quiet"),"greeting must not lift app quiet");
                Call(pet,"RefreshApps",46d);Call(pet,"UpdateVoice",46d,true);Expect();
            }
        }
        GreetingSession("explorer",8);Call(pet,"BeginGreeting",false);
        Set(pet,"foreground",(Func<uint>)(()=>101u));
        Set(pet,"processName",(Func<uint,string>)(id=>"excel"));
        Call(pet,"RefreshApps",.1);Call(pet,"UpdateVoice",.3,true);
        Call(life,"TickDesktop",.1,0u,false,false);Expect();
        Check(Read<string>(life,"Bubble")=="","work switch should withdraw greeting");
        GreetingSession("unknown-app",19);Call(pet,"BeginGreeting",false);
        Call(life,"Reply","这句更重要");Call(pet,"UpdateVoice",1.2,false);Expect();
        GreetingSession("explorer",8);Call(pet,"BeginGreeting",false);
        Call(pet,"UpdateVoice",1.2,false);Call(pet,"UpdateVoice",2d,true);Expect("早安-2");
        GreetingSession("unknown-app",8);Call(life,"ReactToReply","おはよう","早安");Expect("早安-2");
        time=prior;
        Console.WriteLine("Cold launch with app recognition: desktop and unknown greet once, work and game stay quiet; media wait, app change, replaced greeting OK");
    }
    static void Farewells(){
        var prior=time;
        GreetingSession("explorer",19);
        Check((bool)Call(pet,"BeginFarewell")&&Read<string>(life,"Bubble")=="下次见，路上小心","missing goodbye fallback");Expect();
        Wave("告别",768002);
        var pack=Pack();
        Check(!(bool)Call(pack,"Available","告别",0d,"再见")&&!Play(pack,"告别",0d,"再见"),"general eight-second PCM limit");
        Wave("告别",264000);
        Check(Play(pack,"轻点",1,"怎么了？")&&!Play(pack,"告别",1.01,"再见"),"no overlap on exit");
        Check(!Play(pack,"告别",2,"谢谢你，下次见")&&Play(pack,"告别",2,"さよなら"),"meaning and priority on exit");
        Expect("轻点","告别");
        GreetingSession("explorer",8);
        Call(pet,"BeginGreeting",false);Call(pet,"UpdateVoice",.3,true);
        Check((bool)Call(pet,"BeginFarewell")&&(bool)Call(pet,"BeginFarewell"),"hold repeated close while greeting");
        Check(!(bool)Call(pet,"FarewellFinished",.09),"greeting interrupted");
        Expect("早安-2");
        Check(!(bool)Call(pet,"FarewellFinished",.1)&&Read<string>(life,"Bubble")=="再见","start goodbye after greeting");
        Check(!(bool)Call(pet,"FarewellFinished",2.84)&&(bool)Call(pet,"FarewellFinished",2.86),"long goodbye truncated");
        Expect("告别");
        GreetingSession("explorer",19);
        Call(life,"Quiet",true);
        Check((bool)Call(pet,"BeginFarewell"),"long quiet goodbye");
        Check(!(bool)Call(pet,"FarewellFinished",2.74)&&(bool)Call(pet,"FarewellFinished",2.75),"unmodified PCM length");
        Expect("告别");
        GreetingSession("explorer",19);
        bool busy=false;
        Set(Read<object>(pet,"voice"),"deviceBusy",(Func<bool>)(()=>busy));
        Call(pet,"BeginFarewell");
        busy=true;
        Check(!(bool)Call(pet,"FarewellFinished",4d),"delayed device cut off");
        busy=false;
        Check((bool)Call(pet,"FarewellFinished",4.05),"exit did not follow device completion");
        Expect("告别");
        Wave("告别");
        foreach(string app in new[]{"explorer","unknown-app","WinWord","cs2"}){
            GreetingSession(app,19);
            Call(pet,"BeginGreeting",false);
            Set(pet,"menuOpen",true);
            Check((bool)Call(pet,"BeginFarewell"),"farewell wave");
            Check(Read<string>(life,"Bubble")=="再见","farewell caption "+app);
            Check(Read<double>(pet,"exitTime")==1.8,"no extra exit delay");
            int before=stopped;
            Call(pet,"UpdateVoice",.2,true);
            Check(stopped==before,"next tick cut off farewell");
            Call(life,"ReactToReply","我回来了","欢迎回来");
            Check((bool)Call(pet,"BeginFarewell"),"repeated close must not cut the farewell short");
            Check(!(bool)Call(pet,"FarewellFinished",1.79)&&(bool)Call(pet,"FarewellFinished",1.8),"normal wave duration");
            Set(pet,"exitReady",true);
            Check(!(bool)Call(pet,"BeginFarewell"),"allow final close");
            Expect("告别");
        }
        foreach(string state in new[]{"mute","toggle","hidden","fullscreen","watch","quiet","sleep","focus","lock","night"}){
            var cfg=GreetingSession("explorer",state=="night"?23:15);
            switch(state){
                case "mute":cfg["localVoice"]="0";break;
                case "toggle":cfg["voiceOnExit"]="0";break;
                case "hidden":case "fullscreen":Set(pet,state,true);break;
                case "watch":Call(life,"SetWatching",true);break;
                case "quiet":Call(life,"Quiet",true);break;
                case "sleep":Set(life,"Napping",true);break;
                case "focus":Call(life,"Focus",10);break;
                case "lock":Call(life,"SetSession",true,null,0d);break;
            }
            bool silent=state=="mute"||state=="toggle"||state=="lock";
            bool noWave=state=="hidden"||state=="fullscreen"||state=="watch"||state=="quiet"||state=="sleep";
            int before=stopped;
            string oldLine=Read<string>(life,"Bubble");
            bool delayed=(bool)Call(pet,"BeginFarewell");
            Call(pet,"UpdateVoice",.04,true);
            if(silent)Expect();else Expect("告别");
            Check(stopped==before,state+" goodbye interrupted or stopped");
            Check(delayed==(state!="lock"),state+" exit delay");
            if(noWave){
                Check(Read<bool>(pet,"audioOnlyExit")&&Read<string>(life,"Bubble")==oldLine,state+" disturbed the silent pose");
                Check(!(bool)Call(pet,"FarewellFinished",.09)&&(bool)Call(pet,"FarewellFinished",.1),state+" should wait only for audio");
                Check((bool)Call(pet,"BeginFarewell"),state+" repeated exit interrupted playback");
                Expect();
            }
        }
        foreach(string option in new[]{"localVoice","voiceOnExit"}){
            var muted=GreetingSession("explorer",19);muted[option]="0";
            Call(life,"Quiet",true);
            Check(!(bool)Call(pet,"BeginFarewell"),option+" silent quit should not wait");
            Expect();
        }
        GreetingSession("explorer",19);Call(life,"Quiet",true);
        ready=false;
        Check(!(bool)Call(pet,"BeginFarewell"),"device failure delayed silent exit");
        ready=true;Expect();
        var off=GreetingSession("explorer",19);off["voiceOnExit"]="0";
        Call(pet,"BeginGreeting",false);Call(pet,"UpdateVoice",.3,true);Expect("欢迎回来");
        var data=GreetingSession("explorer",19);data["voiceOnLaunch"]="0";
        Call(pet,"BeginGreeting",false);Call(pet,"UpdateVoice",.3,true);Expect();
        Call(pet,"BeginFarewell");Expect("告别");
        time=prior;
        Console.WriteLine("Goodbye: complete greeting then farewell, native completion, quiet/DND exception, audio-only exit, repeated close, switches, lock and device failure OK");
    }
    static void Pairs(){
        foreach(string file in new[]{"晚安-2","欢迎回来-2","呼唤-2","呼唤-3","呼唤-4","喂食-2","喂食-3",
            "收礼-2","收礼-3","收礼-4","收礼-5","轻点-3","轻点-4","轻点-5","摸头-2","牵手-2","牵手-3","关心-2","关心-3","关心-4"})
            Wave(file);
        var p=Pack();
        double t=0;
        Action<string,string,string> hear=(cue,line,file)=>{
            Check(Play(p,cue,t+=120,line),"silent "+cue+" / "+line);
            Expect(file);
        };
        CheckPairs(hear);
        NegativePairs(p,t);
    }
    static void CheckPairs(Action<string,string,string> hear){
        hear("晚安","晚安，明天见","晚安-2");
        hear("晚安","嗯，晚安","晚安");
        hear("欢迎回来","你回来了，我很高兴","欢迎回来");
        hear("欢迎回来","欢迎回来，今天辛苦了","欢迎回来-2");
        hear("呼唤","……嗯，我在","呼唤");
        hear("呼唤","怎么了？","呼唤-2");
        hear("呼唤","什么事？","呼唤-3");
        hear("呼唤","我是绫波丽","呼唤-4");
        hear("喂食","……谢谢","喂食");
        hear("喂食","给我的吗？","喂食-2");
        hear("喂食","好吃，一起吃吧","喂食-3");
        hear("收礼","谢谢，我会好好收着","收礼");
        hear("收礼","谢谢","收礼-4");
        hear("收礼","礼物？谢谢","收礼-2");
        hear("收礼","这就是开心吗？","收礼-3");
        hear("收礼","给我的吗？谢谢","收礼-5");
        hear("轻点","怎么了？","轻点");
        hear("轻点","找我有事吗？","轻点-2");
        hear("轻点","嗯，我在听","轻点-3");
        hear("轻点","你在做什么？","轻点-4");
        hear("轻点","有什么我能做的吗？","轻点-5");
        hear("摸头","嗯，很轻","摸头");
        hear("摸头","……很开心","摸头-2");
        hear("牵手","……握手","牵手");
        hear("牵手","握手，是让彼此亲近的咒语","牵手-2");
        hear("牵手","你的手很暖","牵手-3");
        hear("关心","有什么我能做的吗？","关心");
        hear("关心","你在做什么？","关心-2");
        hear("关心","我在这里的时候会帮你","关心-3");
        hear("关心","我也会守护的","关心-4");
        hear("计时结束","时间到了，喝口水歇一会儿吧","计时结束");
    }
    static void NegativePairs(object p,double t){
        foreach(var s in new[]{"你忙吧，我在","昨天你说有点累，今天好些了吗？","今天的考试，我还记得","「你在做什么？」"})
            Check(!Play(p,"关心",t+=120,s),"unrelated care "+s);
        Check(!Play(p,"晚安",t+=120,"今天不说晚安"),"substring in negation");
        Check(!Play(p,"收礼",t+=120,"礼物不需要再送了"),"word prefix only");
        File.WriteAllBytes(Path.Combine(audio,"喂食-3.wav"),new byte[3]);
        Check(!Play(p,"喂食",t+=120,"好吃"),"different meaning after corrupt take");
        Check(Play(p,"喂食",t,"给我的吗？"),"silence must not consume cooldown");
        Expect("喂食-2");Wave("喂食-3");
        Console.WriteLine("Exact recordings, opening clauses, greeting variants, unrelated replies and corrupt slots OK");
    }
    static void PreferredReplies(){
        var pack=Pack();
        var o=Session();
        double now=0;
        Set(o,"VoiceAvailable",(Func<string,string,bool>)((cue,line)=>
            (bool)Call(pack,"Available",cue,now,line)));
        Set(o,"Voice",(Func<string,string,bool>)((cue,line)=>{
            Check(Read<string>(o,"Bubble")==line,"voice did not follow the selected bubble");
            return Play(pack,cue,now,line);
        }));
        foreach(string pose in new[]{"desk","stand","read","knees","hold"}){
            Call(o,"Act",pose=="hold"?"stand":pose);
            string previous="";
            for(int i=0;i<100;i++){
                now+=5;
                Call(o,"RespondToTap",pose=="hold",true,true);
                Check(events.Count==1&&events[0].StartsWith(pose=="hold"?"牵手":"轻点"),
                    pose+" missing or duplicate utterance "+i);
                Check(events[0]!=previous,pose+" repeated a take when alternatives were available");
                previous=events[0];events.Clear();
                if(i==0){
                    now+=1;Call(o,"RespondToTap",false,true,true);Expect();
                    now+=5;Call(o,"RespondToTap",false,false,false);Expect();
                    previous="";
                }
            }
        }
        now+=5;Call(o,"Act","desk");Call(o,"Pat");
        Check(events.Count==1&&events[0].StartsWith("摸头"),"first gentle stroke");events.Clear();
        now+=5;Call(o,"SetWatching",true);Call(o,"RespondToTap",false,true,true);Expect();
        Call(o,"SetWatching",false);Call(o,"Quiet",true);Call(o,"RespondToTap",false,true,true);Expect();
        Console.WriteLine("500 eligible taps and hand holds, first stroke, silent burst, watch and quiet OK");
    }
    static void Conversations(){
        var store=Make("ChatStore",Path.Combine(dir,"chat"),(Func<DateTime>)(()=>time));
        var o=Session();
        var p=Pack();
        double t=0;
        Set(o,"Voice",(Func<string,string,bool>)((cue,line)=>Play(p,cue,t+=120,line)));
        foreach(string input in new[]{"她跟我说晚安","我还没说晚安","不要牵手","看见礼物了吗","今天的晚安怎么说"})
            Call(o,"ReactToReply",input,"晚安");
        Call(o,"ReactToReply","晚安","我会听着，你慢慢说");
        Call(o,"ReactToReply","我回来了","今天的考试，我还记得");
        Call(o,"ReactToReply","早安","今天要早起参加考试吧？");
        Call(o,"ReactToReply","送你一份礼物","我现在只想说一句，谢谢");
        Call(o,"ReactToReply","牵手","今天，先好好休息一下吧");
        Call(o,"ReactToMessage","晚安");
        Call(o,"Reply","晚安");Expect();
        var turns=new Dictionary<string,string>{{"丽","呼唤"},{"小丽","呼唤"},{"綾波レイ、いる？","呼唤"},{"你是谁？","呼唤-4"},
            {"早安","早安"},{"早上好","早安"},{"レイ、おはよう","早安"},{"おはようございます","早安"},
            {"绫波丽，晚安！","晚安"},{"欧亚斯密","晚安"},{"おやすみなさい","晚安"},
            {"我回来了","欢迎回来"},{"ただいま","欢迎回来"},{"给你一个饭团","喂食"},
            {"送你一份礼物","收礼"},{"牵手","牵手"},{"握手","牵手"},{"摸摸头","摸头"},{"我会保护你","关心-4"}};
        for(int r=0;r<5;r++)foreach(var pair in turns){
            Set(store,"Affection",r<2?0d:80d);
            string reply=((Task<string>)Call(store,"ReplyAsync",pair.Key)).GetAwaiter().GetResult();
            Call(o,"ReactToReply",pair.Key,reply);
            Call(o,"Reply",reply);
            Check(Read<string>(o,"Bubble")==reply,"reply changed "+reply);
            Check(events.Count==1&&(events[0]==pair.Value||events[0].StartsWith(pair.Value+"-")),
                pair.Key+" -> "+reply+" -> "+string.Join("/",events));
            events.Clear();
        }
        Set(o,"Nick","小林");Call(o,"ReactToReply","丽","小林，怎么了？");
        Check(events.Count==1&&events[0].StartsWith("呼唤-"),"addressed chat");
        events.Clear();
        Call(o,"ReactToReply","晚安","嗯，小林，晚安");
        Check(events.Count==1&&events[0].StartsWith("晚安"),"nickname inside the greeting");
        events.Clear();
        foreach(string caption in new[]{"嗯，早。","嗯，小林，早。","小林，おはよう！","おはようございます。"}){
            Call(o,"ReactToReply","早上好",caption);
            Check(events.Count==1&&events[0].StartsWith("早安"),"morning reply "+caption);
            events.Clear();
        }
        Console.WriteLine("Offline replies matched: "+turns.Count*5+"; nicknames, quoted commands and unrelated online replies OK");
    }
    static void Bundled(){
        string isolated=Path.Combine(dir,"built-in");
        string overrides=Path.Combine(isolated,"语音");
        Directory.CreateDirectory(isolated);
        var actual=new HashSet<string>();
        string heard=null;
        var pack=Make("LocalVoice",isolated,(Func<string,bool>)(s=>{heard=s;return true;}),
            (Action)(()=>{}),(Func<int,int>)(n=>0),true);
        double now=0;
        Action<string,string,string> check=(cue,caption,slot)=>{
            now+=15;
            string key="voice."+slot+".wav";
            Check((bool)Call(pack,"Available",cue,now,caption),"missing built-in "+slot);
            Check(Play(pack,cue,now,caption)&&heard==key,"wrong built-in "+heard+" for "+slot);
            Check(actual.Add(key),"repeated built-in test "+slot);
            Check(VoiceBank()[key].Length>44,"missing resource "+key);
        };
        check("早安","早上好","早安");
        Check((bool)Call(pack,"IsPlaying",now+1.011)&&!(bool)Call(pack,"IsPlaying",now+1.013),"real greeting length");
        Check(!Play(pack,"告别",now+.1,"再见"),"bundled clips must not overlap");
        CheckPairs(check);
        check("告别","再见","告别");
        Check(actual.Count==33&&!Directory.Exists(overrides),"standalone installation");
        var bank=VoiceBank();
        Check(actual.SetEquals(bank.Keys)&&new HashSet<byte[]>(bank.Values).Count==27,"voice bank mapping");
        Directory.CreateDirectory(overrides);
        string custom=Path.Combine(overrides,"早安.wav");
        File.Copy(Wave("覆盖"),custom);
        Check(Play(pack,"早安",now+=15,"早安")&&heard==custom,"valid override");
        File.WriteAllBytes(custom,new byte[16]);
        Check(Play(pack,"早安",now+=15,"早安")&&heard=="voice.早安.wav","broken override fallback");
        Check(Play(pack,"告别",now+=15,"再见")&&heard=="voice.告别.wav","partial override");
        Check(!Play(pack,@"..\早安",now+=15,"早安"),"untrusted resource request");
        Console.WriteLine("All 33 built-in cues, clean install, valid override and broken override recovery OK");
    }
    static Dictionary<string,byte[]> VoiceBank(){
        var waves=assembly.GetType("LocalVoice").GetField("waves",BindingFlags.Static|BindingFlags.NonPublic);
        return (Dictionary<string,byte[]>)waves.GetValue(null);
    }
    static void NativeBankPlayback(){
        // Keep the real header and sample count, but feed the native driver
        // only silence. The change is confined to this process and restored.
        var type=assembly.GetType("LocalVoice");
        object real=type.GetMethod("BesideExecutable",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        Check(Read<bool>(real,"useBuiltIns"),"production player disabled built-ins");
        var bank=VoiceBank();
        const string key="voice.早安.wav";
        var original=bank[key];
        var silent=new byte[original.Length];
        Array.Copy(original,silent,44);
        var start=Read<Func<string,bool>>(real,"play");
        var cancel=Read<Action>(real,"stop");
        try{
            bank[key]=silent;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            if(!start(key)){
                Check(!deviceAvailable,"native PCM driver unavailable with a working WPF device");
                Console.WriteLine("No output device, skipping native bank timing");
                return;
            }
            Check(Read<MediaPlayer>(start.Target,"current")==null,"embedded playback used a file");
            Check((bool)Call(real,"IsPlaying",60d)&&!start(key),"native overlap or duration estimate");
            var pcm=Read<object>(start.Target,"pcm");
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(15)};
            timer.Tick+=delegate{
                if(!(bool)Call(real,"IsPlaying",0d)||clock.ElapsedMilliseconds>6000)frame.Continue=false;
            };
            timer.Start();Dispatcher.PushFrame(frame);timer.Stop();
            Check(!(bool)Call(real,"IsPlaying",0d)&&clock.ElapsedMilliseconds>=970,"native greeting truncated or timed out");
            long elapsed=clock.ElapsedMilliseconds;
            for(int i=0;i<4;i++){
                Check(start(key),"restart after completion or mute");
                cancel();
                Check(!(bool)Call(real,"IsPlaying",0d),"mute did not release device");
                Check(!Read<System.Runtime.InteropServices.GCHandle>(pcm,"dataPin").IsAllocated&&
                      !Read<System.Runtime.InteropServices.GCHandle>(pcm,"headerPin").IsAllocated,"pinned buffer leak");
            }
            Console.WriteLine("Direct memory playback: "+elapsed+" ms for 1012 ms of silence, interrupt/restart and cleanup OK");
        }finally{
            cancel();
            bank[key]=original;
        }
    }
    static void Run(){
        Playback();Bundled();NativeBankPlayback();AcrossRestarts();Daily();Messages();Clicks();Startup();AppGreetings();Farewells();Pairs();PreferredReplies();Conversations();
        Console.WriteLine("VoiceClips OK");
    }
}
