using System;
using System.Collections.Generic;
using System.IO;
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
    static void Run(){
        Check(File.Exists(previousPath),"supply -PreviousExe from the 2.0 release");
        var current=assembly;
        assembly=Assembly.Load(File.ReadAllBytes(previousPath));
        Check(assembly.GetName().Version.ToString()=="2.0.0.0"&&AppName()=="ReiCompanion","use a production 2.0 build");
        string dir=Path.Combine(Environment.CurrentDirectory,"upgrade-"+Guid.NewGuid().ToString("N"),AppName(),"chat");
        var store=Make("ChatStore",dir);
        Check(Read<bool>(store,"FirstRun"),"mock store must start empty");
        Call(store,"SetProfile","青禾","下雨时喜欢看书");
        SendOffline(store,"记住，我喜欢桂花乌龙。");
        Call(store,"Record","walk");Call(store,"Flush");
        var cfg=new Dictionary<string,string>{{"scale","140"},{"pass","0"},{"top","0"},{"outfit","4"},
            {"hoodDown","1"},{"talk","2"},{"Affection","33.5"},{"RestMinutes","55"},{"date_yesterday","20260605"}};
        var before=Make("Life",cfg);Call(before,"Act","eat");Call(before,"Save",cfg);
        double score=Read<double>(before,"Affection");
        var handoff=new Dictionary<string,string>(cfg);
        Console.WriteLine("Old build | temporary chat written, nickname {0}, affection {1}",Read<string>(store,"Nickname"),score);
        assembly=current;
        Check(AppName()=="ReiCompanion","profile key changed");
        var restored=Make("ChatStore",dir);
        Check(!Read<bool>(restored,"FirstRun"),"incorrect onboarding");
        Check(Read<string>(restored,"Nickname")=="青禾","lost nickname");
        string line=SendOffline(restored,"你还记得我喜欢什么吗？");
        Check(line.Contains("桂花乌龙"),"forgot taste");
        var next=Make("Life",handoff);
        Check(Read<double>(next,"Affection")==score&&score>33.5,"affection changed");
        Check(Read<int>(next,"Talk")==2&&Read<int>(next,"RestMinutes")==55,"lost reminder settings");
        Call(next,"Save",handoff);
        Check(handoff["date_yesterday"]=="20260605","daily ritual state");
        Init();
        var transient=Read<Dictionary<string,string>>(pet,"cfg");
        foreach(var pair in handoff)transient[pair.Key]=pair.Value;
        Call(pet,"Apply",0);Call(pet,"Outfit",4);
        Check(Read<double>(actor,"Zoom")==1.4&&Read<int>(Read<object>(actor,"Art"),"Id")==5,"view preferences");
        Check(!pet.Topmost&&!(bool)Call(pet,"Flag","pass"),"desktop flags");
        Console.WriteLine("New build | "+line);
        Console.WriteLine("Shared profile key, nickname, preference, affection, reminder, talk, daily flag, zoom, hood, pass and topmost OK");
        Console.WriteLine("Used an isolated 2.0 ChatStore and a copied settings dictionary. No live AppData or registry entry was opened or changed.");
    }
}
