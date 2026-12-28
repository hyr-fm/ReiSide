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
    int seen;
    double pressTime,exitTime,refreshAt,prevX,strokePeak,strokeAt,strokeTotal;
    bool introPending,longPress,leaving,near,strokeRight;

    void SetupCompanion(){
        life.Patted+=PatFeedback;
        life.WatchingChanged+=delegate{
            if(life.WatchSession&&!leaving)StopVoice();
            CancelReaction();ResetTouches();
            until=0;
            UpdateTip();
        };
        life.DeskRequest=delegate(string action){
            WearCoat(action=="down");
        };
        if(testing)return;
        var dir=Shell.ChatDirectory(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        store=new ChatStore(dir,()=>life.Clock());
        store.ConnectCare(life);
        store.ResetOccurred+=delegate{
            life.ResetBond();actor.HeartUntil=0;ResetTouches();until=0;Save();
        };
        life.Record=delegate(string action){store.Record(action);Dirty();};
        Sync();
    }
    void Sync(){
        store.Affection=life.Affection;
        life.Nick=store.FamiliarName;life.Days=store.Days;
    }
    void EnsureChat(){
        if(chat!=null)return;
        string pendingInput=null;
        chat=new ChatWindow(store,delegate(string reply){
            if(closed||leaving)return;
            Sync();until=0;
            string input=pendingInput;pendingInput=null;
            int before=life.Generation;
            bool modeReply=input!=null&&life.ReactToReply(input,reply);
            if(life.Generation!=before){
                // Retire the previous overlay before arming the new hearts.
                CancelReaction();ResetTouches();
                if(life.Pose=="hand")actor.HeartUntil=phase+1.55;
            }
            // A visible chat has already shown the mode confirmation.
            string shortText=modeReply&&chat.IsVisible&&!chat.IsQuick?"":(reply??"").Trim().Replace("\r","").Replace("\n"," ");
            var chars=new StringInfo(shortText);
            if(!modeReply&&chars.LengthInTextElements>27)shortText=chars.SubstringByTextElements(0,26)+"…";
            life.Reply(shortText);Dirty();
        });
        chat.MoodChanged+=delegate(string mood){if(!closed&&!leaving)life.Emotion(mood);};
        // RepliedTo and onReply run synchronously for the same completed turn.
        // Wait for the displayed reply before choosing a recording.
        chat.RepliedTo+=delegate(string input){pendingInput=input;};
    }
    void OpenChat(string page){
        if(life.Suspended)return;
        CancelClicks();
        if(testing){
            if(page=="quick")openCount++;
            // Only an explicitly supplied, isolated chat fixture can open UI.
            if(store==null||chat==null)return;
        }
        if(closed||leaving)return;
        introPending=false;
        Dispatcher.BeginInvoke(new Action(delegate{
            if(closed||leaving||life.Suspended)return;
            EnsureChat();Sync();life.Reconnect();
            chat.PassThrough=PassThrough;
            chat.OpenPage(page);
        }));
    }
    bool audioOnlyExit,waitingForLine,exitReady;
    void OnLeaving(object sender,CancelEventArgs e){
        if(testing)return;
        if(BeginFarewell())e.Cancel=true;
    }
    bool BeginFarewell(){
        if(closed||life.Suspended)return false;
        if(leaving)return !exitReady;
        double now=elapsed.Elapsed.TotalSeconds;
        audioOnlyExit=(!testing&&!IsVisible)||hidden||fullscreen||life.Talk==0||life.WatchSession||life.Napping;
        waitingForLine=voice!=null&&voice.IsPlaying(now);
        if(!waitingForLine&&!StartFarewell(now))return false;
        leaving=true;menuOpen=false;startupVoice=-1;
        if(chat!=null)chat.Hide();
        return true;
    }
    bool StartFarewell(double now){
        // Only an explicit exit can speak through quiet or do-not-disturb.
        bool spoken=voice!=null&&Flag(LocalVoice.Setting)&&Flag(LocalVoice.OnExit)&&
            voice.TryPlay(LocalVoice.Farewell,now,LocalVoice.FarewellCaption);
        if(!audioOnlyExit)Do(spoken?"spokenGoodbye":"goodbye");
        exitTime=now+(audioOnlyExit?0:1.8);
        return spoken||!audioOnlyExit;
    }
    bool FarewellFinished(double now){
        if(life.Suspended)return true;
        if(voice!=null&&voice.IsPlaying(now))return false;
        if(waitingForLine){
            waitingForLine=false;
            if(StartFarewell(now))return false;
        }
        return now>=exitTime;
    }
    bool Upright(string pose){
        if(pose=="offer"&&actor.Art.Id==Wardrobe.Chibi)return false;
        return pose=="stand"||pose=="wave"||pose=="stretch"||pose=="hair"||pose=="aside"||
            pose=="offer"||pose=="hand";
    }
    // Only an intentional, button-free stroke needs a location. A single
    // click or a hold is valid anywhere on the visible silhouette.
    bool OnHair(Point p){
        var b=actor.Target;
        if(!b.Contains(p)||b.Width<=0||b.Height<=0)return false;
        double x=(p.X-b.Left)/b.Width,y=(p.Y-b.Top)/b.Height;
        if(actor.Mirrored)x=1-x;
        if(actor.Art.Id==Wardrobe.Chibi)return y<.35;
        if(actor.Pose=="desk")return y<.215&&x>.17&&x<.74;
        return y<(actor.Pose=="knees"?.32:Upright(actor.Pose)?.155:.21);
    }
    void Pat(){
        until=0;life.Pat();
        Dirty();
    }
    void PatFeedback(){
        if(closed||leaving||hidden||fullscreen||life.WatchSession||reactionPose!=null||
            actor.Transition>=0||actor.Pose!=life.Pose)return;
        if(life.Pose=="stand")StartReaction("hair");
        else Acknowledge("rest");
    }
    void CancelPressFeedback(){
        seatTouch=null;
        CancelClicks();ResetStroke();
        longPress=false;
    }
    void Service(double now,bool pause){
        if(!testing&&now>refreshAt){refreshAt=now+2;Sync();}
        if(InputBlocked){
            CancelClicks();ResetStroke();return;
        }
        if(drag)return;
        if(pressed){
            if(now-pressTime>=HoldTime)longPress=true;
            return;
        }
        if(pause){CancelClicks();ResetStroke();return;}
        ResolveClick(now);
        if(!double.IsInfinity(chatClicks.Due))return;
        if(introPending&&!life.WatchSession&&now>1.3){ResetStroke();OpenChat("intro");return;}
        if(reactionPose!=null||actor.Transition>=0||life.Napping||chat!=null&&chat.IsVisible||
            PassThrough&&!Shell.Alt()){ResetStroke();return;}
        if(Shell.LeftDown()||Shell.RightDown()){ResetStroke();return;}
        TrackStroke(Shell.Cursor(this),now);
    }
    double nextStroke;
    void ResetStroke(){near=false;strokeTotal=0;}
    void TrackStroke(Point cursor,double now){
        // A simple pointer crossing is never a stroke.
        var pt=new Point(cursor.X-Left,cursor.Y-Top);
        if(now<nextStroke||IsVisible&&!actor.IsMouseOver||!OnHair(pt)){ResetStroke();return;}
        // Measure the pointer in screen coordinates across pose changes.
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
            ResetStroke();nextStroke=now+1.3;Pat();return;
        }
        if(back>strokeTotal){strokeRight=!strokeRight;strokePeak=cursor.X;strokeTotal=back;}
    }
    int openCount;
    void VerifyTouch(){
        if(!testing)throw new InvalidOperationException();
        foreach(var pose in new[]{"desk","stand","read","knees"}){
            life.Act(pose);
            BeginPress(new Point(Width/2,Height/2));
            var text=life.Bubble;int state=life.Generation;
            Point destination=initial+new Vector(-31,3);
            UpdatePress(destination,true);
            if(!drag||life.Pose!=pose)throw new Exception("drag changed pose");
            UpdatePress(destination,false);
            if(life.Pose!=pose||state!=life.Generation||text!=life.Bubble||drag)
                throw new Exception("drop changed pose");
        }
        hidden=fullscreen=menuOpen=false;
        life.ResetBond();life.Act("read");
        actor.Pose="read";actor.Transition=-1;
        var point=new Point(Width/2,Height/2);
        int version=life.BubbleVersion,scene=reactionVersion;
        string prior=message.Text;
        double bond=life.Affection;
        for(int i=0;i<2;i++){
            BeginPress(point);UpdatePress(initial,false);
            if(life.BubbleVersion!=version||message.Text!=prior||life.Affection!=bond||
                reactionVersion!=scene||openCount!=0)throw new Exception("double click triggered touch");
        }
        double afterPair=elapsed.Elapsed.TotalSeconds;
        Service(afterPair+.27,false);
        if(openCount!=0)throw new Exception("early shortcut");
        Service(afterPair+.29,false);Service(afterPair+1,false);
        if(openCount!=1||life.BubbleVersion!=version||message.Text!=prior||reactionVersion!=scene)
            throw new Exception("double click shortcut");

        BeginPress(point);UpdatePress(initial,false);
        Service(elapsed.Elapsed.TotalSeconds+.201,false);
        if(life.BubbleVersion!=++version||message.Text==""||message.Text!=life.Bubble||reactionPose!="listen")
            throw new Exception("single tap");
        Service(elapsed.Elapsed.TotalSeconds+.3,false);
        for(int i=0;i<12;i++){
            string old=life.Bubble;
            BeginPress(point);
            if(life.BubbleVersion!=version)throw new Exception("reply before release");
            UpdatePress(initial,false);
            if(i==1)Service(elapsed.Elapsed.TotalSeconds+.27,false);
            if(i>=2)version++;
            if(life.Pose!="read"||life.BubbleVersion!=version||openCount!=1||(life.Bubble==old)!=(i<2)||
                life.Bubble==""||message.Text!=life.Bubble||reactionPose!="listen")throw new Exception("tap sequence");
        }
        Service(elapsed.Elapsed.TotalSeconds+.3,false);
        if(life.BubbleVersion!=version||openCount!=1)throw new Exception("late tap");
        CancelReaction();ResetTouches();
        BeginPress(point);Service(pressTime+.72,true);
        if(life.Pose!="read"||!longPress||life.BubbleVersion!=version)throw new Exception("long press");
        UpdatePress(initial,false);
        if(life.Bubble==""||life.BubbleVersion!=version+1||message.Text!=life.Bubble)throw new Exception("hold release");
        CancelReaction();ResetTouches();
        life.Act("read");
        var stamp=life.Generation;
        life.Tap(false);
        if(life.Pose!="read"||life.Generation!=stamp||!double.IsNegativeInfinity(actor.PageStart)||actor.HeartUntil>0)
            throw new Exception("book press should only reply");
        if(popup.Items.Count==0)throw new Exception("missing popup");
        foreach(System.Windows.Forms.ToolStripItem i in popup.Items)
            if(i.Text!=null&&i.Text.Contains("AI"))throw new Exception("AI should be available inside settings only");
    }
}
