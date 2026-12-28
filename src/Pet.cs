using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

internal sealed partial class Pet : Window
{
    readonly Dictionary<string,string> cfg;
    readonly Actor actor=new Actor();
    readonly Life life;
    readonly TextBlock message=new TextBlock();
    readonly Border bubble=new Border();
    double speechHeight,speechZoom,speechDpi;
    readonly DispatcherTimer clock=new DispatcherTimer();
    readonly Stopwatch elapsed=new Stopwatch();
    readonly Random random=new Random();
    readonly bool testing;
    Forms.NotifyIcon tray;
    Forms.ContextMenuStrip popup,trayPopup;
    readonly Dictionary<int,Drawing.Bitmap> outfitIcons=new Dictionary<int,Drawing.Bitmap>();
    Options dialog;
    ReminderWindow reminders;
    bool hidden,fullscreen,drag,pressed,menuOpen,closed,rightPressed;
    DesktopSession session;
    VideoSessions video;
    Point initial,origin;
    double last,checkScreen,lastPaint,blinkAt=2.4,phase,saveAt;
    string status="";
    double until;
    public Pet(bool test) : this(test,test?new Dictionary<string,string>():Shell.Load()) {}
    public Pet(bool test,Dictionary<string,string> settings)
    {
        testing=test;
        cfg=settings;
#if PLAYTEST
        if(!test&&cfg.Count==0)cfg["scale"]="140";
#endif
        life=new Life(cfg);
        if(!testing){
            ConnectVoice(LocalVoice.BesideExecutable());
            foreground=Shell.ForegroundProcess;processName=Shell.ProcessName;
            RefreshApps(0);
        }
        SetupCompanion();
        WindowStyle=WindowStyle.None; AllowsTransparency=true;
        Background=Brushes.Transparent; ShowInTaskbar=false; ShowActivated=false;
        ResizeMode=ResizeMode.NoResize; Title=Shell.Edition; WindowStartupLocation=WindowStartupLocation.Manual;
        Left=Top=0;
        var grid=new Grid();
        grid.Children.Add(actor);
        message.FontFamily=new FontFamily("Microsoft YaHei UI");message.FontSize=12.5;message.TextWrapping=TextWrapping.Wrap;
        bubble.UseLayoutRounding=true;bubble.SnapsToDevicePixels=true;
        message.SnapsToDevicePixels=true;
        message.Foreground=new SolidColorBrush(Color.FromRgb(41,62,84));
        bubble.Background=new SolidColorBrush(Color.FromArgb(241,250,252,255));
        bubble.BorderBrush=new SolidColorBrush(Color.FromArgb(192,174,194,211));
        bubble.BorderThickness=new Thickness(1);
        bubble.CornerRadius=new CornerRadius(11);bubble.HorizontalAlignment=HorizontalAlignment.Center;
        bubble.VerticalAlignment=VerticalAlignment.Bottom;bubble.Child=message;bubble.IsHitTestVisible=false;
        bubble.Visibility=Visibility.Collapsed;grid.Children.Add(bubble);Content=grid;
        actor.Art=new Wardrobe(WithHood(OutfitChoice.Read(cfg).Id));
        Apply();
        SourceInitialized+=delegate{
            Shell.Init(this);
            TrackPointer();
            DetachSpeech(grid);
            RestorePosition();
            ApplyPassThrough();
            if(!testing){
                InitializeDisplay();
                session=new DesktopSession(this,SessionChanged);
                video=new VideoSessions(Flag(VideoSessions.Setting));
            }
        };
        Loaded+=delegate{
            if(elapsed.IsRunning)return;
            if(!testing)MakeTray();
            elapsed.Start();
            clock.Interval=TimeSpan.FromMilliseconds(32);clock.Tick+=Tick;clock.Start();
            if(store!=null){
                introPending=store.FirstRun;
                BeginGreeting(introPending);
            }
        };
        clickWake.Tick+=ClickDeadline;
        MouseLeftButtonDown+=Down;MouseMove+=Motion;MouseLeftButtonUp+=Up;
        MouseLeave+=delegate(object s,MouseEventArgs e){if(!pressed)Motion(s,e);};
        LocationChanged+=delegate{if(chat!=null&&chat.IsVisible)chat.FollowPet(this);};
        SizeChanged+=delegate{if(chat!=null&&chat.IsVisible)chat.FollowPet(this);};
        IsVisibleChanged+=delegate{PositionSpeech();};
        MouseRightButtonDown+=delegate{CancelPress();rightPressed=!life.Suspended;};
        MouseRightButtonUp+=delegate{if(rightPressed){rightPressed=false;Menu();}};
        MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            if(life.Suspended||pressed)return;
            CancelClicks();SetSize(Percent+Math.Sign(e.Delta)*10);e.Handled=true;
        };
        Closed+=delegate{CancelClicks();Cleanup();};
        Closing+=OnLeaving;
    }
    string Get(string key,string fallback){string v;return cfg.TryGetValue(key,out v)?v:fallback;}
    bool Flag(string key){return Options.ReadSwitch(cfg,key);}
    bool PassThrough {get{return Flag("pass");}}
    void MousePreferenceChanged(){
        ApplyPassThrough();UpdateTip();
        if(chat!=null)chat.PassThrough=PassThrough;
    }
    void ApplyPassThrough(){
        bool pass=PassThrough&&!Shell.Alt()&&!pressed&&!rightPressed;
        if(actor.CanTouch==pass){actor.CanTouch=!pass;actor.InvalidateVisual();}
        Shell.Pass(this,pass);
        Cursor=drag?Cursors.SizeAll:pass?Cursors.Arrow:Cursors.Hand;
    }
    int Number(string key,int fallback,int min,int max){
        int n;return int.TryParse(Get(key,""),out n)?Math.Max(min,Math.Min(max,n)):fallback;
    }
    void Notice(string text){status=text;until=elapsed.Elapsed.TotalSeconds+1.8;}
    int Percent { get{return Number("scale",100,Options.MinSize,Options.MaxSize);} }
    void SetSize(int value){
        value=Math.Max(Options.MinSize,Math.Min(Options.MaxSize,value));
        cfg["scale"]=value.ToString();Apply();Notice(value+"%  ·  "+Math.Round(1.8*value)+" px");Dirty();
    }
    void Apply(int preview=0)
    {
        double x=preferred.X+Width/2,y=preferred.Y+Height;
        double z=(preview>0?preview:Percent)/100.0;
        if(actor.Zoom!=z)ResetStroke();
        actor.Zoom=z;ApplyOpacity();
        Width=Math.Max(166,148*z);Height=Math.Max(220*z+62,184*z+96);
        Topmost=DisplayModes.Read(cfg)!=DisplayMode.Normal;bubble.MaxWidth=Math.Min(Width-6,202);
        if(IsLoaded)Move(x-Width/2,y-Height);
        actor.InvalidateVisual();
    }
    void FaceInward(){
        if(pressed||drag)return;
        double position=Shell.ScreenPosition(this);
        // Keep the last direction within two percent of either side of centre.
        if(position>=.48&&position<=.52)return;
        bool right=position<.5;
        if(actor.FaceRight==right)return;
        actor.FaceRight=right;
        ResetStroke();
        actor.InvalidateVisual();
    }
    void Dirty(){saveAt=elapsed.Elapsed.TotalSeconds+.7;}
    void Save(){
        if(testing)return;
        StorePosition();
        life.Save(cfg); Shell.Save(cfg);store.Flush();saveAt=0;
    }
    void Edit(){
        if(dialog!=null){dialog.Activate();return;}
        var d=new Dictionary<string,string>(cfg);
        d["talk"]=life.Talk.ToString();
        d["remind"]=life.Remind?"1":"0";
        d["rest"]=life.RestMinutes.ToString();d["water"]=life.WaterMinutes.ToString();
        bool startup=!testing&&Shell.Startup;d["startup"]=startup?"1":"0";
        dialog=new Options(d);dialog.Topmost=!testing;
        if(testing){dialog.Opacity=0;dialog.ShowActivated=false;dialog.ShowInTaskbar=false;}
        dialog.ConnectionRequested+=delegate{if(!testing)ChatWindow.ShowConnection(dialog,store);};
        var anchor=workArea.IsEmpty?new Point(Left+Width/2,Top+Height):
            new Point(preferred.X+Width/2,preferred.Y+Height);
        dialog.PreviewSize+=delegate(int value){
            Apply(value);Move(anchor.X-Width/2,anchor.Y-Height);
        };
        try{
            if(dialog.ShowDialog()==true){
                foreach(string k in new[]{"scale","opacity","pass","top","full","hideShortcut","talk","remindWhileWatching",
                    AppActivity.Setting,LocalVoice.Setting,LocalVoice.Startup,LocalVoice.OnExit,LocalVoice.Pace})cfg[k]=d[k];
                if(d.ContainsKey(VideoSessions.Setting)){
                    cfg[VideoSessions.Setting]=d[VideoSessions.Setting];
                    if(video!=null)video.Configure(Flag(VideoSessions.Setting));
                }
                ApplyWardrobe(d);
                MousePreferenceChanged();
                life.Remind=d["remind"]=="1";
                bool quietChanged=(life.Talk==0)!=(d["talk"]=="0");
                life.Configure(d);
                if(VoiceBlocked)StopVoice();
                life.RestMinutes=int.Parse(d["rest"]);life.WaterMinutes=int.Parse(d["water"]);
                if(!testing && startup!=(d["startup"]=="1")){
                    Shell.Startup=!startup;
                    if(Shell.Startup==startup)MessageBox.Show("开机启动项没有更改，请检查当前账户权限。",CompanionName.Display);
                }
                Apply();Move(anchor.X-Width/2,anchor.Y-Height);
                if(!testing){UpdateShortcut();VisibilityCheck();}
                Save();
                if(quietChanged){until=0;life.ConfirmQuietMode();}
                else if(chibiLine==null)Notice(Flag("hideShortcut")&&!shortcutActive?"快捷键不可用，请用托盘菜单。":"已保存。");
            }else{
                Apply();Move(anchor.X-Width/2,anchor.Y-Height);
            }
        }finally{dialog=null;RefreshApps(elapsed.Elapsed.TotalSeconds);}
    }
    void Do(string a){
        CancelClicks();
        if(a=="pat"){Pat();return;}
        CancelReaction();ResetTouches();
        if(life.Napping && a!="nap" && a!="wake")life.Act("wake");
        until=0;life.Act(a);Dirty();
    }
    int WithHood(int id){return OutfitChoice.WithHood(id,Get("hoodDown","0")=="1");}
    void ApplyWardrobe(Dictionary<string,string> edited){
        cfg["hoodDown"]=edited["hoodDown"];
        int chosen=OutfitChoice.Read(edited).Id;
        Outfit(chosen);
    }
    void ToggleHood(){WearCoat(WithHood(4)==4);}
    void WearCoat(bool down){
        cfg["hoodDown"]=down?"1":"0";
        Outfit(4);
    }
    void SessionChanged(bool? locked,bool? displayOn){
        double now=elapsed.Elapsed.TotalSeconds;
        bool suspended=life.Suspended;
        // The dispatcher may not have ticked at all while the PC slept.
        // Only the explicit focus timer should see that gap on resume.
        if(suspended){life.Tick(now-last,0,true);last=now;}
        life.SetSession(locked,displayOn,now);
        if(suspended==life.Suspended)return;
        if(!life.Suspended){checkScreen=0;return;}
        StopVoice();
        DisplayReminders();
        CancelReaction();ResetTouches();
        CancelPress();rightPressed=false;
        if(popup!=null&&popup.Visible)popup.Close();
        if(trayPopup!=null&&trayPopup.Visible)trayPopup.Close();
        until=0;DisplaySpeech("");
    }
    void Tick(object s,EventArgs e){
        if(session!=null)session.EnsureRegistered(elapsed.Elapsed.TotalSeconds);
        double now=elapsed.Elapsed.TotalSeconds,dt=now-last;last=now;
        RefreshApps(now);
        if(saveAt>0 && now>=saveAt && dialog==null&&!drag)Save();
        if(leaving){
            if(FarewellFinished(now)){exitReady=true;Close();return;}
            if(waitingForLine||audioOnlyExit)return;
        }
        if(life.Suspended){life.Tick(dt,0,true);return;}
        if(now>=checkScreen){
            checkScreen=now+.42;
            FaceInward();
            RefreshBody(true);
            VisibilityCheck();
        }
        if(menuOpen&&(popup==null||!popup.Visible)&&(trayPopup==null||!trayPopup.Visible))menuOpen=false;
        if(pressed)UpdatePress(Shell.Cursor(this),Shell.LeftDown());
        if(rightPressed&&!Shell.RightDown()){
            rightPressed=false;
            if(!hidden&&!fullscreen)Menu();
        }
        bool pause=hidden||menuOpen||dialog!=null||pressed;
        bool videoChecked=false;
        // Settings pause timers and input, but playback can start or stop
        // during the modal dialog's dispatcher loop.
        if(video!=null&&!menuOpen&&!pressed&&!rightPressed&&!leaving){
            var signal=video.Poll(now);
            if(signal.HasValue){life.ObserveVideo(signal.Value,now);videoChecked=true;}
        }
        UpdateVoice(now,videoChecked);
        Service(now,pause);
        ContinueSeatTouch();
        life.WaitingForTap=chatClicks.FirstPending;
        life.HoldAction=reactionPose!=null||seatTouch!=null;
        life.Talking=chat!=null&&chat.IsVisible;
        life.TickDesktop(dt,Shell.IdleSeconds(),pause,fullscreen);
        DisplayReminders();
        if(hidden||fullscreen)return;
        ApplyPassThrough();
        // The desktop compositor moves the window. Keep its last frame, including
        // hands, book and desk, exactly where the pointer picked it up.
        if(pressed){
            if(!drag&&!menuOpen&&dialog==null)pressedFrames+=Math.Max(0,dt);
            return;
        }
        if(!pause)phase+=Math.Min(dt,.16);
        AdvanceReaction(pause?0:dt);
        string a=reactionPose??life.Pose;
        bool changed=seen!=life.Generation||lastReaction!=reactionVersion;
        // A watch transition may start behind Settings. Finish the seat
        // movement without advancing other interactions or reminder clocks.
        bool animate=!pause||dialog!=null&&actor.FloorSeat&&actor.Transition>=0;
        if(actor.Pose!=a||changed){
            bool feedback=lastReaction!=reactionVersion;
            lastReaction=reactionVersion;
            bool from=Upright(actor.Pose),to=Upright(a);
            actor.Transition=-1;
            if(from!=to && !feedback && a!="pillow" && !leaving && !pressed){
                actor.FloorSeat=(to?actor.Pose:a)=="knees";
                actor.SeatStages=actor.FloorSeat?5:4;
                actor.Transition=to?actor.SeatStages-1:0;actor.Rising=to;
            }
            // A tap returning to an open book is not a new reading session.
            if(!feedback&&((a=="read"&&!life.AppReading)||a=="sleep"))life.Record(a);
            actor.Age=feedback?ReactionAge():0;
            actor.Pose=a;
            seen=life.Generation;
            FaceInward();
        }else if(animate)actor.Age+=Math.Min(dt,.16);
        if(reactionPose!=null)ReactionFrame();
        else if(actor.Transition>=0&&animate){
            // Keep the same total time as the four-panel stool transition.
            int f=(int)(actor.Age*actor.SeatRate);
            actor.Transition=f>=actor.SeatStages?-1:actor.Rising?actor.SeatStages-1-f:f;
            if(actor.Transition<0)actor.Age=0;
        }
        double blink=phase-blinkAt;
        if(blink>DeskLids.BlinkTime)blinkAt=phase+3.2+random.NextDouble()*4.4;
        double oldBlink=actor.Blink;
        actor.Blink=Math.Max(DeskLids.Blink(blink),TouchBlink());
        bool deskChange=actor.FixedDesk&&actor.PaintedLids!=actor.LidAmount;
        bool fast=reactionPose!=null||changed||deskChange||actor.Age<.7||phase<actor.HeartUntil||actor.Blink>0||oldBlink>0||
            actor.Transition>=0||a=="heart"||a=="read"&&actor.PageTime<BookPage.Seconds+.06;
        if(!fast&&now-lastPaint<.083)return;
        lastPaint=now;
        if(!pause){
            var pt=Shell.Cursor(this);
            double eyeOffset=actor.Art.Id==Wardrobe.Chibi?56:15;
            double dx=pt.X-Left-Width/2,dy=pt.Y-Top-actor.HeadY-eyeOffset*actor.Zoom;
            double nearby=a=="stand"?Math.Max(0,1-Math.Sqrt(dx*dx+dy*dy)/(155*actor.Zoom)):0;
            double gaze=nearby*Math.Max(-.55,Math.Min(.55,dx/(72*actor.Zoom)));
            // The duffle and Q portraits face straight ahead. Let their eyes look
            // inward at rest, giving way to the pointer as it approaches.
            if(a=="stand"&&(actor.Art.Id==4||actor.Art.Id==5||actor.Art.Id==Wardrobe.Chibi))
                gaze+=(1-nearby)*(actor.FaceRight?.7:-.7);
            actor.LookX+=(gaze-actor.LookX)*.21;
            actor.LookY+=(nearby*Math.Max(-.4,Math.Min(.4,dy/(100*actor.Zoom)))-actor.LookY)*.21;
        }
        actor.Time=phase;
        RefreshBody(false);
        if(!actor.FixedDesk||deskChange)actor.InvalidateVisual();
        DisplaySpeech(now<until?status:life.Bubble);
    }
    void DisplaySpeech(string text){
        if(string.IsNullOrEmpty(text)){
            if(bubble.Visibility!=Visibility.Collapsed){
                bubble.Visibility=Visibility.Collapsed;
                message.Text="";
                PositionSpeech();
            }
            return;
        }
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleY;
        double room=seatTouch=="hand"?Actor.HandHeight:actor.SpeechClearance;
        bool start=bubble.Visibility!=Visibility.Visible||message.Text!=text||
            speechZoom!=actor.Zoom||speechDpi!=dpi;
        if(start){
            // Snap the total inset, including the 1 DIP border. Rounding the
            // two separately at 125% can clip the first glyph of a short reply.
            double side=Math.Round(11*dpi)/dpi-1;
            bubble.Padding=new Thickness(side,Math.Round(6*dpi)/dpi-1,side,Math.Round(7*dpi)/dpi-1);
            message.Text=text;
            speechHeight=room;speechZoom=actor.Zoom;speechDpi=dpi;
            bubble.Visibility=Visibility.Visible;
            // A hide and a longer reply can fall within one layout pass.
            // A collapsed child does not propagate DesiredSize changes.
            bubble.InvalidateMeasure();
        }else{
            // Keep text stable during breathing and page turns.
            // A slightly taller action may still fit within the original
            // padding. Leave at least one full DIP above the illustration.
            if(room<=speechHeight||(room+3.6)*actor.Zoom+1<=speechInset){
                PositionSpeech();
                return;
            }
            // One unexpected taller action may intervene. Move up just once
            // and wait for the next utterance before lowering the bubble.
            speechHeight=Actor.TallestPose;
        }
        double bottom=(speechHeight+3.6)*actor.Zoom+8;
        speechInset=Math.Ceiling(bottom*dpi)/dpi;
        if(speechHost==null)bubble.Margin=new Thickness(0,0,0,speechInset);
        else PositionSpeech();
    }
    static Forms.ToolStripMenuItem Item(Forms.ToolStripItemCollection items,string name,Action run,bool check=false){
        var v=new Forms.ToolStripMenuItem(name);items.Add(v);v.Checked=check;
        if(run!=null)v.Click+=delegate{run();};return v;
    }
    void UpdateTip(){
        if(tray!=null)tray.Text=Shell.Edition+" · "+(life.WatchPaused?"视频已暂停 · 右键结束陪看":
            life.Watching?"陪看中 · 右键结束陪看":
            "双击召回 · 右键设置")+(PassThrough?" · Alt 互动":"");
    }
    Forms.ContextMenuStrip CreateMenu(Action populate){
        var menu=new Forms.ContextMenuStrip();
        menu.Font=new Drawing.Font("Microsoft YaHei UI",9.5f);
        menu.ShowImageMargin=false;menu.ShowCheckMargin=true;
        menu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            e.Cancel=menuOpen||dialog!=null||life.Suspended||leaving;
            if(!e.Cancel){CancelClicks();populate();}
        };
        menu.Opened+=delegate{menuOpen=true;};
        menu.Closed+=delegate{menuOpen=false;};
        return menu;
    }
    void MakeTray(){
        using(var stream=typeof(Pet).Assembly.GetManifestResourceStream("rei.ico")){
            tray=new Forms.NotifyIcon { Icon=new Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize) };
        }
        UpdateTip();
        popup=CreateMenu(Populate);
        tray.ContextMenuStrip=trayPopup=CreateMenu(PopulateTray);
        tray.MouseDoubleClick+=delegate(object o,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Recall();};
        tray.Visible=!testing;
    }
    internal void Recall(){
        CancelClicks();hidden=false;Home();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        VisibilityCheck();if(IsVisible)Shell.Raise(this);Dirty();
    }
    void Menu(){
        if(menuOpen||dialog!=null||popup==null||life.Suspended)return;
        popup.Show(Forms.Cursor.Position);
    }
    void OutfitIcon(Forms.ToolStripItem item,int id){
        Drawing.Bitmap icon;
        if(!outfitIcons.TryGetValue(id,out icon)){
            icon=OutfitChoice.MenuIcon(id,Math.Max(56,popup.Font.Height*3));
            outfitIcons.Add(id,icon);
        }
        item.ImageScaling=Forms.ToolStripItemImageScaling.None;
        item.Image=icon;
    }
    void LoadOutfitIcons(Forms.ToolStripItemCollection items){
        for(int i=0;i<OutfitChoice.All.Length;i++)
            OutfitIcon(items[i],WithHood(OutfitChoice.All[i].Id));
    }
    static Forms.ToolStripItemCollection ResetMenu(Forms.ContextMenuStrip menu){
        var items=menu.Items;
        while(items.Count>0){var old=items[0];items.RemoveAt(0);old.Dispose();}
        return items;
    }
    Forms.ToolStripItemCollection Group(Forms.ToolStripItemCollection menu,string label,string name,bool enabled){
        var item=Item(menu,label,null);
        item.Name=name;item.Enabled=enabled;
        return item.DropDownItems;
    }
    void ActionItem(Forms.ToolStripItemCollection menu,string label,string key){
        Item(menu,label,()=>Do(key),life.Pose==key).Name=key;
    }
    bool CanEndWatch {get{return life.WatchSession;}}
    void WatchItem(Forms.ToolStripItemCollection menu){
        bool end=CanEndWatch;
        var item=Item(menu,life.WatchPaused?"结束陪看  ·  视频已暂停":end?"结束陪看":"陪我看会儿",
            ()=>life.SetWatching(!end),life.Watching);
        item.Name="watch";
        item.ToolTipText=end?"结束本次陪看，识别到新视频时会再次自动陪看。":"抱膝坐下，沿用当前的鼠标穿透设置。可从托盘结束陪看。";
    }
    void EndFocus(Forms.ToolStripItemCollection menu){
        Item(menu,"结束专注",()=>{until=0;life.Focus(0);Dirty();}).Name="endFocus";
    }
    void Populate(){
        var m=ResetMenu(popup);
        Item(m,"快捷聊天",()=>OpenChat("quick")).Name="quick";
        Item(m,"完整聊天",()=>OpenChat("chat")).Name="chat";
        m.Add(new Forms.ToolStripSeparator());
        var clothes=Item(m,"换装",null);
        clothes.Name="wardrobe";
        var wardrobe=clothes.DropDownItems;
        ((Forms.ToolStripDropDownMenu)clothes.DropDown).ShowCheckMargin=true;
        foreach(var choice in OutfitChoice.All){
            int id=choice.Id;
            var row=Item(wardrobe,choice.ToString(),id==4?null:new Action(()=>Outfit(id)),actor.Art.Id==WithHood(id));
            if(id==4){
                row.Name="coat";
                bool down=WithHood(id)==5;
                ((Forms.ToolStripDropDownMenu)row.DropDown).ShowCheckMargin=true;
                var raised=Item(row.DropDownItems,"戴上帽子",()=>WearCoat(false),!down);
                var lowered=Item(row.DropDownItems,"放下帽子",()=>WearCoat(true),down);
                row.DropDownOpening+=delegate{OutfitIcon(raised,4);OutfitIcon(lowered,5);};
            }
        }
        clothes.DropDownOpening+=delegate{LoadOutfitIcons(wardrobe);};
        bool available=!life.WatchSession;
        var poses=Group(m,"姿势","poses",available);
        if(!life.Resting)ActionItem(poses,"自动陪伴","auto");
        ActionItem(poses,"自然站立","stand");
        ActionItem(poses,"桌边托腮","desk");
        ActionItem(poses,"抱膝发呆","knees");
        ActionItem(poses,"静静读书","read");
        var actions=Group(m,"互动","actions",available);
        ActionItem(actions,"摸摸头","pat");
        ActionItem(actions,"喂饭团","eat");
        ActionItem(actions,"喝水","drink");
        ActionItem(actions,"伸懒腰","stretch");
        if(actor.Art.Id==Wardrobe.Chibi){
            actions.Add(new Forms.ToolStripSeparator());
            ActionItem(actions,"挥挥手","wave");
            ActionItem(actions,"比个心","smile");
            ActionItem(actions,"举起小猫画","drawing");
            ActionItem(actions,"送一束花","flowers");
            ActionItem(actions,"抱着枕头","pillow");
        }
        m.Add(new Forms.ToolStripSeparator());
        WatchItem(m);
        var focus=Group(m,life.Focusing?"一起专注  ·  还剩 "+Math.Ceiling(life.FocusLeft/60)+" 分钟":"一起专注",
            "focus",available||life.Focusing);
        if(life.Focusing)EndFocus(focus);
        if(available){
            if(life.Focusing)focus.Add(new Forms.ToolStripSeparator());
            foreach(int minutes in new[]{15,25,45}){
                int n=minutes;
                Item(focus,n+" 分钟",()=>{until=0;life.Focus(n);Dirty();});
            }
        }
        Item(m,life.Talk==0?"退出安静模式":"安静模式",()=>{
            until=0;life.Quiet(life.Talk!=0);Dirty();
        },life.Talk==0).Name="quiet";
        bool sleeping=life.Resting;
        var rest=Item(m,sleeping?"叫醒她":"让她休息",()=>Do(sleeping?"wake":"nap"));
        rest.Name="rest";rest.Enabled=available;
    }
    void PopulateTray(){
        var m=ResetMenu(trayPopup);
        var hide=Item(m,hidden?"原地显示":"暂时隐藏",ToggleHidden);
        hide.Name="ToggleHidden";
        if(shortcutActive)hide.ShortcutKeyDisplayString=HideShortcut;
        else if(!testing&&Flag("hideShortcut"))hide.ShortcutKeyDisplayString="快捷键不可用";
        Item(m,"召回到右下角",Recall).Name="recall";
        if(CanEndWatch||life.Focusing){
            m.Add(new Forms.ToolStripSeparator());
            if(CanEndWatch)WatchItem(m);
            if(life.Focusing)EndFocus(m);
        }
        m.Add(new Forms.ToolStripSeparator());
        var pass=Item(m,"鼠标穿透",()=>{
            cfg["pass"]=PassThrough?"0":"1";
            MousePreferenceChanged();Dirty();
        },PassThrough);
        pass.Name="pass";
        if(PassThrough)pass.ShortcutKeyDisplayString="Alt 互动";
        var sizes=Group(m,"调整大小   ·   "+Percent+"%","sizes",true);
        foreach(int pct in new[]{40,60,80,100,125,150,200,250}){
            int n=pct;
            Item(sizes,n+"%    "+Math.Round(1.8*n)+" px"+(n==100?"   默认":""),()=>SetSize(n),Percent==n);
        }
        AddDisplayMenu(m);
        m.Add(new Forms.ToolStripSeparator());
        Item(m,"设置…",()=>Dispatcher.BeginInvoke(new Action(Edit))).Name="settings";
        Item(m,"退出",()=>Dispatcher.BeginInvoke(new Action(Close))).Name="exit";
    }
    internal void VerifyMenus(){
        if(!testing)throw new InvalidOperationException();
        MakeTray();
        for(int i=0;i<OutfitChoice.All.Length;i++){
            Populate();
            var outfits=((Forms.ToolStripMenuItem)popup.Items["wardrobe"]).DropDownItems;
            LoadOutfitIcons(outfits);
            var choice=OutfitChoice.All[i];
            var item=outfits[i];
            if(item.Image==null||item.Image.Height<50||item.Text!=choice.ToString())throw new Exception("outfit preview");
            if(choice.Id==4)((Forms.ToolStripMenuItem)item).DropDownItems[0].PerformClick();
            else item.PerformClick();
            var copy=new Dictionary<string,string>(cfg);
            if(actor.Art.Id!=choice.Id||OutfitChoice.Read(copy)!=choice)throw new Exception("outfit");
            foreach(string action in new[]{"auto","stand","desk","knees","read","stretch","drink","pat","eat"}){
                var entries=popup.Items.Find(action,true);
                if(entries.Length!=1)throw new Exception("expected one entry for "+action);
                entries[0].PerformClick();
                Tick(null,EventArgs.Empty);
            }
        }
        Outfit(Wardrobe.RadioFila);
        Populate();
        var menu=((Forms.ToolStripMenuItem)popup.Items["wardrobe"]).DropDown;
        var coat=menu.Items;
        int radio=Array.IndexOf(OutfitChoice.All,OutfitChoice.ForArt(Wardrobe.RadioFila));
        if(!((Forms.ToolStripMenuItem)coat[radio]).Checked||cfg["outfit"]!="radio-fila")throw new Exception("outfit check");
        LoadOutfitIcons(coat);menu.CreateControl();menu.PerformLayout();
        using(var preview=new Drawing.Bitmap(menu.Width,menu.Height)){
            menu.DrawToBitmap(preview,menu.ClientRectangle);
            preview.Save("wardrobe-menu.png",Drawing.Imaging.ImageFormat.Png);
        }
        var hood=((Forms.ToolStripMenuItem)coat["coat"]).DropDownItems;
        if(coat.Count!=OutfitChoice.All.Length||hood.Count!=2)throw new Exception("coat variants");
        hood[1].PerformClick();
        if(actor.Art.Id!=5||WithHood(4)!=5||cfg["outfit"]!="4")throw new Exception("lower hood");
        coat[radio].PerformClick();
        if(actor.Art.Id!=Wardrobe.RadioFila||cfg["hoodDown"]!="1")throw new Exception("independent hood");
        coat[0].PerformClick();
        Populate();
        var remembered=((Forms.ToolStripMenuItem)popup.Items["wardrobe"]).DropDownItems;
        hood=((Forms.ToolStripMenuItem)remembered["coat"]).DropDownItems;
        if(!((Forms.ToolStripMenuItem)hood[1]).Checked)throw new Exception("saved hood selection");
        hood[1].PerformClick();
        if(actor.Art.Id!=5)throw new Exception("restore lowered hood");
        hood[0].PerformClick();if(actor.Art.Id!=4)throw new Exception("raise hood");
        foreach(Forms.ToolStripItem item in popup.Items)
            if(item.Text.Contains("散步")||item.Text.Contains("出发点"))throw new Exception("obsolete movement command");
        PopulateTray();
        if(tray.ContextMenuStrip!=trayPopup||trayPopup==popup||
            popup.Items.ContainsKey("settings")||trayPopup.Items.ContainsKey("chat"))
            throw new Exception("menu separation");
        if(PassThrough)throw new Exception("click-through must start off");
        trayPopup.Items["pass"].PerformClick();
        if(!PassThrough)throw new Exception("enable click-through");
        trayPopup.Items["pass"].PerformClick();
        if(PassThrough)throw new Exception("disable click-through");
        var zoom=(Forms.ToolStripMenuItem)trayPopup.Items["sizes"];
        int[] tests={40,60,80,100,125,150,200,250};
        for(int i=0;i<tests.Length;i++){
            zoom.DropDownItems[i].PerformClick();
            UpdateLayout();
            if(Percent!=tests[i]||Math.Abs(actor.Zoom*100-tests[i])>.01)throw new Exception("size");
        }
        SetSize(260);if(Percent!=250)throw new Exception("upper");
        SetSize(10);if(Percent!=40)throw new Exception("lower");
        SetSize(100);
        var d=new Dictionary<string,string>(cfg);
        var o=new Options(d);
        o.PreviewSize+=Apply;
        var field=typeof(Options).GetField("scale",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        var slider=(Slider)field.GetValue(o);
        slider.Value=137;
        if(Math.Abs(actor.Zoom-1.37)>.001||Percent!=100)throw new Exception("size preview");
        o.VerifyPages();
        o.Close();Apply();
        if(Math.Abs(actor.Zoom-1)>.001||actor.Art.Id!=4)throw new Exception("settings cancel");
        ApplyWardrobe(d);
        if(actor.Art.Id!=Wardrobe.RadioFila||cfg["outfit"]!="radio-fila")throw new Exception("settings outfit apply");
        trayPopup.Items["ToggleHidden"].PerformClick();
        if(IsVisible)throw new Exception("hide");
        Recall();
        if(!IsVisible&&!fullscreen)throw new Exception("recall");
        popup.Items["quiet"].PerformClick();
        Populate();
        if(!((Forms.ToolStripMenuItem)popup.Items["quiet"]).Checked||life.Bubble=="")
            throw new Exception("enter quiet from menu");
        popup.Items["quiet"].PerformClick();
        Populate();
        if(((Forms.ToolStripMenuItem)popup.Items["quiet"]).Checked||life.Bubble=="")
            throw new Exception("exit quiet from menu");
        Do("nap");
        int beforePat=life.Generation;
        ((Forms.ToolStripMenuItem)popup.Items["actions"]).DropDownItems["pat"].PerformClick();
        if(!life.Napping||life.Pose!="sleep"||life.Generation!=beforePat||life.Bubble!="……嗯，我还在")
            throw new Exception("menu pat must not wake or replace the current pose");
        Do("wake");
        VerifyTouch();
    }
    void Cleanup(){
        StopVoice();
        if(session!=null)session.Dispose();
        closed=true;clock.Stop();if(chat!=null)chat.ShutdownPanel();Save();
        if(popup!=null)popup.Dispose();
        if(trayPopup!=null)trayPopup.Dispose();
        foreach(var icon in outfitIcons.Values)icon.Dispose();
        if(tray!=null){tray.Visible=false;tray.Icon.Dispose();tray.Dispose();}
    }
}
