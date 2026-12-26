using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// Run against the assembled EXE. Pet(true) has no live application source or profile.
internal static partial class Probe
{
    static Dictionary<string,string> cfg;
    static double now;
    static int samples,lookups;
    static uint pid;
    static string name;
    static string Pose {get{return Read<string>(life,"Pose");}}
    static string Words {get{return Read<string>(life,"Bubble");}}

    static void Advance(double seconds,uint idle=2){
        now+=seconds;
        Call(pet,"RefreshApps",now);
        Call(life,"Tick",seconds,idle,false);
    }
    static void Switch(uint id,string process){
        pid=id;name=process;Advance(0);
    }
    static void Permission(bool initial,bool enable,bool save,bool reset=false){
        // Use the same edit / cancel / save path as the tray. Test mode keeps
        // the dialog invisible and never touches startup or the user's profile.
        Exception error=null;
        pet.Dispatcher.BeginInvoke(new Action(delegate{
            var options=Read<Window>(pet,"dialog");
            try{
                var toggle=Read<Dictionary<string,CheckBox>>(options,"toggles")["appCategory"];
                Check(toggle.IsChecked==initial,"unexpected L1 permission");
                toggle.IsChecked=enable;
                if(reset){
                    Call(options,"Populate",(object)null);
                    Check(toggle.IsChecked==false,"reset must revoke L1");
                }
                int before=samples;
                Call(pet,"RefreshApps",now);
                Check(samples==before,"sampling behind settings");
                if(save)Call(options,"Save",null,null);
                else options.Close();
            }catch(Exception e){error=e;options.Close();}
        }));
        Call(pet,"Edit");
        if(error!=null)throw error;
    }

    static void Recovery(){
        var load=assembly.GetType("Shell").GetMethod("LoadSettings",BindingFlags.Static|BindingFlags.NonPublic);
        string file=Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N")+".ini");
        File.WriteAllText(file+".bak","opacity=63\nappCategory=1\n");
        var restored=(Dictionary<string,string>)load.Invoke(null,new object[]{file});
        Check(restored["opacity"]=="63"&&!restored.ContainsKey("appCategory"),"old backup revived permission");
        File.WriteAllText(file,"opacity=64\nappCategory=1\n");
        restored=(Dictionary<string,string>)load.Invoke(null,new object[]{file});
        Check(restored["opacity"]=="64"&&restored["appCategory"]=="1","valid opt-in did not survive restart");
        Console.WriteLine("Only current settings can grant L1. Backup restores appearance without permission.");
    }

    static void DesktopFrames(){
        // The unshown pet's elapsed clock is at zero. Start in an editor a
        // minute earlier, then exercise the real per-frame path at time zero.
        var diary=new List<string>();
        Set(life,"Record",(Action<string>)diary.Add);
        cfg["appCategory"]="1";now=-60;
        Switch(24,"SumatraPDF");
        Call(pet,"Tick",null,EventArgs.Empty);
        Check(Read<string>(actor,"Pose")=="read"&&diary.Count==0,"L1 reading missing or written to diary");
        pid=25;name="Terraria";
        Call(pet,"Tick",null,EventArgs.Empty);
        Check(actor.Opacity<.5,"no game effect on first frame");
        cfg["appCategory"]="0";
        int before=samples;
        Call(pet,"Tick",null,EventArgs.Empty);
        Check(samples==before&&actor.Opacity==1,"stale effect on first disabled frame");
        Check(!pet.IsVisible,"test unexpectedly showed a desktop window");
        Console.WriteLine("Actual desktop tick, first-frame changes and no diary writes OK.");
    }

