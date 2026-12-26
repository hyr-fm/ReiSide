using System;
using System.Collections.Generic;

// One foreground process at a time. Never keep a name, a path or a history.
internal sealed class AppActivity
{
    internal const string Setting="appCategory";
    enum Kind { Off, Unknown, Work, Game, Casual }
    const double SettleSeconds=45;
    Kind kind;
    uint current;
    double since;
    bool settled;

    internal static bool Allowed(Dictionary<string,string> settings){
        // An absent or malformed permission (including a pre-upgrade profile) is off.
        string value;
        return settings!=null&&settings.TryGetValue(Setting,out value)&&value=="1";
    }

    public bool Enabled {get{return kind!=Kind.Off;}}
    public bool Quiet {get{return Enabled&&(kind!=Kind.Casual||!settled);}}
    // Process greetings are one-shot events. The 45 s idle-chat timer
    // cannot be satisfied at launch, even on the Windows desktop.
    public bool BlocksGreeting {get{return kind==Kind.Work||kind==Kind.Game;}}
    public bool Read {get{return kind==Kind.Work&&settled;}}
    public bool Dim {get{return kind==Kind.Game;}}

    public void Update(bool allowed,double now,Func<uint> foreground,Func<uint,string> processName){
        if(!allowed||foreground==null){
            current=0;since=0;settled=false;kind=Kind.Off;
            return;
        }
        uint pid=foreground();
        if(!Enabled||pid!=current){
            // Switching between two editors also starts a new stretch of work.
            current=pid;since=now;
            kind=pid==0?Kind.Unknown:Classify(processName(pid));
        }
        settled=now-since>=SettleSeconds;
    }

    static Kind Classify(string name){
        // Exact process names only. Browsers, launchers and generic hosts tell
        // us nothing about the document, page or game inside them.
        switch((name??"").ToLowerInvariant()){
            case "winword":case "excel":case "powerpnt":case "onenote":
            case "wps":case "et":case "wpp":case "soffice.bin":
            case "notepad":case "notepad++":case "code":case "devenv":
            case "idea64":case "pycharm64":case "typora":case "obsidian":
            case "acrord32":case "acrobat":case "sumatrapdf":
                return Kind.Work;
            case "cs2":case "dota2":case "league of legends":case "overwatch":
            case "valorant-win64-shipping":case "r5apex":case "eldenring":
            case "minecraft.windows":case "stardew valley":case "terraria":
            case "yuanshen":case "genshinimpact":case "starrail":case "zenlesszonezero":
                return Kind.Game;
            case "explorer":case "cloudmusic":case "qqmusic":case "spotify":case "foobar2000":
                return Kind.Casual;
            default:return Kind.Unknown;
        }
    }
}

internal sealed partial class Pet
{
    Func<uint> foreground;
    Func<uint,string> processName;

    void RefreshApps(double now){
        bool dim=life.Apps.Dim;
        life.Apps.Update(!life.Suspended&&!hidden&&dialog==null&&AppActivity.Allowed(cfg),now,foreground,processName);
        if(dim!=life.Apps.Dim)ApplyOpacity();
    }

    void ApplyOpacity(){
        // Do not resize, move or change the saved opacity / click-through choice.
        actor.Opacity=Number("opacity",100,40,100)/100.0*(life.Apps.Dim ? .35 : 1);
    }
}
