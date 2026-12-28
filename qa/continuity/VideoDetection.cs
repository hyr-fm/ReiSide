using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

// Exercise the built EXE with opaque session tokens and invented counter
// samples. This test doesn't open a player or query live media/performance data.
internal static partial class Probe
{
    static object activity;
    static object Lookup(string method,string value){
        return assembly.GetType("VideoActivity",true).GetMethod(method,
            BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{value});
    }
    static string Player(string id){return (string)Lookup("Player",id);}
    static int Decoder(string key){return (int)Lookup("DecoderPid",key);}
    static void Observe(double now,object only,bool display,params string[] processes){
        var players=new List<string>();
        foreach(string process in processes){
            string family=Player(process);
            if(family!=null)players.Add(family);
        }
        Call(activity,"Observe",now,only,display,players);
    }
    static bool Watching(object session,string id){
        return (bool)Call(activity,"Playing",session,Player(id));
    }
    static bool WithoutSession {get{return Read<bool>(activity,"WithoutSession");}}

    static void CheckItems(){
        var item=Make("VideoPlayback");
        var first=new object();var second=new object();
        object last=null;
        Func<object,string,int,double,double,bool> changed=(token,player,pid,length,position)=>{
            object current=Call(item,"Follow",token,player,pid,length,position);
            Check(current!=null,"empty video token");
            bool next=last!=null&&current!=last;
            last=current;
            return next;
        };
        Check(!changed(first,"msedge",0,30,11),"initial playback");
        Check(!changed(first,"msedge",0,30,0),"seek to start");
        Check(!changed(first,"msedge",0,0,-1),"empty timeline");
        Check(changed(first,"msedge",0,18,0),"playlist with reused session");
        Check(!changed(first,"msedge",0,18,1),"same item reported twice");
        Check(changed(second,"msedge",0,18,0),"equal-length video in new tab");
        Check(!changed(null,"msedge",71,0,-1),"brief loss of Edge controls");
        Check(!changed(second,"msedge",0,18,2),"same session returned");
        Check(!changed(null,"msedge",72,0,-1),"compared decoder across a native session");
        Check(!changed(null,"msedge",72,0,-1),"same fallback decoder");
        Check(changed(null,"msedge",73,0,-1),"new decoder after controls disappeared");
        Check(!changed(null,"msedge",0,0,-1),"ambiguous decoder");
        Check(!changed(null,"msedge",74,0,-1),"compared decoder across ambiguous samples");
        Check(changed(null,"thunder",82,0,-1),"switch to player without controls");
        Check(!changed(null,"thunder",82,0,-1),"same decoder");
        Check(changed(null,"thunder",83,0,-1),"new player process");
        Call(item,"DecoderStopped");
        Check(changed(null,"thunder",83,0,-1),"decoder restart within grace period");
        Check(changed(null,"baidunetdisk",88,0,-1),"switch between decoders");
        Call(item,"Clear");
        Check(changed(null,"baidunetdisk",88,0,-1),"old identity after end");
        Console.WriteLine("Next video | seek, playlist, equal lengths, switch player, decoder restart and end OK");
    }
    static void CheckDelivery(){
        // Inject completed reads. Never let this test start a Windows query.
        var poller=Make("VideoSessions");
        var reader=Activator.CreateInstance(assembly.GetType("VideoSessions+WindowsReader",true),true);
        Set(poller,"reader",reader);Set(poller,"nextRead",double.MaxValue);
        var signal=assembly.GetType("VideoSignal",true);
        var ready=typeof(System.Threading.Tasks.Task).GetMethod("FromResult").MakeGenericMethod(signal)
            .Invoke(null,new[]{Enum.Parse(signal,"Playing")});
        Func<object,double,object> deliver=(item,age)=>{
            Set(reader,"Item",item);
            Set(poller,"reading",Read<object>(poller,"activity"));
            Set(poller,"started",10.0-age);Set(poller,"pending",ready);
            return Call(poller,"Poll",10.0);
        };
        object first=new object(),next=new object();
        Check(deliver(first,.1).ToString()=="Playing","first accepted item");
        Check(deliver(next,4)==null,"accepted stale sample");
        Check(deliver(next,.1).ToString()=="Next","discarded sample consumed the switch");
        Check(deliver(next,.1).ToString()=="Playing","switch repeated");
        Console.WriteLine("Delayed poll | delivery after a stale sample, once only OK");
    }

    static void Preference(bool initial,bool enabled,bool save){
        Exception failure=null;
        pet.Dispatcher.BeginInvoke(new Action(delegate{
            var dialog=Read<Window>(pet,"dialog");
            try{
                var toggle=Read<Dictionary<string,CheckBox>>(dialog,"toggles")["enhancedVideo"];
                Check(toggle.IsChecked==initial,"video preference on open");
                toggle.IsChecked=enabled;
                if(save)Call(dialog,"Save",null,null);
                else dialog.Close();
            }catch(Exception e){failure=e;dialog.Close();}
        }));
        Call(pet,"Edit");
        if(failure!=null)throw failure;
        object video=Read<object>(pet,"video");
        Check((Read<object>(video,"activity")!=null)==(save?enabled:initial),"live video preference");
        Check(!Read<bool>(Read<object>(life,"Apps"),"Enabled"),"enabled unrelated foreground lookup");
    }

