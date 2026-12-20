using System;
using System.ComponentModel;
using System.Windows;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Threading;

internal sealed partial class Pet
{
    ChatStore store;
    ChatWindow chat;
    Trail trail;
    WalkStop walkStop;
    int seen;
    double homeCenter,pressTime,exitTime,clickDue,refreshAt,prevX,strokePeak,strokeAt,strokeTotal;
    bool introPending,longPress,leaving,near,strokeRight;
    string pending,clickZone;
    Point lastPress;

    void SetupCompanion(){
        life.DeskRequest=delegate(string action){
            if(action=="home"){ReturnToSpot();return;}
            cfg["hoodDown"]=action=="down"?"1":"0";Outfit(4);Dirty();
        };
        if(testing)return;
        var dir=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),Shell.AppName,"chat");
        store=new ChatStore(dir);
        store.ResetOccurred+=delegate{
            life.ResetBond();actor.HeartUntil=0;pending=null;until=0;Save();
        };
        life.Record=delegate(string action){store.Record(action);Dirty();};
        Sync(); if(!store.FirstRun)life.Greet();
    }
    void Sync(){
        life.Nick=store.Nickname;life.Days=store.Days;life.Yesterday=store.YesterdayMood;
        store.Affection=life.Affection;
    }
    void OpenChat(string page){
        if(testing){if(page=="chat")openCount++;return;}
        if(closed||leaving)return;
        actor.TouchPad=Rect.Empty;pending=null;
        introPending=false;
        Dispatcher.BeginInvoke(new Action(delegate{
            if(closed||leaving)return;
            if(chat==null){
                chat=new ChatWindow(store,delegate(string reply){
                    if(closed||leaving)return;
                    Sync();until=0;
                    string shortText=(reply??"").Trim().Replace("\r","").Replace("\n"," ");
                    var chars=new StringInfo(shortText);
                    if(chars.LengthInTextElements>27)shortText=chars.SubstringByTextElements(0,26)+"…";
                    life.Reply(shortText);Dirty();
                });
                chat.MoodChanged+=delegate(string mood){if(!closed&&!leaving)life.Emotion(mood);};
                chat.RepliedTo+=delegate(string input){
                    if(closed||leaving)return;
                    int before=life.Generation;
                    life.ReactToMessage(input);
                    if(life.Generation!=before&&life.Pose=="hand")actor.HeartUntil=phase+1.55;
                };
            }
            Sync();life.Reconnect();
            chat.PassThrough=Flag("pass");
            chat.OpenPage(page);
        }));
    }
    void OnLeaving(object sender,CancelEventArgs e){
        if(testing||hidden||fullscreen||!IsVisible||leaving||life.Talk==0||life.Napping)return;
        e.Cancel=true;leaving=true;pending=null;locked=false;
        if(chat!=null)chat.Hide();
        exitTime=elapsed.Elapsed.TotalSeconds+1.8;
        Do("goodbye");
    }
    void HomeAnchor(){
        homeCenter=Left+Width/2;trail=null;
        if(life.Pose=="walk")life.Act("auto");
    }
    void ReturnToSpot(){
        hidden=false;life.Act("auto");
        Move(homeCenter-Width/2,Top);VisibilityCheck();Dirty();
    }
    static bool Upright(string pose){
        return pose=="stand"||pose=="walk"||pose=="wave"||pose=="stretch"||pose=="hair"||pose=="aside"||
            pose=="offer"||pose=="hand";
    }
    void StartTrail(){
        walkStop=null;actor.Landing=null;
        double radius=Get("free","0")=="1"?100000:Number("radius",300,80,800);
        Rect area=Shell.Here(this);
        double lo=Math.Max(area.Left+Width/2,homeCenter-radius);
        double hi=Math.Min(area.Right-Width/2,homeCenter+radius);
        if(hi<=lo){homeCenter=Left+Width/2;lo=hi=homeCenter;}
        double here=Left+Width/2;
        double budget=life.Remaining-(actor.Transition>=0?.65:0);
        trail=new Trail(here,Math.Min(here,lo),Math.Max(here,hi),Number("speed",Trail.DefaultPace,10,90),budget,actor.Zoom,random);
        actor.SectionSteps=0;actor.FootCorrection=0;
        actor.Turn=.5;actor.StepsTaken=actor.RestAge=0;actor.Rest=null;actor.Leftward=trail.Leftward;
    }
    bool CompleteStep(string next,double dt){
        if(actor.Pose!="walk"||actor.Transition>=0||
            (next!="desk"&&next!="read"&&next!="knees"&&next!="stand")){
            walkStop=null;actor.Landing=null;return false;
        }
        if(walkStop==null){
            if(trail==null)return false; // An automatic landing has already turned.
            walkStop=new WalkStop(actor);trail=null;
            actor.Rest=null;actor.RestAge=0;
        }
        if(walkStop.Advance(actor,dt))return true;
        walkStop=null;
        return false;
    }
    void FollowTrail(double dt){
        if(trail==null)StartTrail();
        trail.Step(dt);
        actor.Turn=trail.Turn;actor.Leftward=trail.Leftward;actor.Rest=trail.Rest;
        actor.RestAge=trail.RestAge;actor.StepsTaken=trail.PhaseDistance;
        actor.SectionSteps=trail.SectionSteps;
        actor.StepWidth=trail.StepWidth/actor.Zoom;
        // Keep the text-bearing window on the physical pixel grid. Only the
        // foot anchors compensate for its fractional position on this path.
        double dpi=System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        double ideal=trail.X-Width*.5,snapped=Math.Round(ideal*dpi)/dpi;
        actor.FootCorrection=(trail.Leftward?-1:1)*(ideal-snapped)/actor.Zoom;
        if(Math.Abs(snapped-Left)>.001){Move(snapped,Top);Dirty();}
        if(trail.Complete){life.SettleWalk();trail=null;Dirty();}
    }
    string Zone(Point p){
        var b=actor.Target;
        if(b.Width<=0||b.Height<=0)return "head";
        double y=(p.Y-b.Top)/b.Height,x=(p.X-b.Left)/b.Width;
        if((actor.Pose=="read"||actor.Pose=="listen")&&y>.24&&y<.58)return "book";
        if((actor.Pose=="drink"||actor.Pose=="offer")&&y>.12&&y<.48)return "cup";
        if(actor.Pose=="hand"&&y>.17&&y<.54)return "hand";
        if(actor.Pose=="desk"){
            if(y<.26&&x>.17&&x<.74)return "head";
            if(y<.38&&x>.46)return "shoulder";
            if(y<.52)return "hand";
        }
        if(y<(actor.Pose=="knees"?.36:Upright(actor.Pose)?.18:.235))return "head";
        if(y<(Upright(actor.Pose)?.31:.39))return "shoulder";
        if(y<.60&&(x<.4||x>.60||!Upright(actor.Pose)))return "hand";
        return "shoulder";
    }
    double padUntil;
    string PressZone(Point p,double now){
        if(now<=padUntil&&actor.TouchPad.Contains(p))return "head";
        return Zone(p);
    }
    void KeepHead(Point p,double now){
        double radius=Math.Min(21,Math.Max(8,actor.Zoom*11));
        actor.TouchPad=new Rect(p.X-radius,p.Y-radius,2*radius,2*radius);
        padUntil=now+10.8;actor.InvalidateVisual();
    }
    void QueueTouch(){
        double now=elapsed.Elapsed.TotalSeconds;
        if(clickZone=="head")KeepHead(new Point(initial.X-Left,initial.Y-Top),now);
        else actor.TouchPad=Rect.Empty;
        if(pending!=null&&now<=clickDue&&(initial-lastPress).Length<8){
            pending=null;OpenChat("chat");return;
        }
        if(pending!=null)Touch(pending);
        pending=clickZone;lastPress=initial;
        clickDue=now+Math.Min(.42,System.Windows.Forms.SystemInformation.DoubleClickTime/1000.0);
    }
    void Touch(string zone){
        until=0;life.Touch(zone);
        Dirty();
    }
    void Service(double now,bool pause){
        if(now>padUntil&&!actor.TouchPad.IsEmpty){actor.TouchPad=Rect.Empty;actor.InvalidateVisual();}
        if(!testing&&now>refreshAt){refreshAt=now+2;Sync();}
        if(leaving||fullscreen||hidden||locked||dialog!=null){ResetStroke();pending=null;return;}
        if(introPending&&now>1.3){ResetStroke();OpenChat("intro");return;}
        if(pressed&&!drag&&!longPress&&now-pressTime>.62){
            longPress=true;pending=null;
            Touch(clickZone=="hand"?"hold":clickZone);
        }
        if(pending!=null&&!pressed&&now>=clickDue){string zone=pending;pending=null;Touch(zone);}
        if(pressed&&longPress&&now-pressTime>2.4){
            Touch(clickZone=="hand"?"hold":clickZone);pressTime=now-.64;
        }
        if(pause||pressed||pending!=null||life.Napping||chat!=null&&chat.IsVisible||
            Flag("pass")&&!Shell.Alt()){ResetStroke();return;}
        TrackStroke(Shell.Cursor(this),now);
    }
    double nextStroke;
    void ResetStroke(){near=false;strokeTotal=0;}
    void TrackStroke(Point cursor,double now){
        // Use the actual head for hovering. The sticky pad is only for clicks.
        var pt=new Point(cursor.X-Left,cursor.Y-Top);
        if(now<nextStroke||!actor.Target.Contains(pt)||Zone(pt)!="head"){ResetStroke();return;}
        // Track screen coordinates, so the pet cannot pet herself by walking.
        if(!near||now-strokeAt>.55){
            near=true;strokeAt=now;prevX=strokePeak=cursor.X;strokeTotal=0;return;
        }
        double z=actor.Zoom,delta=cursor.X-prevX;
        if(Math.Abs(delta)<Math.Max(1,z*.6))return;
        prevX=cursor.X;strokeAt=now;
        if(strokeTotal==0)strokeRight=delta>0;
        double step=(cursor.X-strokePeak)*(strokeRight?1:-1);
        if(step>0){strokePeak=cursor.X;strokeTotal+=step;return;}
        // Measure a genuine return from the furthest point. Repeated small
        // reversals and sensor noise cannot add up to a full stroke.
        double back=-step;
        if(strokeTotal>=12*z&&back>=12*z&&strokeTotal+back>=32*z){
            ResetStroke();nextStroke=now+1.3;Touch("head");return;
        }
        if(back>strokeTotal){strokeRight=!strokeRight;strokePeak=cursor.X;strokeTotal=back;}
    }
    int openCount;
    void VerifyTouch(){
        if(!testing)throw new InvalidOperationException();
        foreach(var pose in new[]{"desk","stand","read","knees"}){
            life.Act(pose);
            origin=new Point(Left,Top);pressed=true;longPress=false;
            var text=life.Bubble;int state=life.Generation;
            MovePressed(new Vector(-31,3));
            if(!drag||life.Pose!=pose)throw new Exception("drag changed pose");
            Up(null,null);
            if(life.Pose!=pose||state!=life.Generation||text!=life.Bubble||pending!=null||drag)
                throw new Exception("drop changed pose");
        }
        life.Roam=true;hidden=fullscreen=locked=false;
        life.Act("walk");
        initial=new Point(Left+Width/2,Top+Height-160);clickZone="head";
        QueueTouch();
        if(pending!="head"||openCount!=0||life.Pose!="walk")throw new Exception("single deferred");
        QueueTouch();
        if(pending!=null||openCount!=1||life.Pose!="walk")throw new Exception("double should only open chat");
        pending=null;life.ResetBond();life.Act("walk");
        double now=elapsed.Elapsed.TotalSeconds;
        actor.Pose="stand";actor.Target=new Rect(60,99,46,180);
        Point head=new Point(83,110);
        if(Zone(head)!="head")throw new Exception("head");
        if(Zone(new Point(83,144))!="shoulder"||Zone(new Point(66,183))!="hand")throw new Exception("shoulder or hand");
        actor.Pose="read";
        if(Zone(new Point(86,165))!="book")throw new Exception("book zone");
        actor.Pose="drink";
        if(Zone(new Point(86,151))!="cup")throw new Exception("cup zone");
        initial=new Point(Left+83,Top+110);
        QueueTouch();Service(clickDue+.1,true);
        if(life.Pose!="walk"||openCount!=1||life.Bubble=="")throw new Exception("interrupted stroll");
        actor.Target=new Rect(60,46,46,180);actor.Pose="stand";
        if(PressZone(head,now+1)!="head"||PressZone(head,now+13)=="head")throw new Exception("stable touch pad");
        pressed=true;pressTime=now;clickZone="hand";longPress=false;Service(now+.72,true);
        if(life.Pose!="walk"||!longPress||life.Bubble=="")throw new Exception("long press");
        pressed=false;longPress=false;life.Act("read");
        var stamp=life.Generation;
        Touch("book");
        if(life.Pose!="read"||life.Generation!=stamp||!double.IsNegativeInfinity(actor.PageStart)||actor.HeartUntil>0)
            throw new Exception("book press should only reply");
        if(popup.Items.Count==0)throw new Exception("missing popup");
        foreach(System.Windows.Forms.ToolStripItem i in popup.Items)
            if(i.Text!=null&&i.Text.Contains("AI"))throw new Exception("AI should be available inside settings only");
    }
}
