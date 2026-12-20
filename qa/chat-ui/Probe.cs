using System;
using System.IO;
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
            Click(w.stage,"先跳过");w.Snapshot("chat",428,570);
            Assert(!s.FirstRun && s.Nickname.Length==0 && w.page=="chat","intro skip");
            w.composer.Text="你好";Click(w.stage,"发送");Pump();w.Snapshot("chat2",428,570);
            Assert(s.History.Count==2 && reply!="" && mood=="happy" && !w.busy,"send, callback, mood");
            w.Send("今天有点累了");Pump();
            Assert(s.History.Count==4 && mood=="tired","second message");
            Assert(Mood("今天不太开心")=="concern" && Mood("我不累了")=="relax" && Mood("我很累")=="tired","mood and negation");
            w.Snapshot("chat3",428,570);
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
            Click(w.nav,"日记");w.Snapshot("diary",428,570);
            Click(w.stage,"编辑");w.Snapshot("diary-edit",428,570);
            Find<TextBox>(w.overlay,DateTime.Today.ToString("yyyy.MM.dd")).Text="一张纸，一盏灯。";
            Click(w.overlay,"保存");
            Assert(s.Diary[0].Text=="一张纸，一盏灯。","journal edit");
            w.Snapshot("diary-edited",428,570);
            Click(w.stage,"删除");w.Snapshot("diary-delete",428,570);Click(w.overlay,"删除日记");
            Assert(s.Diary.Count==0,"delete journal");
            Click(w.nav,"AI");w.Snapshot("ai",428,570);
            Find<CheckBox>(w.stage,"使用 AI 模型").IsChecked=true;
            w.Snapshot("ai-active",428,570);
            Click(w.stage,"本机");
            w.Snapshot("ai-local",428,700);
            Click(w.stage,"保存设置");w.Snapshot("ai-confirm",428,570);
            Click(w.overlay,"取消");
            Click(w.nav,"聊天");w.Snapshot("away",428,570);
            Click(w.overlay,"放弃更改");w.Snapshot("draft",428,570);
            Assert(!s.Online && w.composer.Text=="还没想好怎么说。","discard settings preserves draft");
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
                Assert(s.Nickname=="小凌" && w.CanCollapse(),"intro nickname, can collapse");
                w.composer.Text="草稿";
                Assert(!w.CanCollapse(),"draft prevents collapse");
                w.Close();Pump();
                Assert(!w.IsVisible && !w.closing,"close hides");
                w.OpenPage("chat");Pump();
                Assert(w.IsVisible && w.composer.Text=="草稿","reopen retains draft");
                w.OpenPage("ai");Pump();
                Assert(w.page=="ai" && !w.CanCollapse(),"settings prevent collapse");
                Find<CheckBox>(w.stage,"使用 AI 模型").IsChecked=true;
                w.password.Password="test-placeholder";
                Click(w.stage,"本机");Pump();
                Assert(w.password.Password.Length==0,"no key carryover");
                Click(w.stage,"保存设置");Pump();Click(w.overlay,"确认启用");Pump();
                Assert(s.Provider=="Local" && s.Online && !s.ShareMemories,"explicit opt-in");
                Find<CheckBox>(w.stage,"使用 AI 模型").IsChecked=false;
                Click(w.stage,"保存设置");Pump();
                Assert(!s.Online,"restore offline");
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
