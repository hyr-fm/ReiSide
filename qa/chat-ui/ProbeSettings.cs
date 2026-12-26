using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;

internal sealed partial class ChatWindow
{
    static void Assert(bool yes, string label)
    {
        if (!yes) throw new Exception("Failed: " + label);
        Console.WriteLine("OK " + label);
    }
    static IEnumerable<T> Components<T>(DependencyObject p) where T : DependencyObject
    {
        if (p is T) yield return (T)p;
        int n = VisualTreeHelper.GetChildrenCount(p);
        for (int i=0; i<n; i++) foreach(var c in Components<T>(VisualTreeHelper.GetChild(p,i))) yield return c;
    }
    static T Find<T>(DependencyObject p,string name) where T : FrameworkElement
    {
        foreach(var c in Components<T>(p)) if (AutomationProperties.GetName(c)==name && c.Visibility!=Visibility.Collapsed) return c;
        throw new Exception("Not found: "+name);
    }
    static void Click(DependencyObject p,string name)
    {
        var b=Find<Button>(p,name);
        if (!b.IsEnabled) throw new Exception("Not enabled: "+name);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
    }
    static bool DialogHeight(ChatWindow window,double desired)
    {
        // 410 DIP falls halfway between two physical pixels at 125%.
        double scale=VisualTreeHelper.GetDpi(window).DpiScaleY;
        double target=Math.Min(desired,window.MaxHeight);
        Console.WriteLine("Dialog height {0} DIP, requested {1}, scale {2}",window.Height,target,scale);
        return Math.Abs(window.Height-target)*scale<=.500001;
    }
    static void Pump()
    {
        var frame=new DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, new Action(delegate { frame.Continue=false; }));
        Dispatcher.PushFrame(frame);
    }
    void Snapshot(string filename,int w,int h)
    {
        Width=w;Height=h;
        root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        Pump();
        root.UpdateLayout();
        var output=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        output.Render(root);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(output));
        using (var f = File.Create(Path.Combine("qa","chat-ui",filename+".png"))) png.Save(f);
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            var app = new Application();
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            string dir=Path.Combine("qa","chat-ui","mock-"+Guid.NewGuid().ToString("N").Substring(0,8));
            var s=new ChatStore(dir);
            string reply="",mood="";
            var w=new ChatWindow(s,r=>reply=r);
            w.MoodChanged+=m=>mood=m;
            w.Navigate("intro");
            w.Snapshot("intro",428,570);
            Click(w.stage,"就这样叫我");Pump();
            Assert(s.FirstRun && w.page=="intro" && w.noticeText.Text.Contains("以后再说吧"),"empty name offers the same choice");
            Click(w.stage,"以后再说吧");w.Snapshot("chat",428,570);
            Assert(!s.FirstRun && s.Nickname.Length==0 && w.page=="chat" && reply=="嗯，不着急","intro defer");
            Assert(w.phrases.Visibility==Visibility.Visible && w.phraseToggle.Visibility==Visibility.Collapsed,"empty chat shows starters");
            w.Theme(true);w.Snapshot("short-dark",428,570);w.Theme(false);
            w.Snapshot("short-small",348,410);
            Assert(w.phrases.Visibility==Visibility.Collapsed && w.phraseToggle.Visibility==Visibility.Visible,"small window preserves conversation space");
            Click(w.stage,"常用短句");Pump();
            w.Snapshot("short-small-open",348,410);
            Assert(w.phrases.Visibility==Visibility.Visible && w.phrases.ActualHeight<=w.threadScroll.ActualHeight,"small window shows list on demand");
            Click(w.stage,"陪我工作");Pump();
            Assert(s.History.Count==0 && w.composer.Text=="陪我工作" && !w.busy,"quick phrases only prefill");
            w.FillPhrase("坐下来吧");
            Assert(w.composer.Text=="陪我工作","quick phrases protect existing draft");
            w.Snapshot("short-draft",428,570);
            w.composer.Clear();Click(w.stage,"常用短句");Pump();Click(w.stage,"收起");Pump();
            Assert(w.phrases.Visibility==Visibility.Collapsed && w.phraseToggle.Visibility==Visibility.Visible,"fold quick phrases");
            foreach(var sentence in new[]{"牵牵手","给我画只猫","歪歪头","坐下来吧","有点累了","今天很开心"}){
                Click(w.stage,"常用短句");Pump();Click(w.stage,sentence);Pump();
                Assert(w.composer.Text==sentence && s.History.Count==0 && !w.busy,"prefill "+sentence);
                w.composer.Clear();
            }
            w.composer.Text="你好";Click(w.stage,"发送");Pump();w.Snapshot("chat2",428,570);
            Assert(s.History.Count==2 && reply!="" && mood=="happy" && !w.busy,"send, callback, mood");
            w.Send("今天有点累了");Pump();
            Assert(s.History.Count==4 && mood=="tired","second message");
            Assert(Mood("今天不太开心")=="concern" && Mood("我不累了")=="relax" && Mood("我很累")=="tired","mood and negation");
            w.Snapshot("chat3",428,570);
            Assert(w.phrases.Visibility==Visibility.Collapsed && w.phraseToggle.Visibility==Visibility.Visible,"existing conversation remains unobstructed");
            Click(w.stage,"常用短句");Pump();
            w.Snapshot("short-expanded",428,570);
            Assert(w.DismissPhrases() && !w.DismissPhrases(),"escape dismisses manual picker first");
            w.composer.Text="还没想好怎么说。";
            Click(w.nav,"记忆");w.Snapshot("memory",428,570);
            Click(w.stage,"修改资料");w.Snapshot("profile",428,570);
            Find<TextBox>(w.overlay,"昵称").Text="小蓝";
            Find<TextBox>(w.overlay,"喜好").Text="安静地看书，在下雨的晚上喝茶。";
            Click(w.overlay,"保存");
            Assert(s.Nickname=="小蓝","profile edit");
            w.Snapshot("memory-edit",428,570);
            Click(w.stage,"新增记忆");w.Snapshot("memory-add",428,570);
            Find<TextBox>(w.overlay,"内容").Text="我喜欢热茶。";
            Click(w.overlay,"喜好");Click(w.overlay,"保存");
            Assert(s.Memories[0].Category=="喜好","new memory");
            w.Snapshot("memory-filled",428,570);
            Click(w.stage,"删除");w.Snapshot("memory-delete",428,570);Click(w.overlay,"删除记忆");
            Assert(s.Memories.Count==1,"delete memory");
            w.Snapshot("plan-empty",348,410);
            Click(w.stage,"新增记忆");Pump();
            Click(w.overlay,"安排");
            Find<TextBox>(w.overlay,"内容").Text="明天下午三点面试";
            w.Snapshot("plan-small",348,410);
            Click(w.overlay,"保存");w.Snapshot("plan-saved",428,570);
            Assert(s.Memories[0].Category=="安排" && s.Memories[0].Text.Contains("面试"),"add dated plan");
            string planId=s.Memories[0].Id;
            Click(w.stage,"编辑");Pump();
            Find<TextBox>(w.overlay,"内容").Text="后天上午九点面试";
            Click(w.overlay,"保存");w.Snapshot("plan-changed",348,410);
            Assert(s.Memories[0].Id==planId && s.Memories[0].Text.Contains("09:00"),"reschedule plan");
            Click(w.stage,"删除");Pump();Click(w.overlay,"删除记忆");
            Assert(s.Memories.Count==1,"delete dated plan");
            Click(w.nav,"日记");w.Snapshot("diary",428,570);
            Click(w.stage,"编辑");w.Snapshot("diary-edit",428,570);
            Find<TextBox>(w.overlay,DateTime.Today.ToString("yyyy.MM.dd")).Text="一张纸，一盏灯。";
            Click(w.overlay,"保存");
            Assert(s.Diary[0].Text=="一张纸，一盏灯。","journal edit");
            w.Snapshot("diary-edited",428,570);
            Click(w.stage,"删除");w.Snapshot("diary-delete",428,570);Click(w.overlay,"删除日记");
            Assert(s.Diary.Count==0,"delete journal");
            Assert(w.tabs.Children.Count==3,"only chat, diary and memories");
            Click(w.nav,"聊天");w.Snapshot("draft",428,570);
            var c=new ChatWindow(s,null,true);
            c.Snapshot("ai",456,410);
            Assert(c.nav.Parent==null && !c.CanCollapse() && c.Title=="ReiSide · 绫波丽 · AI 连接","separate settings");
            Find<CheckBox>(c.stage,"使用 AI 模型").IsChecked=true;
            c.Snapshot("ai-active",456,650);
            Click(c.stage,"本机");
            c.Snapshot("ai-local",456,650);
            Find<CheckBox>(c.stage,"允许 AI 主动关心").IsChecked=true;
            c.Snapshot("ai-care",456,650);
            Find<CheckBox>(c.stage,"向模型分享记忆").IsChecked=true;
            c.Snapshot("ai-small",348,410);
            var heading=Components<TextBlock>(c.root).Single(t=>t.Text==c.Title);
            Assert(heading.ActualHeight<heading.FontSize*2 && VisualTreeHelper.GetClip(heading)==null,"settings title fits smallest width");
            Find<Button>(c.stage,"减少每日上限").BringIntoView();
            c.Snapshot("ai-care-small",348,410);
            Click(c.stage,"保存设置");c.Snapshot("ai-confirm",456,650);
            c.Snapshot("ai-confirm-small",348,410);
            Click(c.overlay,"取消");
            c.Theme(true);c.Snapshot("ai-dark",456,650);
            Click(c.stage,"取消");
            Assert(c.closing && !s.Online && w.composer.Text=="还没想好怎么说。","discard settings preserves draft");
            w.Theme(true);w.Snapshot("dark",428,570);
            w.Snapshot("small",348,410);
            w.composer.Clear();
            w.Send("我想看一本书。"+new string('雨',350)+"\n"+new string('W',300));Pump();w.Snapshot("long",348,410);
            Click(w.stage,"管理记录");w.Snapshot("chat-edit",428,570);
            int before=s.History.Count;
            Click(w.stage,"删除消息");w.Snapshot("delete",348,410);
            Click(w.overlay,"删除");Assert(s.History.Count==before-1,"line deleted");
            w.Snapshot("post-delete",428,570);
            Click(w.stage,"清空");w.Snapshot("chat-reset",348,410);Click(w.overlay,"清空记录");
            Assert(s.History.Count==0 && s.Memories.Count>0,"clear history only");
            w.Snapshot("chat-empty-dark",348,410);
            Assert(!Components<TextBlock>(w.thread).Any(t=>t.Text.Contains("小蓝")),"reserved greeting");
            s.Affection=25;
            w.RefreshThread(false);
            w.Snapshot("chat-empty-familiar",348,410);
            Assert(Components<TextBlock>(w.thread).Any(t=>t.Text.Contains("小蓝")) && s.History.Count==0,"familiar local greeting");
            Click(w.nav,"记忆");w.Snapshot("memory-dark",348,410);
            Click(w.stage,"重置陪伴关系");w.Snapshot("reset",348,410);Click(w.overlay,"确认重置");
            Assert(s.Diary.Count==0 && s.Memories.Count==0 && s.FirstRun && s.Nickname=="","reset");
            w.Snapshot("intro-small",348,410);
            if(args.Length>0 && args[0]=="--window")
            {
                w.Opacity=0;
                w.ShowActivated=false;
                w.OpenPage("chat");Pump();
                Assert(w.IsVisible && w.page=="intro","first contact");
                Find<TextBox>(w.stage,"昵称").Text="小凌";
                Click(w.stage,"就这样叫我");Pump();
                Assert(reply=="……小凌，我记住了","intro reply");
                Assert(s.Nickname=="小凌" && w.CanCollapse(),"intro nickname, can collapse");
                w.composer.Text="草稿";
                Assert(!w.CanCollapse(),"draft prevents collapse");
                w.Close();Pump();
                Assert(!w.IsVisible && !w.closing,"close hides");
                w.OpenPage("chat");Pump();
                Assert(w.IsVisible && w.composer.Text=="草稿","reopen retains draft");
                w.composer.Clear();Pump();
                if(w.phrases.Visibility!=Visibility.Visible) Click(w.stage,"常用短句");
                Click(w.stage,"给我画只猫");Pump();
                Assert(w.composer.Text=="给我画只猫" && w.composer.IsKeyboardFocusWithin && w.composer.CaretIndex==w.composer.Text.Length && s.History.Count==0,"prefill keeps editing focus without network");
                w.composer.Text="草稿";Pump();
                w.OpenPage("ai");Pump();
                Assert(w.page=="chat" && w.password==null && w.composer.Text=="草稿","legacy connection entry disabled");
                Action<ChatWindow> visitor=null;
                Exception dialogError=null;
                EventManager.RegisterClassHandler(typeof(ChatWindow), FrameworkElement.LoadedEvent, new RoutedEventHandler(delegate(object sender,RoutedEventArgs e) {
                    var d=(ChatWindow)sender;
                    if(!d.connection || visitor==null) return;
                    d.Opacity=0;
                    var visit=visitor;
                    visitor=null;
                    d.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
                        try { visit(d); }
                        catch(Exception error){ dialogError=error; }
                        finally { if (!d.closing) d.Close(); }
                    }));
                }));
                var hostText=new TextBox{Text="不应丢失的其他设置"};
                var host=new Window{Content=hostText,Width=470,Height=600,Opacity=0,ShowInTaskbar=false,WindowStyle=WindowStyle.None};
                host.Show();Pump();
                Action open=delegate{
                    ShowConnection(host,s); Pump();
                    if(dialogError!=null) throw dialogError;
                    Assert(visitor==null && host.IsEnabled && host.IsVisible && hostText.Text=="不应丢失的其他设置","back to prior settings");
                    Assert(w.composer.Text=="草稿" && w.page=="chat" && w.IsVisible && w.password==null,"dialog keeps draft and original panel");
                };
                var countBefore=app.Windows.Count;
                var chatWidth=s.ReadUi("chatWidth","absent");
                var oldProvider=s.Provider;
                visitor=delegate(ChatWindow d){
                    Assert(DialogHeight(d,410),"compact when offline");
                    Find<CheckBox>(d.stage,"使用 AI 模型").IsChecked=true;
                    Assert(DialogHeight(d,650),"expanded when enabled");
                    Click(d.stage,"OpenAI");
                    d.password.Password="placeholder";
                    Find<CheckBox>(d.stage,"使用 AI 模型").IsChecked=false;
                    Assert(d.password.Password.Length==0 && DialogHeight(d,410),"hidden credential cleared");
                    Click(d.stage,"保存设置");
                };
                open();
                Assert(!s.HasKey && !s.Online && s.Provider==oldProvider,"hidden fields not stored");
                visitor=delegate(ChatWindow d){
                    Assert(d.Owner==host && !d.CanCollapse(),"modal ownership");
                    Find<CheckBox>(d.stage,"使用 AI 模型").IsChecked=true;
                    d.password.Password="test-placeholder";
                    Click(d.stage,"本机");d.UpdateLayout();
                    Assert(d.password.Password.Length==0,"no key carryover");
                    Click(d.stage,"保存设置");d.UpdateLayout();Click(d.overlay,"确认启用");
                };
                open();
                Assert(s.Provider=="Local" && s.Online && !s.ShareMemories && !s.ProactiveEnabled,"explicit opt-in");
                visitor=delegate(ChatWindow d){
                    Find<CheckBox>(d.stage,"向模型分享记忆").IsChecked=true;
                    Click(d.stage,"保存设置");d.UpdateLayout();
                    Assert(!s.ShareMemories && d.overlay.Visibility==Visibility.Visible,"share requires confirmation");
                    Click(d.overlay,"取消");Click(d.stage,"取消");
                };
                open();
                Assert(!s.ShareMemories && s.Online,"cancel leaves service unchanged");
                visitor=delegate(ChatWindow d){
                    Find<CheckBox>(d.stage,"允许 AI 主动关心").IsChecked=true;
                    d.UpdateLayout();
                    Click(d.stage,"减少每日上限");
                    Click(d.stage,"保存设置");d.UpdateLayout();
                    Assert(!s.ProactiveEnabled && d.overlay.Visibility==Visibility.Visible,"separate consent before care");
                    Click(d.overlay,"取消");Click(d.stage,"取消");
                };
                open();
                Assert(!s.ProactiveEnabled && s.DailyLimit==3,"cancel discards limit and consent");
                visitor=delegate(ChatWindow d){
                    Find<CheckBox>(d.stage,"允许 AI 主动关心").IsChecked=true;
                    d.UpdateLayout();
                    Click(d.stage,"减少每日上限");
                    Click(d.stage,"保存设置");d.UpdateLayout();Click(d.overlay,"确认启用");
                };
                open();
                Assert(s.ProactiveEnabled && !s.ShareMemories && s.DailyLimit==2 && s.UsedToday==0,"independent proactive setting");
                visitor=delegate(ChatWindow d){
                    Click(d.stage,"增加每日上限");Click(d.stage,"保存设置");d.UpdateLayout();
                    Assert(d.overlay.Visibility==Visibility.Visible && s.DailyLimit==2,"confirm cost increase");
                    Click(d.overlay,"取消");
                    Click(d.stage,"减少每日上限");Click(d.stage,"减少每日上限");Click(d.stage,"减少每日上限");
                    Assert(!Find<Button>(d.stage,"减少每日上限").IsEnabled,"limit floor");
                    Click(d.stage,"保存设置");
                };
                open();
                Assert(s.DailyLimit==0 && s.ProactiveEnabled && s.Online,"zero proactive allowance, chat stays enabled");
                visitor=delegate(ChatWindow d){
                    Find<CheckBox>(d.stage,"使用 AI 模型").IsChecked=false;
                    Click(d.stage,"保存设置");
                };
                open();
                Assert(!s.Online && !s.ProactiveEnabled,"restore offline");
                visitor=delegate(ChatWindow d){
                    Find<CheckBox>(d.stage,"使用 AI 模型").IsChecked=true;
                    Click(d.stage,"自定义");d.UpdateLayout();
                    Find<TextBox>(d.stage,"服务地址").Text="http://bad.example";
                    Find<TextBox>(d.stage,"模型名称").Text="demo";
                    d.password.Password="test-placeholder";
                    Find<CheckBox>(d.stage,"向模型分享记忆").IsChecked=true;
                    Find<CheckBox>(d.stage,"允许 AI 主动关心").IsChecked=true;
                    Find<TextBox>(d.stage,"服务地址").Text="http://bad2.example";
                    Assert(d.password.Password.Length==0 && Find<CheckBox>(d.stage,"向模型分享记忆").IsChecked==false &&
                        Find<CheckBox>(d.stage,"允许 AI 主动关心").IsChecked==false,"change address clears credentials and consent");
                    Click(d.stage,"保存设置");d.UpdateLayout();Click(d.overlay,"确认启用");d.UpdateLayout();
                    Assert(!d.closing && !s.Online && !s.ShareMemories && d.overlay.Visibility==Visibility.Visible,"bad endpoint refused");
                    Click(d.overlay,"取消");Click(d.surface,"返回设置");
                };
                open();
                Assert(app.Windows.Count==countBefore && s.ReadUi("chatWidth","absent")==chatWidth,"no lingering modal or size leakage");
                host.Close();Pump();
                w.OpenPage("memory");Pump();
                w.HidePanel();Pump();
                Assert(!w.IsVisible,"manual hide");
                w.Show();w.Navigate("chat");w.composer.Clear();Pump();
                var sink = new Window {Width=1, Height=1, Opacity=0, ShowInTaskbar=false, WindowStyle=WindowStyle.None};
                sink.Show();sink.Activate();Pump();
                Assert(!w.IsActive,"focus left chat");
                var timeout=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1150)};
                var wait=new DispatcherFrame();
                timeout.Tick+=delegate{timeout.Stop();wait.Continue=false;};
                timeout.Start();
                Dispatcher.PushFrame(wait);
                Assert(!w.IsVisible,"timed auto-collapse");
                sink.Close();
            }
            w.ShutdownPanel();
            app.Shutdown();
            return 0;
        }
        catch (Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}


