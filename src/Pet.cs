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
using System.Runtime.InteropServices;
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
    Forms.ContextMenuStrip popup;
    Options dialog;
    bool hidden,fullscreen,drag,pressed,locked,closed,rightPressed;
    Point initial,origin;
    double last,checkScreen,lastPaint,blinkAt=2.4,phase,saveAt;
    string status="";
    double until;
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    public Pet(bool test)
    {
        testing=test;
        cfg=test?new Dictionary<string,string>():Shell.Load();
#if PLAYTEST
        if(!test&&cfg.Count==0){cfg["pass"]="0";cfg["scale"]="140";}
#endif
        life=new Life(cfg);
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
        bubble.BorderThickness=new Thickness(1);bubble.Padding=new Thickness(10,5,10,6);
        bubble.CornerRadius=new CornerRadius(11);bubble.HorizontalAlignment=HorizontalAlignment.Center;
        bubble.VerticalAlignment=VerticalAlignment.Bottom;bubble.Child=message;bubble.IsHitTestVisible=false;
        bubble.Visibility=Visibility.Collapsed;grid.Children.Add(bubble);Content=grid;
        actor.Art=new Wardrobe(WithHood(Number("outfit",0,0,4)));
        Apply();
        SourceInitialized+=delegate{
            Shell.Init(this);
            Home();
            double x,y;
            if(double.TryParse(Get("x",""),NumberStyles.Float,CultureInfo.InvariantCulture,out x)
                &&double.TryParse(Get("y",""),NumberStyles.Float,CultureInfo.InvariantCulture,out y)
                && Math.Abs(x)<100000 && Math.Abs(y)<100000) Move(x-Width/2,y-Height);
            homeCenter=Left+Width/2;
            double anchor;
            if(double.TryParse(Get("homeCenter",""),NumberStyles.Float,CultureInfo.InvariantCulture,out anchor)
                &&Math.Abs(anchor-homeCenter)<=(Get("free","0")=="1"?Shell.Here(this).Width:Number("radius",300,80,800)+1))homeCenter=anchor;
            Shell.Pass(this,Flag("pass")&&!Shell.Alt());
            fullscreen=Flag("full")&&Shell.Fullscreen(this);
            if(fullscreen&&!testing)Opacity=0;
        };
        Loaded+=delegate{
            if(elapsed.IsRunning)return;
            if(!testing)MakeTray();
            elapsed.Start();
            clock.Interval=TimeSpan.FromMilliseconds(32);clock.Tick+=Tick;clock.Start();
            if(!testing)introPending=store.FirstRun;
        };
        MouseLeftButtonDown+=Down;MouseMove+=Motion;MouseLeftButtonUp+=Up;
        MouseRightButtonDown+=delegate{rightPressed=true;};
        MouseRightButtonUp+=delegate{if(rightPressed){rightPressed=false;Menu();}};
        MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            SetSize(Percent+Math.Sign(e.Delta)*10);e.Handled=true;
        };
        Closed+=delegate{Cleanup();};
        Closing+=OnLeaving;
    }
    string Get(string key,string fallback){string v;return cfg.TryGetValue(key,out v)?v:fallback;}
    bool Flag(string key){return Get(key,"1")=="1";}
    int Number(string key,int fallback,int min,int max){
        int n;return int.TryParse(Get(key,""),out n)?Math.Max(min,Math.Min(max,n)):fallback;
    }
    void Notice(string text){status=text;until=elapsed.Elapsed.TotalSeconds+1.8;}
    int Percent { get{return Number("scale",100,Options.MinSize,Options.MaxSize);} }
    void SetSize(int value){
        value=Math.Max(Options.MinSize,Math.Min(Options.MaxSize,value));
        cfg["scale"]=value.ToString();Apply();HomeAnchor();Notice(value+"%  ·  "+Math.Round(1.8*value)+" px");Dirty();
    }
    void Apply(int preview=0)
    {
        double x=Left+Width/2,y=Top+Height;
        double z=(preview>0?preview:Percent)/100.0;
        actor.Zoom=z;actor.Opacity=Number("opacity",100,40,100)/100.0;
        Width=Math.Max(166,148*z);Height=Math.Max(220*z+62,184*z+96);
        Topmost=Flag("top");bubble.MaxWidth=Math.Min(Width-6,202);
        if(IsLoaded)Move(x-Width/2,y-Height);
        actor.InvalidateVisual();
    }
    void Home(){var a=Shell.Area(this);Move(a.Right-Width-1,a.Bottom-Height-13);HomeAnchor();}
    void Move(double x,double y){
        Rect r=Shell.Clamp(this,new Rect(x,y,Width,Height));
        Left=r.Left;Top=r.Top;
    }
    void Dirty(){saveAt=elapsed.Elapsed.TotalSeconds+.7;}
    void Save(){
        if(testing)return;
        cfg["x"]=(Left+Width/2).ToString("R",CultureInfo.InvariantCulture);
        cfg["y"]=(Top+Height).ToString("R",CultureInfo.InvariantCulture);
        cfg["outfit"]=Math.Min(4,actor.Art.Id).ToString();
        cfg["homeCenter"]=homeCenter.ToString("R",CultureInfo.InvariantCulture);
        life.Save(cfg); Shell.Save(cfg);store.Flush();saveAt=0;
    }
    void Edit(){
        if(dialog!=null){dialog.Activate();return;}
        var d=new Dictionary<string,string>(cfg);
        d["roam"]=life.Roam?"1":"0";d["remind"]=life.Remind?"1":"0";
        d["rest"]=life.RestMinutes.ToString();d["water"]=life.WaterMinutes.ToString();
        bool startup=Shell.Startup;d["startup"]=startup?"1":"0";
        dialog=new Options(d);dialog.Topmost=true;
        dialog.ConnectionRequested+=delegate{if(!testing)ChatWindow.ShowConnection(dialog,store);};
        var anchor=new Point(Left+Width/2,Top+Height);
        dialog.PreviewSize+=delegate(int value){
            Apply(value);Move(anchor.X-Width/2,anchor.Y-Height);
        };
        try{
            if(dialog.ShowDialog()==true){
                foreach(string k in new[]{"scale","opacity","pass","top","full","free","speed","radius","walkMin","walkMax","spanMin","spanMax","talk","hoodDown"})cfg[k]=d[k];
                if(actor.Art.Id>=4)Outfit(4);
                UpdateTip();
                life.Roam=d["roam"]=="1";life.Remind=d["remind"]=="1";
                life.Configure(cfg);
                life.RestMinutes=int.Parse(d["rest"]);life.WaterMinutes=int.Parse(d["water"]);
                if(!testing && startup!=(d["startup"]=="1")){
                    Shell.Startup=!startup;
                    if(Shell.Startup==startup)MessageBox.Show("开机启动项没有更改，请检查当前账户权限。","凌波丽");
                }
                Apply();Move(anchor.X-Width/2,anchor.Y-Height);HomeAnchor();Save();Notice("已保存。");
            }else{
                Apply();Move(anchor.X-Width/2,anchor.Y-Height);
            }
        }finally{dialog=null;}
    }
    void Down(object s,MouseButtonEventArgs e){
        if(pressed||leaving)return;
        initial=Shell.Cursor(this);origin=new Point(Left,Top);pressed=true;
        pressTime=elapsed.Elapsed.TotalSeconds;longPress=false;
        clickZone=PressZone(e.GetPosition(actor),pressTime);
        CaptureMouse();e.Handled=true;
    }
    void Motion(object s,MouseEventArgs e){
        if(!pressed)return;
        MovePressed(Shell.Cursor(this)-initial);
    }
    void MovePressed(Vector delta){
        if(delta.Length>5&&!longPress)drag=true;
        if(drag)Move(origin.X+delta.X,origin.Y+delta.Y);
    }
    void Up(object s,MouseButtonEventArgs e){
        if(!pressed)return;
        bool moved=drag;ReleaseMouseCapture();pressed=drag=false;
        if(moved){
            // Reposition the existing pose. No pick-up, swing or drop animation.
            pending=null;actor.TouchPad=Rect.Empty;HomeAnchor();
            near=false;strokeTotal=0;nextStroke=elapsed.Elapsed.TotalSeconds+.6;
        }
        else if(!longPress)QueueTouch();
        Dirty();if(e!=null)e.Handled=true;
    }
    void Do(string a){
        if(a=="walk"&&chat!=null&&chat.IsVisible)chat.Hide();
        actor.TouchPad=Rect.Empty;pending=null;
        if(a=="pat"){Touch("head");return;}
        if(life.Napping && a!="nap" && a!="wake")life.Act("wake");
        until=0;life.Act(a);Dirty();
    }
    int WithHood(int id){return id==4&&Get("hoodDown","0")=="1"?5:id;}
    void ToggleHood(){
        cfg["hoodDown"]=Get("hoodDown","0")=="1"?"0":"1";
        Outfit(4);Dirty();
    }
    void Outfit(int id){
        id=WithHood(id);
        if(actor.Art.Id==id)return;
        var art=new Wardrobe(id);actor.Art=art;actor.Transition=-1;
        actor.InvalidateVisual();Dirty();
    }
    void VisibilityCheck(){
        bool off=hidden||fullscreen;
        if(off && IsVisible)Hide();
        if(off && chat!=null&&chat.IsVisible)chat.Hide();
        else if(!off&&!closed){
            if(!testing)Opacity=1;
            if(!IsVisible){Show();Shell.Init(this);Shell.Pass(this,Flag("pass")&&!Shell.Alt());}
        }
    }
    void Tick(object s,EventArgs e){
        double now=elapsed.Elapsed.TotalSeconds,dt=now-last;last=now;
        if(saveAt>0 && now>=saveAt && dialog==null&&!drag)Save();
        if(now>=checkScreen){
            checkScreen=now+.42;
            fullscreen=Flag("full")&&Shell.Fullscreen(this);
            VisibilityCheck();
        }
        if(locked && (popup==null||!popup.Visible))locked=false;
        if(pressed){
            Motion(null,null);
            if(!Shell.LeftDown())Up(null,null);
        }
        if(rightPressed&&!Shell.RightDown()){
            rightPressed=false;
            if(!hidden&&!fullscreen)Menu();
        }
        if(leaving&&now>=exitTime){Close();return;}
        bool pause=hidden||fullscreen||locked||dialog!=null||pressed&&!longPress;
        Service(now,pause);
        // Keep the current pose while distinguishing a tap from a double click.
        life.Talking=pending!=null||chat!=null&&chat.IsVisible;
        life.Tick(dt,Shell.IdleSeconds(),pause);
        if(hidden||fullscreen)return;
        bool pass=Flag("pass")&&!Shell.Alt()&&!pressed&&!rightPressed;
        if(actor.CanTouch==pass){actor.CanTouch=!pass;actor.InvalidateVisual();}
        Shell.Pass(this,pass);
        if(!pass && !pressed)Cursor=Cursors.Hand;else Cursor=pressed?Cursors.SizeAll:Cursors.Arrow;
        // The desktop compositor moves the window. Keep its last frame, including
        // hands, book and desk, exactly where the pointer picked it up.
        if(drag)return;
        if(!pause)phase+=Math.Min(dt,.16);
        string a=life.Pose;
        bool landing=CompleteStep(a,pause?0:Math.Min(.15,dt));
        if(landing)a="walk";
        else if(actor.Pose!=a||seen!=life.Generation){
            seen=life.Generation;
            bool from=Upright(actor.Pose);
            bool to=Upright(a);
            int reverse=actor.Pose=="walk"&&actor.Rising?actor.Transition:-1;
            actor.Transition=-1;
            if(from!=to && a!="pillow" && !leaving && !pressed){
                // Going to or from a desk or a book, keep the forward lean.
                // Inserting an upright stool pose would reverse it for one frame.
                string seat=to?actor.Pose:a;
                bool stroll=a=="walk"||actor.Pose=="walk";
                actor.FloorSeat=stroll&&seat=="knees";
                actor.SeatStages=actor.FloorSeat?5:stroll&&(seat=="desk"||seat=="read")?3:4;
                actor.Transition=to?actor.SeatStages-1:0;actor.Rising=to;
            }
            if(a=="walk")StartTrail();
            if(a=="read"||a=="sleep")life.Record(a);
            actor.Age=0;actor.Pose=a;
            if(reverse>=0&&actor.Transition==0&&!to)actor.Age=Math.Min(reverse,actor.SeatStages-1)/actor.SeatRate;
        }else if(!pause)actor.Age+=Math.Min(dt,.16);
        if(actor.Transition>=0&&!pause){
            // Keep the same total time as the four-panel stool transition.
            int f=(int)(actor.Age*actor.SeatRate);
            actor.Transition=f>=actor.SeatStages?-1:actor.Rising?actor.SeatStages-1-f:f;
            if(actor.Transition<0)actor.Age=0;
        }
        if(a=="walk"&&!landing&&!pause&&actor.Transition<0)FollowTrail(Math.Min(.15,dt));
        double blink=phase-blinkAt;
        if(blink>DeskLids.BlinkTime)blinkAt=phase+3.2+random.NextDouble()*4.4;
        double oldBlink=actor.Blink;
        actor.Blink=DeskLids.Blink(blink);
        bool deskChange=actor.FixedDesk&&actor.PaintedLids!=actor.LidAmount;
        bool fast=deskChange||a=="walk"||actor.Age<.7||phase<actor.HeartUntil||actor.Blink>0||oldBlink>0||
            actor.Transition>=0||a=="read"&&actor.PageTime<BookPage.Seconds+.06;
        if(!fast&&now-lastPaint<.083)return;
        lastPaint=now;
        var pt=Shell.Cursor(this);
        // At rest the illustrated eyes keep their original shape and direction.
        double dx=pt.X-Left-Width/2,dy=pt.Y-Top-actor.HeadY-15*actor.Zoom;
        double nearby=a=="stand"?Math.Max(0,1-Math.Sqrt(dx*dx+dy*dy)/(155*actor.Zoom)):0;
        actor.LookX+=(nearby*Math.Max(-.55,Math.Min(.55,dx/(72*actor.Zoom)))-actor.LookX)*.21;
        actor.LookY+=(nearby*Math.Max(-.4,Math.Min(.4,dy/(100*actor.Zoom)))-actor.LookY)*.21;
        actor.Time=phase;
        if(!actor.FixedDesk||deskChange)actor.InvalidateVisual();
        DisplaySpeech(now<until?status:life.Bubble);
    }
    void DisplaySpeech(string text){
        if(string.IsNullOrEmpty(text)){
            if(bubble.Visibility!=Visibility.Collapsed){
                bubble.Visibility=Visibility.Collapsed;
                message.Text="";
            }
            return;
        }
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleY;
        double room=actor.SpeechClearance;
        bool start=bubble.Visibility!=Visibility.Visible||message.Text!=text||
            speechZoom!=actor.Zoom||speechDpi!=dpi;
        if(start){
            message.Text=text;
            speechHeight=room;speechZoom=actor.Zoom;speechDpi=dpi;
            bubble.Visibility=Visibility.Visible;
            // A hide and a longer reply can fall within one layout pass.
            // A collapsed child does not propagate DesiredSize changes.
            bubble.InvalidateMeasure();
        }else{
            // The whole window already moves along the path. Leave layout and
            // glyph positions untouched during breathing, page turns and steps.
            // A slightly taller action may still fit within the original
            // padding. Leave at least one full DIP above the illustration.
            if(room<=speechHeight||(room+3.6)*actor.Zoom+1<=bubble.Margin.Bottom)return;
            // One unexpected taller action may intervene. Move up just once
            // and wait for the next utterance before lowering the bubble.
            speechHeight=Actor.TallestPose;
        }
        double bottom=(speechHeight+3.6)*actor.Zoom+8;
        bubble.Margin=new Thickness(0,0,0,Math.Ceiling(bottom*dpi)/dpi);
    }
    static Forms.ToolStripMenuItem Item(Forms.ToolStripItemCollection items,string name,Action run,bool check=false){
        var v=new Forms.ToolStripMenuItem(name);items.Add(v);v.Checked=check;
        if(run!=null)v.Click+=delegate{run();};return v;
    }
    void UpdateTip(){
        if(tray!=null)tray.Text=Shell.Edition+" · "+(Flag("pass")?"按住 Alt ":"")+"双击聊天 / 右键菜单";
    }
    void MakeTray(){
        tray=new Forms.NotifyIcon();
        using(var b=new Drawing.Bitmap(32,32))using(var g=Drawing.Graphics.FromImage(b)){
            g.SmoothingMode=Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(Drawing.Brushes.LightSteelBlue,1,1,30,30);
            g.FillEllipse(Drawing.Brushes.MidnightBlue,6,6,20,20);
            g.FillEllipse(Drawing.Brushes.IndianRed,10,10,12,12);
            g.FillEllipse(Drawing.Brushes.White,12,11,4,4);
            var h=b.GetHicon();
            try{using(var icon=Drawing.Icon.FromHandle(h))tray.Icon=(Drawing.Icon)icon.Clone();}
            finally{DestroyIcon(h);}
        }
        UpdateTip();
        popup=new Forms.ContextMenuStrip();popup.Font=new Drawing.Font("Microsoft YaHei UI",9.5f);
        popup.ShowImageMargin=false;popup.ShowCheckMargin=true;
        popup.Opening+=delegate(object s,System.ComponentModel.CancelEventArgs e){
            e.Cancel=dialog!=null;
            if(!e.Cancel)Populate();
        };
        popup.Opened+=delegate{locked=true;};
        popup.Closed+=delegate{locked=false;};
        tray.ContextMenuStrip=popup;
        tray.MouseDoubleClick+=delegate(object o,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Recall();};
        tray.Visible=!testing;
    }
    internal void Recall(){
        hidden=false;Home();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        fullscreen=Flag("full")&&Shell.Fullscreen(this);
        VisibilityCheck();if(IsVisible&&!Topmost)Shell.Raise(this);Dirty();
    }
    void Menu(){
        if(locked||dialog!=null||popup==null)return;
        popup.Show(Forms.Cursor.Position);
    }
    void Populate(){
        var m=popup.Items;
        while(m.Count>0){var old=m[0];m.RemoveAt(0);old.Dispose();}
        Item(m,Shell.Edition+"   ·   "+Wardrobe.Names[actor.Art.Id],null).Enabled=false;
        m.Add(new Forms.ToolStripSeparator());
        var wardrobe=Item(m,"换装",null).DropDownItems;
        for(int i=0;i<5;i++){int n=i;Item(wardrobe,i==4?"牛角扣连帽大衣":Wardrobe.Names[i],()=>Outfit(n),Math.Min(4,actor.Art.Id)==i);}
        wardrobe.Add(new Forms.ToolStripSeparator());
        Item(wardrobe,Get("hoodDown","0")=="1"?"大衣 · 戴上帽子":"大衣 · 放下帽子",ToggleHood);
        var choices=Item(m,"姿势与互动",null).DropDownItems;
        string[] names={"自动陪伴","自然站立","桌边托腮","抱膝发呆","静静读书","散步一会儿","伸懒腰","喝水","摸摸头","喂饭团"};
        string[] actions={"auto","stand","desk","knees","read","walk","stretch","drink","pat","eat"};
        for(int i=0;i<names.Length;i++){
            string key=actions[i];var it=Item(choices,names[i],()=>Do(key),life.Pose==key);
            if(key=="walk")it.Enabled=life.Roam;
        }
        Item(m,"喂饭团",()=>Do("eat"));
        Item(m,life.Napping?"叫醒她":"让她休息",()=>Do(life.Napping?"wake":"nap"));
        m.Add(new Forms.ToolStripSeparator());
        Item(m,"偶尔散步",()=>{life.Roam=!life.Roam;Dirty();},life.Roam);
        Item(m,"鼠标穿透   ·   Alt 互动",()=>{cfg["pass"]=Flag("pass")?"0":"1";UpdateTip();Dirty();},Flag("pass"));
        var sizes=Item(m,"调整大小   ·   "+Percent+"%",null).DropDownItems;
        foreach(int pct in new[]{40,60,80,100,125,150,200,250}){
            int n=pct;
            Item(sizes,n+"%    "+Math.Round(1.8*n)+" px"+(n==100?"   默认":""),()=>SetSize(n),Percent==n);
        }
        sizes.Add(new Forms.ToolStripSeparator());
        Item(sizes,"自定义大小…",()=>Dispatcher.BeginInvoke(new Action(Edit)));
        Item(m,"设置…",()=>Dispatcher.BeginInvoke(new Action(Edit)));
        m.Add(new Forms.ToolStripSeparator());
        Item(m,hidden?"显示":"暂时隐藏",()=>{hidden=!hidden;VisibilityCheck();});
        Item(m,"回到右下角",Recall);
        m.Add(new Forms.ToolStripSeparator());
        Item(m,Flag("pass")?"和我聊聊    Alt + 双击":"和我聊聊    双击",()=>OpenChat("chat"));
        Item(m,"陪伴日记",()=>OpenChat("diary"));
        Item(m,"记忆和称呼",()=>OpenChat("memory"));
        var focus=Item(m,life.Focusing?"一起专注  ·  还剩 "+Math.Ceiling(life.FocusLeft/60)+" 分钟":"一起专注",null).DropDownItems;
        foreach(int minutes in new[]{15,25,45}){
            int n=minutes;
            Item(focus,n+" 分钟",()=>{life.Focus(n);Dirty();});
        }
        if(life.Focusing)Item(focus,"结束专注",()=>{life.Focus(0);Dirty();});
        if(life.Pose=="walk")Item(m,"就在这里坐下",()=>Do("settle"));
        Item(m,"回到出发点",ReturnToSpot);
        Item(m,"退出",()=>Dispatcher.BeginInvoke(new Action(Close)));
    }
    internal void VerifyMenus(){
        if(!testing)throw new InvalidOperationException();
        MakeTray();
        for(int i=0;i<5;i++){
            Populate();
            ((Forms.ToolStripMenuItem)popup.Items[2]).DropDownItems[i].PerformClick();
            if(actor.Art.Id!=i)throw new Exception("outfit");
            for(int j=0;j<10;j++){
                ((Forms.ToolStripMenuItem)popup.Items[3]).DropDownItems[j].PerformClick();
                Tick(null,EventArgs.Empty);
            }
        }
        var coat=((Forms.ToolStripMenuItem)popup.Items[2]).DropDownItems;
        coat[6].PerformClick();
        if(actor.Art.Id!=5||WithHood(4)!=5)throw new Exception("lower hood");
        coat[0].PerformClick();coat[4].PerformClick();
        if(actor.Art.Id!=5)throw new Exception("restore lowered hood");
        coat[6].PerformClick();if(actor.Art.Id!=4)throw new Exception("raise hood");
        popup.Items[7].PerformClick();
        if(life.Roam)throw new Exception("roam");
        popup.Items[8].PerformClick();
        if(Flag("pass"))throw new Exception("pass");
        var zoom=(Forms.ToolStripMenuItem)popup.Items[9];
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
        if(Math.Abs(actor.Zoom-1)>.001)throw new Exception("size cancel");
        popup.Items[12].PerformClick();
        if(IsVisible)throw new Exception("hide");
        Recall();
        if(!IsVisible&&!fullscreen)throw new Exception("recall");
        Do("nap");
        int beforePat=life.Generation;
        ((Forms.ToolStripMenuItem)popup.Items[3]).DropDownItems[8].PerformClick();
        if(!life.Napping||life.Pose!="sleep"||life.Generation!=beforePat||life.Bubble!="……嗯。我还在。")
            throw new Exception("menu pat must not wake or replace the current pose");
        Do("wake");
        VerifyTouch();
    }
    void Cleanup(){
        closed=true;clock.Stop();if(chat!=null)chat.ShutdownPanel();Save();
        if(popup!=null)popup.Dispose();
        if(tray!=null){tray.Visible=false;tray.Icon.Dispose();tray.Dispose();}
    }
}