    static void FixedPosition(){
        cfg["appCategory"]="1";
        cfg["walkMin"]=cfg["walkMax"]="1";
        Call(life,"Configure",cfg);
        Set(life,"Remind",false);
        Call(life,"Act","auto");
        Switch(26,"explorer");
        Set(life,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,9,0,0)));
        for(int i=0;i<1200;i++){Advance(1,180);Check(Pose!="walk","old setting moved pet");}
        Switch(27,"CS2");
        Check(Pose!="walk","unexpected walk in game");
        Console.WriteLine("Legacy movement settings ignored both on desktop and in game.");
    }

    static void SyntheticProcess(){
        // Check the Windows adapter exclusively against this disposable QA
        // executable. Do not discover or sample the real foreground window.
        var resolve=assembly.GetType("Shell").GetMethod("ProcessName");
        using(var probe=System.Diagnostics.Process.GetCurrentProcess()){
            var actual=(string)resolve.Invoke(null,new object[]{(uint)probe.Id});
            Check(actual==Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location),
                "adapter should return only the executable stem");
        }
        Check(resolve.Invoke(null,new object[]{uint.MaxValue})==null,"vanished process not treated as unknown");
        Console.WriteLine("Name adapter matched the disposable probe and handled a missing PID.");
    }

    static void OfflineReply(){
        string marker="unlisted-"+Guid.NewGuid().ToString("N");
        Switch(30,marker);
        var folder=Path.Combine(Environment.CurrentDirectory,"fiction-"+Guid.NewGuid().ToString("N"));
        var store=Make("ChatStore",folder);
        Check(!Read<bool>(store,"Online")&&!Read<bool>(store,"HasKey"),"expected an offline profile");
        string reply=((Task<string>)Call(store,"ReplyAsync","早安")).GetAwaiter().GetResult();
        Call(life,"Reply",reply);Advance(.1);
        Check(Words!=""&&Words==reply,"unknown app suppressed direct offline reply");
        var settings=new Dictionary<string,string>(cfg);
        Call(life,"Save",settings);
        foreach(var item in settings)
            Check(!item.Key.Contains(marker)&&!item.Value.Contains(marker),"process name stored in settings");
        Call(store,"Flush");
        foreach(string file in Directory.GetFiles(folder))
            Check(!File.ReadAllText(file).Contains(marker),"process name stored in fictional profile");
        Console.WriteLine("Unknown foreground kept offline replies, no process name in settings or fictional profile.");
    }

    static void Run(){
        Recovery();
        SyntheticProcess();
        Init();
        cfg=Read<Dictionary<string,string>>(pet,"cfg");
        Set(life,"Clock",(Func<DateTime>)(()=>new DateTime(2026,6,5,12,0,0)));
        Set(life,"Remind",false);
        // The only two callbacks exposed to the EXE carry a number and an
        // executable stem. The synthetic window has no other readable surface.
        Set(pet,"foreground",(Func<uint>)(()=>{samples++;return pid;}));
        Set(pet,"processName",(Func<uint,string>)(id=>{
            Check(id==pid&&id!=0,"queried a background process");lookups++;return name;
        }));
        Switch(10,"cs2");
        Permission(false,true,false);
        foreach(string invalid in new[]{"","01","true"," 1","2"}){
            cfg["appCategory"]=invalid;
            Permission(false,true,false);
        }
        Check(samples==0&&lookups==0&&actor.Opacity==1,"disabled or cancelled still sampled");
        cfg.Remove("appCategory");
        Switch(11,"WiNwOrD");
        Permission(false,true,true);
        Check(samples==1&&lookups==1,"enable should sample immediately");
        Console.WriteLine("Default, malformed values and cancelled opt-in made zero queries.");

        Call(life,"Greet");
        Advance(35);
        Switch(12,"Code");Advance(20);
        Check(Words==""&&Pose=="desk","rapid editor switches counted as sustained work");
        Advance(30);
        Check(Pose=="read"&&Words=="","quiet reading did not begin");
        Call(life,"Act","stand");Advance(1);
        Check(Pose=="stand","manual stand lost while reading");
        Call(life,"Act","auto");
        Check(Pose=="read","return to automatic accompaniment ignored");
        for(uint i=1;i<=7200;i++){
            Advance(1,i);
            Check(Pose=="read"&&Words=="","idle work interrupted");
        }
        Check(lookups==2,"repeated process queries for unchanged foreground");
        Advance(.1,0);
        Check(Words=="","false welcome on input");
        Call(life,"Tap",false);
        Check(Words!=""&&Pose=="read","direct book interaction lost");
        Console.WriteLine("Two hours of reading, same-category switch, quiet lunch and book touch OK.");

        cfg["opacity"]="72";cfg["pass"]="0";
        Call(pet,"Apply",0);
        double original=actor.Opacity,zoom=Read<double>(actor,"Zoom");
        Switch(13,"CS2");
        Check(actor.Opacity>0&&actor.Opacity<original*.5&&Words!="","game did not dim, or cut off a reply");
        Advance(900,900);
        Check(Pose!="walk"&&Pose!="sleep"&&Words=="","game interrupted");
        Check(cfg["opacity"]=="72"&&cfg["pass"]=="0"&&Read<double>(actor,"Zoom")==zoom,"game rewrote desktop preferences");
        Switch(14,"cs2-notes");
        Check(actor.Opacity==original,"partial name matched or stale game opacity");
        Switch(15,"Yuanshen");
        Check(actor.Opacity<original,"second game");
        Switch(16,null);
        Check(actor.Opacity==original,"process lookup failure kept old game");
        Switch(0,null);
        Advance(7200,7200);
        Check(Pose!="sleep"&&Pose!="walk"&&Words=="","unknown app interrupted");
        OfflineReply();
        Call(life,"Act","knees");
        Switch(17,"Excel");Advance(60);
        Check(Pose=="knees","overrode a manually selected pose");
        Call(life,"Act","stand");
        Switch(18,"Dota2");
        Check(Pose=="stand","overrode requested pose");
        Call(life,"Act","auto");
        Console.WriteLine("Game opacity, immediate restore, missing signal, explicit poses OK.");

        Set(life,"Remind",true);Set(life,"RestMinutes",1);Set(life,"WaterMinutes",2);
        Advance(40);Switch(19,"notepad");Advance(20);
        Check(Pose=="stretch"&&Read<bool>(Read<object>(life,"RestReminder"),"Expanded"),"lost break across switch");
        Switch(20,"unknown");Advance(60,800);
        Check(Pose=="offer"&&Read<bool>(Read<object>(life,"WaterReminder"),"Expanded"),"lost water while idle");
        Call(life,"Focus",1);Advance(60);
        Check(Pose=="offer"&&Words!="","focus timer lost");
        Call(life,"Act","nap");Switch(21,"WINWORD");Advance(80);
        Check(Pose=="sleep","woke a manual nap");
        Call(life,"Act","wake");
        Set(life,"Remind",false);
        Switch(22,"Spotify");Advance(10);
        Check(Words=="","chatter during a brief switch");
        // Include the cooldown after the preceding focus reminder.
        for(int i=0;i<7200&&Words=="";i++)Advance(1,6);
        Check(Words!="","ordinary activity never resumed with foreground music");
        Switch(23,"StarRail");
        Check(Words==""&&actor.Opacity<original,"unsolicited bubble carried into game");
        Console.WriteLine("Work and focus reminders, manual nap and music without video mode OK.");

        int before=samples;
        Permission(true,false,true);
        Check(samples==before&&actor.Opacity==original,"turning off was delayed");
        Advance(60);
        Check(samples==before,"queried after opt-out");
        Call(life,"Greet");Check(Words!="","base companionship not restored");
        before=lookups;
        Permission(false,true,true);
        Check(lookups==before+1&&actor.Opacity<original,"did not resample same PID after opt-in");
        Set(pet,"hidden",true);
        before=samples;Advance(5);
        Check(samples==before,"queried while hidden");
        Set(pet,"hidden",false);
        Call(life,"SetSession",true,null,now);
        Advance(60);
        Call(life,"SetSession",null,false,now);
        Call(life,"SetSession",false,null,now);
        Advance(60);
        Check(samples==before&&actor.Opacity==original,"queried while locked or display off");
        Call(life,"SetSession",null,true,now);
        Advance(1);
        Check(samples==before+1&&actor.Opacity<original,"did not resume after display woke");
        Permission(true,true,true,true);
        Check(cfg["appCategory"]=="0"&&actor.Opacity==1,"reset did not restore default view");
        Console.WriteLine("Opt-out, fresh opt-in and reset OK. No live foreground application queried.");
        DesktopFrames();
        FixedPosition();
    }
}