    static void Run(){
        CheckItems();
        CheckDelivery();
        activity=Make("VideoActivity");
        var edge=new object();
        var other=new object();
        const string key="pid_1432_luid_0x00000000_0x00001234_phys_0_eng_7_engtype_";
        foreach(string name in new[]{"VideoDecode","video decode","Video Codec Engine","VideoCodec"})
            Check(Decoder(key+name)==1432,"missed engine "+name);
        foreach(string name in new[]{"3D","VideoEncode","Video Processing","Copy","Video JPEG 0"})
            Check(Decoder(key+name)==0,"accepted unrelated engine "+name);
        Check(Decoder("pid_bad_engtype_VideoDecode")==0&&Decoder("unknown")==0,"malformed counter");
        Check(Player("msedge.exe")==Player("MSEdge")&&Player(".edgeprofile123.Default")=="msedge","Edge profile");
        Check(Player(@"C:\Example\PotPlayerMini64.exe")=="potplayer","player path");
        foreach(string app in new[]{null,"","Spotify","cloudmusic.exe","QQMusic","NotEdge","Thunderbird","Game"})
            Check(Player(app)==null,"unrelated app: "+app);

        Observe(0,edge,true);
        Observe(1,edge,true);
        Check(!Watching(edge,"MSEdge"),"inherited screen request at launch");
        Observe(1.5,null,false);
        Observe(2,edge,false);
        Check(!Watching(edge,"MSEdge"),"browser audio");
        Observe(3,edge,false,"msedge.exe");
        Check(!Watching(edge,"MSEdge"),"browser audio plus one preview frame");
        Observe(4,edge,false);
        Check(!Watching(edge,"MSEdge"),"stale decoder");
        Observe(5,edge,false,"msedge.exe");
        Observe(6,edge,false,"msedge.exe");
        Check(Watching(edge,"MSEdge")&&!Watching(other,"chrome")&&!WithoutSession,"decoder ownership");
        Observe(7,null,true);
        Observe(9,edge,true);
        Check(!Watching(edge,"MSEdge")&&!WithoutSession,"unrelated display request");
        Observe(10,null,false);
        Observe(11,other,true);
        Check(!Watching(other,"Quark.Player"),"single display pulse");
        Observe(12,other,true);
        Check(Watching(other,"Quark.Player")&&!Watching(edge,"MSEdge"),"software video start");
        Observe(13,other,true);
        Check(Watching(other,"Quark.Player"),"software video continuation");
        Check(!Watching(edge,"MSEdge"),"unrelated app borrowed a screen request");
        Observe(14,null,false);
        Observe(15,null,true);
        Observe(16,null,true);
        Check(!Watching(edge,"MSEdge")&&!WithoutSession,"ambiguous audio sessions");
        Observe(17,null,true,"APlayer.exe");
        Check(!WithoutSession,"thumbnail");
        Observe(18,null,true,"BaiduNetdiskUnite");
        Check(!WithoutSession,"two different decoders");
        Observe(19,null,true,"BaiduNetdiskUnite");
        Check(WithoutSession&&!(bool)Call(activity,"Decoding","msedge"),"Baidu player behind paused browser");
        Check((string)Call(activity,"UnreportedPlayer","msedge")=="baidunetdisk","decoder fallback identity");
        Observe(20,null,false,"BaiduNetdiskUnite");
        Check(!WithoutSession,"no screen request");
        Observe(21,null,true,"APlayer");
        Observe(22,null,true,"APlayer");
        Check(WithoutSession&&Player("Xmp")==Player("APlayer"),"Thunder player without session");
        Observe(50,null,true,"APlayer");
        Check(!WithoutSession,"stale activity after sleep");
        Observe(51,null,true,"Game");
        Observe(52,null,true,"Game");
        Check(!WithoutSession,"full-screen game");
        Observe(53,null,false);
        Observe(54,edge,true);
        Observe(55,edge,true,"APlayer");
        Check(!Watching(edge,"MSEdge")&&!WithoutSession,"another player decoded a preview during browser audio");
        Observe(56,edge,true,"APlayer");
        Check(!Watching(edge,"MSEdge")&&WithoutSession,"browser audio stole another player's video");
        Console.WriteLine("Video detection | browser video/audio, Quark, Thunder, Baidu, unrelated sessions, sleep OK");

        Init();
        try{
            Set(pet,"video",Make("VideoSessions"));
            Preference(true,false,false);
            Preference(true,false,true);
            Preference(false,true,true);
            Console.WriteLine("Video settings | default, cancel, disable and re-enable, foreground recognition stays off");
        }finally{pet.Close();}
    }
}
