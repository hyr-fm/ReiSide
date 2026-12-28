using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Reserve both clicks until a double is ruled out. Only a pair needs the
// longer quiet period. Once a run is confirmed it never starts another pair.
internal sealed class QuickChatClicks
{
    const double FirstGap=.200, PairLimit=.300, ContinueGap=.280;
    enum Step { Idle, First, Pair, Repeating }
    internal enum Result { None, Reply, Chat }
    Step step;
    Point firstPixel;
    double pairUntil,secondBefore,ends;

    internal double Due {
        get {
            if(step==Step.First)return Math.Min(pairUntil,secondBefore);
            return step==Step.Pair?ends:double.PositiveInfinity;
        }
    }

    // A different location or a late press can resolve the previous single
    // before its timer runs. Never drop it just because the UI was busy.
    internal bool Press(double now,Point pixel){
        bool previous=step==Step.First;
        if(step==Step.Idle||now>=ends){
            firstPixel=pixel;
            pairUntil=now+Math.Min(PairLimit,System.Windows.Forms.SystemInformation.DoubleClickTime/1000.0);
            step=Step.First;
        }else if(previous&&now<secondBefore&&now<=pairUntil&&Near(pixel,1)){
            step=Step.Pair;
            previous=false;
        }else{
            // The third DOWN cancels the shortcut, even if held past its deadline.
            step=Step.Repeating;
        }
        ends=secondBefore=double.PositiveInfinity;
        return previous;
    }

    bool Near(Point pixel,double margin){
        var size=System.Windows.Forms.SystemInformation.DoubleClickSize;
        Vector d=pixel-firstPixel;
        return Math.Abs(d.X)<=size.Width*.5*margin+1e-6&&Math.Abs(d.Y)<=size.Height*.5*margin+1e-6;
    }

    internal bool Release(double now){
        if(step==Step.Idle)return false;
        ends=now+ContinueGap;
        if(step==Step.First){
            secondBefore=now+FirstGap;
            if(now>=pairUntil)step=Step.Repeating;
        }
        return step==Step.Repeating;
    }

    // Small pointer jitter must not turn a double into a tap. Deliberate
    // travel after a release can confirm the single without waiting.
    internal bool MovedAway(Point pixel){
        if(step!=Step.First||double.IsInfinity(ends)||Near(pixel,4))return false;
        step=Step.Repeating;
        return true;
    }

    internal void Cancel(){step=Step.Idle;}

    internal bool FirstPending {get{return step==Step.First;}}
    internal Result Take(double now){
        if(step==Step.Idle||double.IsInfinity(ends))return Result.None;
        if(step==Step.First&&now>=Due){
            step=now<ends?Step.Repeating:Step.Idle;
            return Result.Reply;
        }
        if(now<ends)return Result.None;
        bool chat=step==Step.Pair;
        Cancel();
        return chat?Result.Chat:Result.None;
    }
}

internal sealed partial class Pet
{
    const double HoldTime=.60;
    const double DragDistance=5; // WPF logical pixels, independent of pet zoom
    Point? downHit,release;
    double pointerDpi=1,pressedFrames;

    readonly QuickChatClicks chatClicks=new QuickChatClicks();

    // Run only while waiting for a gesture. Input has priority over this
    // one-shot wakeup, so a queued press can still cancel a pending shortcut.
    readonly DispatcherTimer clickWake=new DispatcherTimer(DispatcherPriority.Background);
    int pendingCaption;
    bool InputBlocked {
        get{return leaving||closed||life.Suspended||fullscreen||hidden||menuOpen||dialog!=null||rightPressed;}
    }
    void CancelClicks(){
        clickWake.Stop();
        chatClicks.Cancel();
    }
    void WakeForClick(double now){
        if(!elapsed.IsRunning||double.IsInfinity(chatClicks.Due))return;
        clickWake.Interval=TimeSpan.FromMilliseconds(Math.Max(1,Math.Ceiling((chatClicks.Due-now)*1000)));
        clickWake.Start();
    }
    void ClickDeadline(object sender,EventArgs e){
        clickWake.Stop();
        if(!elapsed.IsRunning||pressed||drag)return;
        if(InputBlocked){CancelClicks();return;}
        ResolveClick(elapsed.Elapsed.TotalSeconds);
        if(!pressed)WakeForClick(elapsed.Elapsed.TotalSeconds);
    }
    void ConfirmTap(){
        clickWake.Stop();
        if(!InputBlocked&&life.BubbleVersion==pendingCaption)ApplyTap(false,true);
    }
    void ResolveClick(double now){
        switch(chatClicks.Take(now)){
            case QuickChatClicks.Result.Reply:ConfirmTap();break;
            case QuickChatClicks.Result.Chat:OpenChat("quick");break;
        }
    }

