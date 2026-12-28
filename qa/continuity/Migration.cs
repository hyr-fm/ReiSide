using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

internal static partial class Probe {
    static string AppName(){
        return (string)assembly.GetType("Shell").GetField("AppName",BindingFlags.Static|BindingFlags.NonPublic).GetRawConstantValue();
    }
    static string SendOffline(object store,string words){
        Check(!Read<bool>(store,"Online")&&!Read<bool>(store,"HasKey"),"offline only");
        return ((Task<string>)Call(store,"ReplyAsync",words)).GetAwaiter().GetResult();
    }
    static object ProfileCall(string method,params object[] args){
        return assembly.GetType("Shell").GetMethod(method,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);
    }
    const string prefs="下雨时喜欢和凌波丽看书", journal="今天把书借给了凌波丽。", note="凌波丽送给我的书签是蓝色的";
    static object ReopenChat(string root,DateTime met,List<string> transcript){
        string dir=(string)ProfileCall("ChatDirectory",root);
        Check(dir==Path.Combine(root,"ReiCompanion","chat"),"chat path changed");
        var store=Make("ChatStore",dir);
        Check(!Read<bool>(store,"FirstRun")&&Read<DateTime>(store,"MetDate")==met,"lost relationship date or onboarding");
        Check(Read<string>(store,"Nickname")=="青禾"&&Read<string>(store,"Preferences")==prefs,"profile changed");
        var lines=Read<IList>(store,"History");
        Check(lines.Count==transcript.Count,"chat length changed");
        for(int i=0;i<lines.Count;i++)
            Check(Read<bool>(lines[i],"IsUser")==(i%2==0)&&Read<string>(lines[i],"Text")==transcript[i],"chat changed at "+i);
        Check(Read<IEnumerable>(store,"Diary").Cast<object>().Any(d=>
            Read<DateTime>(d,"Date")==met&&Read<string>(d,"Text")==journal),"edited diary changed");
        var memories=Read<IEnumerable>(store,"Memories").Cast<object>().Select(m=>Read<string>(m,"Text")).ToList();
        Check(memories.Any(t=>t.Contains("桂花乌龙"))&&memories.Contains(note),"lost or rewritten long-term memory");
        return store;
    }
    static Dictionary<string,string> ReopenSettings(string root,double score,Version old,bool enhanced){
        var cfg=(Dictionary<string,string>)ProfileCall("LoadFrom",root);
        var next=Make("Life",cfg);
        Check(Read<double>(next,"Affection")==score,"affection changed");
        Check(Read<int>(next,"Talk")==2&&!Read<bool>(next,"Remind")&&Read<int>(next,"RestMinutes")==55&&
            Read<int>(next,"WaterMinutes")==75,"lost reminder settings");
        Check(cfg["date_yesterday"]=="20260605","daily ritual state");
        Init();
        var transient=Read<Dictionary<string,string>>(pet,"cfg");
        foreach(var pair in cfg)transient[pair.Key]=pair.Value;
        Check((bool)Call(pet,"Flag","enhancedVideo")==enhanced,"lost enhanced video default or preference");
        Check((bool)Call(pet,"Flag","voiceOnExit")==!(old.Minor==1&&old.Build>=9),"lost goodbye preference or default");
        if(old.Minor==1&&old.Build>=8){
            Check(cfg["voiceSlot_欢迎回来"]=="2"&&cfg["voicePace"]=="2"&&
                (bool)Call(pet,"Flag","appCategory")&&!(bool)Call(pet,"Flag","voiceOnLaunch")&&
                !(bool)Call(pet,"Flag","localVoice"),"app and voice preferences changed");
        }
        Call(pet,"Apply",0);Call(pet,"Outfit",Call(pet,"Number","outfit",0,0,4));
        Check(Read<double>(actor,"Zoom")==1.4&&Read<int>(Read<object>(actor,"Art"),"Id")==5,"view preferences");
        Check(!pet.Topmost&&!(bool)Call(pet,"Flag","pass"),"desktop flags");
        return cfg;
    }
    static void Run(){
        Check(File.Exists(previousPath)&&!string.Equals(previousPath,inputPath,StringComparison.OrdinalIgnoreCase),
            "supply a separate older production build via -PreviousExe");
        var current=assembly;
        assembly=Assembly.Load(File.ReadAllBytes(previousPath));
        string version=assembly.GetName().Version.ToString();
        var old=assembly.GetName().Version;
        bool supported=version=="2.0.0.0"||version=="2.0.1.0"||
            (old.Major==2&&old.Minor==1&&old.Build>=1&&old.Build<=11&&old.Revision==0);
        Check(supported&&AppName()=="ReiCompanion","use a production 2.0, 2.0.1 or 2.1.1 through 2.1.11 build");
        string root=Path.Combine(Environment.CurrentDirectory,"upgrade-"+Guid.NewGuid().ToString("N"));
        string profile=Path.Combine(root,AppName());
        var store=Make("ChatStore",Path.Combine(profile,"chat"));
        Check(Read<bool>(store,"FirstRun"),"mock store must start empty");
        DateTime met=DateTime.Today.AddDays(-8);
        Set(Read<object>(store,"state"),"Met",met);
        Call(store,"SetProfile","青禾",prefs);
        var transcript=new List<string>();
        foreach(string words in new[]{"凌波丽，你在吗？","记住，我喜欢桂花乌龙。","记住，"+note}){
            transcript.Add(words);transcript.Add(SendOffline(store,words));
        }
        Call(store,"SaveDiary",met,journal);
        Call(store,"Record","walk");Call(store,"Flush");
        var cfg=new Dictionary<string,string>{{"scale","140"},{"pass","0"},{"top","0"},{"outfit","4"},
            {"hoodDown","1"},{"talk","2"},{"Affection","33.5"},{"Remind","0"},{"WaterMinutes","75"},
            {"RestMinutes","55"},{"date_yesterday","20260605"}};
        if(old.Minor==1&&old.Build>=8){
            cfg["appCategory"]="1";cfg["localVoice"]="0";cfg["voiceOnLaunch"]="0";
            cfg["voicePace"]="2";cfg["voiceSlot_欢迎回来"]="2";
        }
        if(old.Minor==1&&old.Build>=9)cfg["voiceOnExit"]="0";
        var before=Make("Life",cfg);Call(before,"Act","eat");Call(before,"Save",cfg);
        double score=Read<double>(before,"Affection");
        Check(score>33.5,"old interaction did not change affection");
        // The released Shell.Save always writes to real AppData. Reproduce its INI format here.
        File.WriteAllLines(Path.Combine(profile,"settings.ini"),cfg.Select(p=>
            Uri.EscapeDataString(p.Key)+"="+Uri.EscapeDataString(p.Value)));
        Console.WriteLine("Old build {0} | temporary chat written, nickname {1}, affection {2}",version,Read<string>(store,"Nickname"),score);

        assembly=current;
        Check(AppName()=="ReiCompanion","profile key changed");
        var restored=ReopenChat(root,met,transcript);
        var handoff=ReopenSettings(root,score,old,true);
        string question="你还记得我喜欢什么吗？";
        string line=SendOffline(restored,question);
        Check(line.Contains("桂花乌龙"),"forgot taste");
        transcript.Add(question);transcript.Add(line);
        Call(restored,"Flush");
        var next=Make("Life",handoff);
        Call(next,"Act","eat");Call(next,"Save",handoff);
        double updated=Read<double>(next,"Affection");
        Check(updated>score,"new interaction did not change affection");
        handoff["enhancedVideo"]="0";
        ProfileCall("SaveTo",root,handoff);
        ReopenChat(root,met,transcript);
        ReopenSettings(root,updated,old,false);
        Check(Directory.GetDirectories(root).Length==1&&Directory.GetFiles(root,"chat.json",SearchOption.AllDirectories).Length==1,
            "duplicate profile");
        Console.WriteLine("New build | "+line);
        Console.WriteLine("Upgrade and reopen OK | chat, edited diary, nickname, preferences, memory, met date, affection, reminders, talk, daily flag, zoom, outfit, hood, pass, topmost, enhanced video default and opt-out");
        Console.WriteLine("One fictional profile, isolated chat.json and settings.ini. No live AppData or registry changes.");
    }
}
