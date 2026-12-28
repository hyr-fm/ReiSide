using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using Windows.Media;
using Windows.Media.Playback;

// Opt-in Windows integration test. Publish only our own source-free sessions.
// No media file, title, sound, screen capture or changes to any other player.
internal static partial class Probe
{
    static bool expectedPass;
    static void Expect(string stage,bool watching,bool paused=false,bool throughout=false,string idle="read",double hold=3){
        var timer=Stopwatch.StartNew();
        string pose=watching||paused?"knees":idle;
        bool correct;
        do{
            Call(pet,"Tick",null,EventArgs.Empty);
            correct=Read<bool>(life,"Watching")==watching&&Read<bool>(life,"WatchPaused")==paused
                &&Read<bool>(pet,"PassThrough")==expectedPass&&Read<string>(actor,"Pose")==pose
                &&Read<int>(actor,"Transition")<0;
            Check(Read<string>(life,"Bubble")=="","unexpected automatic greeting: "+stage);
            if(throughout)Check(correct,"unexpected switch: "+stage);
            else if(correct)break;
            Thread.Sleep(32);
        }while(timer.Elapsed.TotalSeconds<(throughout?hold:8));
        Check(correct,"no response: "+stage+" | pose="+Read<string>(actor,"Pose")+
            " watching="+Read<bool>(life,"Watching")+" paused="+Read<bool>(life,"WatchPaused")+
            " pass="+Read<bool>(pet,"PassThrough"));
        Console.WriteLine("Windows SMTC | "+stage+" | "+Read<string>(actor,"Pose")+" | "+timer.ElapsedMilliseconds+" ms");
    }
    static void SettingsPlayback(SystemMediaTransportControls controls){
        Call(life,"Act","stand");
        Expect("standing before settings",false,idle:"stand");
        Exception failure=null;
        pet.Dispatcher.BeginInvoke(new Action(delegate{
            var options=Read<Window>(pet,"dialog");
            try{
                Check(options.IsVisible,"settings dialog did not open");
                controls.PlaybackStatus=MediaPlaybackStatus.Playing;Expect("start in settings",true);
                controls.PlaybackStatus=MediaPlaybackStatus.Paused;Expect("pause in settings",false,true);
                var reader=Read<object>(pet,"video");
                Call(reader,"Configure",false);
                // Exceed the five-second grace period so a lost session
                // cannot look like a correctly maintained pause.
                Expect("native pause without enhanced checks",false,true,true,hold:6);
                controls.PlaybackStatus=MediaPlaybackStatus.Playing;Expect("resume in settings",true);
                controls.PlaybackStatus=MediaPlaybackStatus.Stopped;Expect("stand again in settings",false,idle:"stand");
                Call(reader,"Configure",true);
            }catch(Exception e){failure=e;}
            finally{options.Close();}
        }));
        Call(pet,"Edit");
        if(failure!=null)throw failure;
        Call(life,"Act","read");
        Expect("return to reading",false);
    }
    static void CheckWatchTap(bool paused){
        Call(pet,"Tap",paused);
        Set(pet,"lastPaint",-99.0);
        Call(pet,"Tick",null,EventArgs.Empty);
        string line=Read<string>(life,"Bubble");
        Check(line!=""&&message.Text==line,"missing watch reply");
        bool breakLine=line.Contains("等你")||line.Contains("歇")||line.Contains("不着急");
        Check(breakLine==paused&&Read<string>(actor,"Pose")=="knees"&&
              Read<string>(pet,"reactionPose")==null,"wrong playback response: "+line);
        Call(life,"ClearBubble");
        Console.WriteLine("Windows SMTC | {0} tap | knees | {1}",paused?"paused":"playing",line);
    }
    static void Timeline(SystemMediaTransportControls controls,int seconds,int position){
        controls.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties{
            StartTime=TimeSpan.Zero,MinSeekTime=TimeSpan.Zero,Position=TimeSpan.FromSeconds(position),
            EndTime=TimeSpan.FromSeconds(seconds),MaxSeekTime=TimeSpan.FromSeconds(seconds)
        });
    }
    static void SwitchAfterExit(SystemMediaTransportControls first,SystemMediaTransportControls second){
        Timeline(first,90,15);
        first.PlaybackStatus=MediaPlaybackStatus.Playing;
        Expect("before manual exit",true);
        Call(life,"SetWatching",false);Call(life,"ClearBubble");
        Expect("same item stays dismissed",false);
        Timeline(first,90,0);
        Expect("seek does not rearm",false,false,true);
        Timeline(first,55,0);
        Expect("new item in same session",true);
        first.PlaybackStatus=MediaPlaybackStatus.Paused;
        Expect("pause before exit",false,true);
        Call(life,"SetWatching",false);Call(life,"ClearBubble");
        Expect("dismissed during pause",false);
        first.PlaybackStatus=MediaPlaybackStatus.Playing;
        Expect("resume does not rearm",false,false,true);
        first.PlaybackStatus=MediaPlaybackStatus.Paused;
        Timeline(second,55,0);
        second.PlaybackStatus=MediaPlaybackStatus.Playing;
        Expect("same length in another session",true);
        second.PlaybackStatus=MediaPlaybackStatus.Stopped;
        Expect("second session ended",false);
        first.PlaybackStatus=MediaPlaybackStatus.Stopped;
        second.PlaybackStatus=MediaPlaybackStatus.Paused;
    }
    static void Run(){
        var check=assembly.GetType("VideoSessions").GetMethod("NeedsEvidence",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(MediaPlaybackType? type in new MediaPlaybackType?[]{null,MediaPlaybackType.Unknown,MediaPlaybackType.Music,MediaPlaybackType.Video,MediaPlaybackType.Image}){
            bool expected=type!=MediaPlaybackType.Video&&type!=MediaPlaybackType.Image;
            Check((bool)check.Invoke(null,new object[]{type})==expected,"unexpected media type policy: "+type);
        }
        // Check only the public playback state before publishing test sessions.
        // Never pause a user's video or take it over to run this test.
        var existing=Make("VideoSessions");
        var probe=Stopwatch.StartNew();
        // Allow the session manager to initialize, then take a baseline
        // and two decoder samples before deciding the desktop is idle.
        while(probe.Elapsed.TotalSeconds<5){
            var signal=Call(existing,"Poll",probe.Elapsed.TotalSeconds);
            if(signal!=null)Check(signal.ToString()!="Playing"&&signal.ToString()!="Next","video already playing, skipping the isolated Windows test");
            Thread.Sleep(50);
        }
        Init();
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        Check(!Read<bool>(pet,"PassThrough"),"first launch must be interactive");
        Call(life,"Act","read");
        Set(pet,"video",Make("VideoSessions"));
        Read<Stopwatch>(pet,"elapsed").Start();
        try{
            using(var background=new MediaPlayer())
            using(var player=new MediaPlayer()){
                background.CommandManager.IsEnabled=false;
                var other=background.SystemMediaTransportControls;
                player.CommandManager.IsEnabled=false;
                var controls=player.SystemMediaTransportControls;
                try{
                    other.IsEnabled=true;other.IsPlayEnabled=true;other.IsPauseEnabled=true;
                    other.DisplayUpdater.Type=MediaPlaybackType.Video;other.DisplayUpdater.Update();
                    other.PlaybackStatus=MediaPlaybackStatus.Paused;
                    controls.IsEnabled=true;controls.IsPlayEnabled=true;controls.IsPauseEnabled=true;
                    var display=controls.DisplayUpdater;
                    display.Type=MediaPlaybackType.Music;display.Update();
                    controls.PlaybackStatus=MediaPlaybackStatus.Playing;
                    Expect("music + unrelated paused video",false,false,true);
                    controls.PlaybackStatus=MediaPlaybackStatus.Stopped;
                    display.Type=MediaPlaybackType.Video;display.Update();
                    SettingsPlayback(controls);
                    SwitchAfterExit(controls,other);
                    object water=Read<object>(life,"WaterReminder"),rest=Read<object>(life,"RestReminder");
                    foreach(bool mute in new[]{false,true}){
                        player.IsMuted=mute;
                        expectedPass=mute;
                        cfg["pass"]=expectedPass?"1":"0";
                        string mode=mute?"muted":"normal";
                        controls.PlaybackStatus=MediaPlaybackStatus.Playing;Expect(mode+" start",true);CheckWatchTap(false);
                        Call(life,"Tick",7200.0,7200u,false);
                        Check(Read<bool>(water,"Pending")&&Read<bool>(rest,"Pending")&&
                            !Read<bool>(water,"Expanded")&&!Read<bool>(rest,"Expanded"),"missing watch markers");
                        controls.PlaybackStatus=MediaPlaybackStatus.Paused;Expect(mode+" pause",false,true);CheckWatchTap(true);
                        Check(Read<bool>(water,"Expanded")&&Read<bool>(rest,"Expanded"),"missing pause cards");
                        Call(water,"Complete");Call(rest,"Complete");
                        Expect(mode+" handled",false,true);
                        controls.PlaybackStatus=MediaPlaybackStatus.Playing;Expect(mode+" resume",true);CheckWatchTap(false);
                        controls.PlaybackStatus=MediaPlaybackStatus.Stopped;Expect(mode+" stop",false);
                        Check(!Read<bool>(life,"ShowReminders"),"replayed handled cards");
                    }
                    controls.PlaybackStatus=MediaPlaybackStatus.Playing;Expect("player returns",true);
                    controls.PlaybackStatus=MediaPlaybackStatus.Changing;Expect("buffering",true,false,true);
                    controls.PlaybackStatus=MediaPlaybackStatus.Paused;Expect("pause after buffering",false,true);
                    controls.PlaybackStatus=MediaPlaybackStatus.Playing;Expect("resume after buffering",true);
                    controls.IsEnabled=false;
                    Expect("player disappears",false);
                }finally{
                    other.PlaybackStatus=MediaPlaybackStatus.Closed;
                    other.IsEnabled=false;
                    controls.PlaybackStatus=MediaPlaybackStatus.Closed;
                    controls.IsEnabled=false;
                }
            }
        }finally{pet.Close();}
    }
}