    void TrackPointer(){
        var source=(HwndSource)PresentationSource.FromVisual(this);
        source.AddHook(ReadPointer);
        LostMouseCapture+=delegate{if(pressed&&!IsMouseCaptured)CancelPress();};
    }

    // WPF's GetPosition may already refer to the end of a fast flick if
    // layout was busy. Keep the original client point delivered to this HWND.
    IntPtr ReadPointer(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
        const int MoveMessage=0x200,DownMessage=0x201,UpMessage=0x202,DoubleMessage=0x203;
        if(msg==DownMessage||msg==DoubleMessage||pressed&&(msg==UpMessage||msg==MoveMessage&&!drag)){
            int xy=unchecked((int)lParam.ToInt64());
            var device=new Point((short)(xy&0xffff),(short)(xy>>16));
            var source=PresentationSource.FromVisual(this);
            if(source==null||source.CompositionTarget==null)return IntPtr.Zero;
            var scale=source.CompositionTarget.TransformFromDevice;
            Point local=scale.Transform(device);
            if(msg==MoveMessage)CheckDrag(origin+(Vector)local-initial);
            else if(msg==UpMessage)release=scale.Transform(actor.PointToScreen(local));
            else {downHit=local;release=null;}
        }
        return IntPtr.Zero;
    }

    void Down(object s,MouseButtonEventArgs e){
        if(pressed||leaving||life.Suspended||menuOpen||rightPressed)return;
        BeginPress(downHit??e.GetPosition(actor));
        downHit=null;
        if(!CaptureMouse())CancelPress();
        e.Handled=true;
    }

    void BeginPress(Point hit){
        // Use the actual pixel-snapped window origin at fractional DPI.
        var source=PresentationSource.FromVisual(actor);
        origin=source==null||source.CompositionTarget==null?new Point(Left,Top):
            source.CompositionTarget.TransformFromDevice.Transform(actor.PointToScreen(new Point()));
        pointerDpi=VisualTreeHelper.GetDpi(actor).DpiScaleX;
        initial=origin+(Vector)hit;
        introPending=false;
        ResetStroke();
        clickWake.Stop();
        pressTime=elapsed.Elapsed.TotalSeconds;
        if(chatClicks.Press(pressTime,new Point(initial.X*pointerDpi,initial.Y*pointerDpi)))ConfirmTap();
        pressed=true;drag=longPress=false;
        pressedFrames=0;
    }

    void Motion(object s,MouseEventArgs e){
        if(pressed)UpdatePress(Shell.Cursor(this),true);
        else if(!double.IsInfinity(chatClicks.Due)&&e.LeftButton==MouseButtonState.Released&&
                actor.IsVisible)ClickMotion(actor.PointToScreen(e.GetPosition(actor)));
    }
    void ClickMotion(Point pixel){
        if(chatClicks.MovedAway(pixel))ConfirmTap();
    }
    void Up(object s,MouseButtonEventArgs e){
        if(!pressed)return;
        UpdatePress(release??Shell.Cursor(this),false);release=null;e.Handled=true;
    }

    void CheckDrag(Vector delta){
        if(drag)return;
        // Both the native hook and the polling path supply logical coordinates.
        // Ignore switch jitter. Once outside this box, even returning to the
        // exact starting point must remain a drag.
        if(Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))+1e-6<DragDistance)return;
        drag=true;
        CancelPressFeedback();
    }

    void CancelPress(){
        if(drag)Dirty();
        pressed=drag=false;
        downHit=release=null;
        CancelPressFeedback();
        if(IsMouseCaptured)ReleaseMouseCapture();
        nextStroke=elapsed.Elapsed.TotalSeconds+.6;
    }

    void UpdatePress(Point cursor,bool down){
        if(!pressed)return;
        Vector delta=cursor-initial;
        CheckDrag(delta);
        if(drag)DragTo(origin+delta,cursor,!down);
        if(down)return;

        pressed=false;
        if(IsMouseCaptured)ReleaseMouseCapture();
        double now=elapsed.Elapsed.TotalSeconds;
        if(drag){
            drag=false;
            FaceInward();RefreshBody(false);
            nextStroke=now+.6;
            Dirty();
            return;
        }
        // The last frame stays fixed until we know this wasn't a drag.
        // Short presses still count toward the end of the previous reaction.
        if(pressedFrames>0){
            if(eyePose!=null)eyeStart-=pressedFrames;
            if(actor.HeartUntil>0)actor.HeartUntil=Math.Max(0,actor.HeartUntil-pressedFrames);
            AdvanceReaction(pressedFrames);
        }
        bool held=longPress||now-pressTime>=HoldTime;
        longPress=false;
        if(held){CancelClicks();Tap(true);return;}
        bool single=chatClicks.FirstPending;
        if(chatClicks.Release(now)){ApplyTap(false,single);return;}
        pendingCaption=life.BubbleVersion;
        WakeForClick(now);
    }
}
