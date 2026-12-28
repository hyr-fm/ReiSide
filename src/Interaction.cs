using System;
using System.Windows;
using System.Windows.Threading;

internal sealed partial class Pet
{
    // Feedback only replaces the drawing. The underlying activity, reminder,
    // focus timer and diary keep their own state, including while watching.
    string reactionPose,resumePose;
    double resumeAge;
    int resumeGeneration;
    bool showingReaction;
    const double ReactionDuration=2;
    const double BridgeStep=.085;
    double reactionLeft,resumePage;
    string entryPose,basePose;
    double entryDuration,exitDuration;
    int reactionVersion,lastReaction,reactionGeneration;
    DispatcherOperation chibiLine;
    int chibiCaptionVersion=-1;

    void Outfit(int id){
        id=WithHood(id);
        if(id==actor.Art.Id)return;
        var art=new Wardrobe(id);
        CancelReaction();
        if(showingReaction){
            // Return from a touch overlay before painting the new clothes.
            actor.Age=ReactionAge();
            actor.Pose=life.Pose;
            actor.Transition=-1;
            lastReaction=reactionVersion;
        }
        if(actor.Art.Id==Wardrobe.Chibi&&life.BubbleVersion==chibiCaptionVersion){
            life.ClearBubble();
            DisplaySpeech("");
        }
        actor.Art=art;
        RefreshBody(false);
        actor.PaintedLids=double.NaN;
        CancelClicks();ResetTouches();
        cfg["outfit"]=OutfitChoice.ForArt(id).Key;
        Dirty();
        actor.InvalidateVisual();
        if(id!=Wardrobe.Chibi||!CanAnnounceChibi())return;

        // Loaded runs after WPF renders the new clothes. No intermediate pose
        // or timer: even an in-progress page turn keeps its original phase.
        int previous=life.BubbleVersion;
        chibiLine=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
            chibiLine=null;
            if(actor.Art!=art||!CanAnnounceChibi()||life.BubbleVersion!=previous)return;
            until=0;
            life.ChangedToChibi();
            chibiCaptionVersion=life.BubbleVersion;
            DisplaySpeech(life.Bubble);
        }));
    }

    bool CanAnnounceChibi(){
        return IsVisible&&!hidden&&!fullscreen&&!closed&&!leaving&&!life.Suspended&&life.Pose!="sleep";
    }

    // Heights correspond to the existing drawings on the floor, on a
    // stool and standing. Only travel as far as the new gesture needs.
    int Level(string pose){return pose=="knees"?0:Upright(pose)?2:1;}
    int BridgeFrames(string a,string b){
        int x=Level(a),y=Level(b);
        if(x==y)return 0;
        if(Math.Min(x,y)==0)return Math.Max(x,y)==2?5:3;
        return 4;
    }

    void StartReaction(string pose){
        if(reactionPose!=null||life.WatchSession||actor.Transition>=0)return;
        entryPose=actor.Pose;
        basePose=life.Pose;
        entryDuration=BridgeFrames(entryPose,pose)*BridgeStep;
        exitDuration=BridgeFrames(pose,basePose)*BridgeStep;
        double height=pose=="hand"?Actor.HandHeight:Upright(pose)||Level(basePose)==2?180:
            actor.Art.Id==Wardrobe.Chibi?168:147;
        actor.GestureHeight=Math.Max(actor.SpeechClearance,height);
        reactionPose=pose;
        reactionGeneration=life.Generation;
        reactionLeft=ReactionDuration;
        reactionVersion++;
    }

    void ReactionFrame(){
        double elapsedTime=ReactionDuration-reactionLeft;
        double remaining=reactionLeft-exitDuration;
        // Start on the first painted frame, even after a delayed dispatcher tick.
        actor.HeartUntil=reactionPose=="hand"&&remaining>0?phase+remaining:0;
        actor.Age=Math.Max(0,elapsedTime-entryDuration);
        actor.GestureRemaining=Math.Max(0,remaining);
        actor.Transition=-1;
        if(elapsedTime>=entryDuration&&remaining>=0)return;

        bool entering=elapsedTime<entryDuration;
        string from=entering?entryPose:reactionPose,to=entering?reactionPose:basePose;
        int frame=(int)((entering?elapsedTime:-remaining)/BridgeStep);
        int low=Math.Min(Level(from),Level(to)),high=Math.Max(Level(from),Level(to));
        actor.FloorSeat=low==0;
        actor.SeatStages=actor.FloorSeat?5:4;
        actor.Rising=Level(from)<Level(to);
        int start=high==1?2:0,end=actor.SeatStages-1;
        actor.Transition=actor.Rising?Math.Max(start,end-frame):Math.Min(end,start+frame);
    }

    void CancelReaction(){
        seatTouch=null;
        if(chibiLine!=null){chibiLine.Abort();chibiLine=null;}
        if(reactionPose==null)return;
        reactionPose=null;
        actor.GestureRemaining=double.PositiveInfinity;
        actor.GestureHeight=0;
        actor.HeartUntil=0;
        reactionVersion++;
    }

    double eyeStart=double.NegativeInfinity,eyeLength;
    string eyePose,contactPose,seatTouch;
    bool turnOnNextTap;
    int tapVersion=-1,contactGeneration;

    void ResetTouches(){
        tapVersion=-1;contactPose=eyePose=seatTouch=null;
        eyeStart=double.NegativeInfinity;
        ResetStroke();
    }
    void Acknowledge(string style){
        if(life.WatchSession||actor.Transition>=0||actor.Pose!=life.Pose||
            (life.Pose!="desk"&&life.Pose!="stand"&&life.Pose!="knees"&&life.Pose!="read"))return;
        eyePose=life.Pose;
        eyeStart=phase;
        eyeLength=style=="rest"?.86:style=="glance"?.57:.43;
        // No second, automatic blink just as she opens her eyes.
        if(blinkAt>=phase&&blinkAt<phase+eyeLength+1)blinkAt=phase+eyeLength+2.2;
    }
    double TouchBlink(){
        if(eyePose!=life.Pose||reactionPose!=null||actor.Transition>=0||life.WatchSession){
            eyePose=null;
            return 0;
        }
        double t=phase-eyeStart;
        if(t>=eyeLength||t<0){eyePose=null;return 0;}
        return DeskLids.Blink(t*DeskLids.BlinkTime/eyeLength);
    }

    bool SameTouch {
        get{return tapVersion==life.BubbleVersion&&life.Bubble.Length!=0&&
            contactGeneration==life.Generation&&contactPose==life.Pose;}
    }
    void ShowTouch(string pose){
        if(pose=="rest"||pose=="glance")Acknowledge(pose);
        else StartReaction(pose);
    }
    // A confirmed touch can land halfway through a normal sit or rise.
    // Finish that movement, then show just the first response, without
    // repeating its caption, sound or diary entry. Never queue a burst.
    void ContinueSeatTouch(){
        if(seatTouch==null)return;
        if(!SameTouch||life.WatchSession||InputBlocked||drag){seatTouch=null;return;}
        if(pressed||actor.Transition>=0)return;
        string pose=seatTouch;
        seatTouch=null;
        ShowTouch(pose);
    }

    // Only the visible reply and current activity group a run of taps.
    void Tap(bool held){ApplyTap(held,held);}
    void ApplyTap(bool held,bool allowVoice){
        if(life.Suspended||leaving||closed||hidden||fullscreen)return;
        bool first=held||!SameTouch;
        if(first){seatTouch=null;turnOnNextTap=false;}
        contactGeneration=life.Generation;contactPose=life.Pose;
        if(chibiLine!=null){chibiLine.Abort();chibiLine=null;}
        until=0;
        string pose=life.RespondToTap(held,first,allowVoice);
        tapVersion=life.BubbleVersion;
        // A deliberate hold supersedes the standing glance or hair gesture.
        // Repeated short taps still only advance the current caption.
        if(pose=="hand"&&reactionPose!=null&&reactionPose!="hand")CancelReaction();
        if((first||turnOnNextTap)&&pose!=null&&reactionPose==null&&!life.WatchSession){
            // A light tap during a rise already gets an upright greeting.
            // Turn only if tapped again once upright. A hold is explicit.
            turnOnNextTap=actor.Transition>=0&&pose=="aside";
            if(actor.Transition<0)ShowTouch(pose);
            else if(!turnOnNextTap)seatTouch=pose;
        }
        // Paint on confirmation, even if more releases arrive in this frame.
        DisplaySpeech(life.Bubble);
        lastPaint=double.NegativeInfinity;
        if(first)Dirty();
    }

    double ReactionAge(){
        // Preserve the phase of the desk blink and the page she was turning.
        if(reactionPose!=null){
            if(!showingReaction){
                resumeAge=actor.Age;
                resumePage=actor.Time-actor.PageStart;
                resumePose=actor.Pose;
                resumeGeneration=seen;
            }
            showingReaction=true;
            return 0;
        }
        showingReaction=false;
        if(resumePose!=life.Pose||resumeGeneration!=life.Generation)return 0;
        if(resumePose=="read"&&resumePage<12)actor.PageStart=phase-resumePage;
        return resumeAge;
    }

    void AdvanceReaction(double dt){
        if(reactionPose==null)return;
        if(life.WatchSession||life.Generation!=reactionGeneration||life.Pose!=basePose||life.Pose=="sleep"||leaving){
            CancelReaction();return;
        }
        if(dt<=0||lastReaction!=reactionVersion)return;
        reactionLeft-=dt;
        if(reactionLeft<=1e-6)CancelReaction();
    }
}
