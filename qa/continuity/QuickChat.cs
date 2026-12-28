using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Exercise the built application with a disposable profile, transparent windows
// and a loopback-only service. Never inject system input or capture the desktop.
internal static partial class Probe
{
    static Window chat;
    static object store;
    static int replies, drawings;
    static IList History { get { return Read<IList>(store, "History"); } }
    static TextBox Composer { get { return Find<TextBox>("聊天输入框"); } }

    static IEnumerable<T> Visible<T>(DependencyObject parent) where T : FrameworkElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var node = VisualTreeHelper.GetChild(parent, i);
            var control = node as FrameworkElement;
            if (control != null && !control.IsVisible) continue;
            if (node is T) yield return (T)node;
            foreach (var child in Visible<T>(node)) yield return child;
        }
    }
    static T Find<T>(string name) where T : FrameworkElement
    {
        chat.UpdateLayout();
        var result = Visible<T>(chat).SingleOrDefault(c => AutomationProperties.GetName(c) == name);
        Check(result != null, "missing " + name);
        return result;
    }
    static void Click(string name)
    {
        var button = Find<Button>(name);
        Check(button.IsEnabled, "disabled " + name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
    }
    static void Press(Key key)
    {
        var box = Composer;
        box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box),
            Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
    }
    static void Pump()
    {
        var frame = new DispatcherFrame();
        chat.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    static void WaitFor(Func<bool> ready, string description)
    {
        var timer = Stopwatch.StartNew();
        do {
            Pump();
            if (ready()) return;
            System.Threading.Thread.Sleep(10);
        } while (timer.Elapsed.TotalSeconds < 8);
        throw new Exception("timeout: " + description);
    }
    static void Open(string mode) { Call(chat, "OpenPage", mode); Pump(); }
    static void Snapshot(string name)
    {
        Pump();
        var grid = (FrameworkElement)chat.Content;
        Save(Render(grid, grid.ActualWidth, grid.ActualHeight), name + ".png");
    }
    static string Turn(string question)
    {
        int before = replies;
        Composer.Text = question;
        Click("发送");
        WaitFor(() => replies == before + 1, "reply");
        var lines = History;
        Check(lines.Count == replies * 2, "one pair per turn, got " + lines.Count + " lines for " + replies + " replies");
        Check(Composer.Text == "", "draft not cleared after turn " + replies + ", length " + Composer.Text.Length);
        Check(Read<bool>(lines[lines.Count - 2], "IsUser") &&
            Read<string>(lines[lines.Count - 2], "Text") == question, "original user message");
        return Read<string>(lines[lines.Count - 1], "Text");
    }
    static void CheckThread()
    {
        chat.UpdateLayout();
        var bubbles = Visible<TextBlock>(chat).Select(t => t.Text).ToList();
        var lines = History;
        Check(lines.Count == replies * 2, "saved turn count");
        for (int i = 0; i < lines.Count; i++)
        {
            var text = Read<string>(lines[i], "Text");
            Check(Read<bool>(lines[i], "IsUser") == (i % 2 == 0) && !string.IsNullOrWhiteSpace(text),
                "message order " + i);
            Check(bubbles.Remove(text), "missing full message " + i);
        }
        foreach (object item in lines)
            Check(!bubbles.Contains(Read<string>(item, "Text")), "duplicate full message");
    }
    static void CornerPanels()
    {
        var water=Read<object>(life,"WaterReminder");
        var rest=Read<object>(life,"RestReminder");
        Call(water,"Tick",60.0,1,false,false);Call(rest,"Tick",60.0,1,false,false);
        Rect area=Read<Rect>(pet,"workArea");
        foreach(int size in new[]{40,140,250}){
            Call(pet,"Apply",size);
            foreach(bool right in new[]{false,true})foreach(bool bottom in new[]{false,true}){
                var body=Read<Rect>(pet,"Body");
                double x=right?area.Right-body.Right:area.Left-body.Left;
                double y=bottom?area.Bottom-body.Bottom:area.Top-body.Top;
                Call(pet,"DragTo",new Point(x,y),
                    new Point(x+body.Left+body.Width*.5,y+body.Top+body.Height*.5),true);
                Call(chat,"FollowPet",pet);
                Pump();
                Call(pet,"DisplaySpeech","雨停了，猫还在檐下。我想把这本书的下一页念给你听。");
                Pump();
                Call(pet,"DisplayReminders");Pump();
                var cards=Read<Window>(pet,"reminders");
                var boxes=new[]{Read<Rect>(pet,"Figure"),Read<Rect>(pet,"SpeechBounds"),
                    Read<Rect>(pet,"QuickBounds"),new Rect(cards.Left,cards.Top,cards.ActualWidth,cards.ActualHeight)};
                Rect screen=area;screen.Inflate(1,1);
                for(int i=0;i<boxes.Length;i++){
                    Check(!boxes[i].IsEmpty&&screen.Contains(boxes[i]),"panel offscreen "+i+" "+boxes[i]);
                    for(int j=0;j<i;j++)Check(!boxes[i].IntersectsWith(boxes[j]),
                        "overlap "+size+"% "+i+" "+boxes[i]+" with "+j+" "+boxes[j]);
                }
            }
        }
        Call(water,"Complete");Call(rest,"Complete");Call(pet,"DisplayReminders");
        Call(pet,"DisplaySpeech","");Call(pet,"Apply",0);
        Console.WriteLine("All four corners at 40/140/250%, caption, quick chat and simultaneous reminders fit together");
    }
    static void DoubleClickShortcut()
    {
        var timer = Read<DispatcherTimer>(pet, "clock");
        var caption = Read<TextBlock>(pet, "message");
        var spot = new Point(pet.Width / 2, pet.Height - 80);
        Set(pet, "checkScreen", double.MaxValue);
        Call(pet, "Do", "read");
        bool isolated=Has(pet,"clickWake");
        bool legacy=baseline&&!isolated&&assembly.GetName().Version<new Version(2,1,7,0);
        Call(pet,"DisplaySpeech",Read<string>(life,"Bubble"));
        Action<int> tap=delegate(int index){
            string old=caption.Text;
            int version=Read<int>(life,"BubbleVersion"),scene=Read<int>(pet,"reactionVersion");
            double bond=Read<double>(life,"Affection");
            Call(pet,"BeginPress",spot);
            Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
            bool keep=isolated?index<2:index==1&&!legacy;
            if(keep)Check(caption.Text==old&&Read<int>(life,"BubbleVersion")==version&&
                Read<int>(pet,"reactionVersion")==scene&&Read<double>(life,"Affection")==bond,
                "pending click caused interaction");
            else Check(caption.Text!=""&&caption.Text!=old&&caption.Text==Read<string>(life,"Bubble")&&
                Read<int>(life,"BubbleVersion")==version+1,"missing immediate reply");
        };
        int silentVersion=Read<int>(life,"BubbleVersion"),silentScene=Read<int>(pet,"reactionVersion");
        double silentBond=Read<double>(life,"Affection");
        // Let the actual desktop dispatcher expire the pair. No simulated
        // extra click, key press or Service call should be needed to open it.
        tap(0);
        string first = caption.Text;
        tap(1);
        var latency = Stopwatch.StartNew();
        Check(!chat.IsVisible && Read<int>(pet,"openCount")==0, "opened before end of click sequence");
        timer.Start();
        try { WaitFor(() => chat.IsVisible, "double click to open quick chat"); }
        finally { timer.Stop(); latency.Stop(); }
        Console.WriteLine("Quick chat visible {0} ms after second release, Windows setting {1} ms",
            latency.ElapsedMilliseconds, System.Windows.Forms.SystemInformation.DoubleClickTime);
        Check(Read<int>(pet,"openCount")==1 && Read<bool>(chat,"IsQuick") && (legacy||caption.Text==first) &&
            History.Count==0 && Composer.Text=="", "double click added a line or opened the wrong page");
        const string draft = "等一下再发";
        Composer.Text = draft;
        int opens=1;
        var repeat=new List<long>();
        for(int i=0;i<5;i++){
            Press(Key.Escape); Pump();
            Check(!chat.IsVisible, "escape after double click");
            tap(0);first=caption.Text;tap(1);
            latency.Restart();
            timer.Start();
            try { WaitFor(() => chat.IsVisible, "repeat quick shortcut"); }
            finally { timer.Stop(); latency.Stop(); }
            repeat.Add(latency.ElapsedMilliseconds);
            opens++;
            Check(Read<int>(pet,"openCount")==opens && Read<bool>(chat,"IsQuick") && (legacy||caption.Text==first) &&
                Composer.Text==draft && History.Count==0 && replies==0,"repeated shortcut changed draft");
        }
        if(isolated)Check(Read<int>(life,"BubbleVersion")==silentVersion&&Read<int>(pet,"reactionVersion")==silentScene&&
            Read<double>(life,"Affection")==silentBond,"pair triggered delayed touch");
        repeat.Sort();
        Console.WriteLine("Five reopens after second release, median {0} ms, range {1}-{2} ms",
            repeat[2],repeat[0],repeat[4]);
        if(baseline)return;
        Press(Key.Escape); Pump();
        Check(!chat.IsVisible, "escape after double click");
        // Hold the animation timer stopped. Measure when the text changes,
        // separately from the end of WPF's first layout and redraw.
        var elapsed=Read<Stopwatch>(pet,"elapsed");
        var textSignal=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty,typeof(TextBlock));
        long changed=-1;
        EventHandler onText=delegate{if(changed<0)changed=latency.ElapsedMilliseconds;};
        textSignal.AddValueChanged(caption,onText);
        var singles=new List<long>();
        try{
            for(int i=0;i<5;i++){
                int before=Read<int>(life,"BubbleVersion");
                changed=-1;latency.Restart();tap(0);
                WaitFor(()=>Read<int>(life,"BubbleVersion")==before+1,"single without frame timer");
                Check(changed>=0&&caption.Text!=""&&caption.Text==Read<string>(life,"Bubble")&&!chat.IsVisible,"missing single");
                if(i==0)Console.WriteLine("First single: text {0} ms, layout completed {1} ms",changed,latency.ElapsedMilliseconds);
                singles.Add(changed);
                double ready=elapsed.Elapsed.TotalSeconds+.12;
                WaitFor(()=>elapsed.Elapsed.TotalSeconds>=ready,"quiet interval");
            }
            int stamp=Read<int>(life,"BubbleVersion");
            changed=-1;latency.Restart();tap(0);
            Point start=Read<Point>(pet,"initial");
            double dpi=Read<double>(pet,"pointerDpi");
            Call(pet,"ClickMotion",new Point(start.X*dpi+128,start.Y*dpi));
            Check(changed>=0&&Read<int>(life,"BubbleVersion")==stamp+1,"moving away failed to confirm immediately");
            singles.Sort();
            Console.WriteLine("Five single taps median {0} ms, pointer moved away {1} ms",singles[2],changed);
            double end=elapsed.Elapsed.TotalSeconds+.32;
            WaitFor(()=>elapsed.Elapsed.TotalSeconds>=end,"movement deadline");
            Check(Read<int>(life,"BubbleVersion")==stamp+1,"travel replayed first single");
        }finally{textSignal.RemoveValueChanged(caption,onText);}
        int beforeRun=Read<int>(life,"BubbleVersion");
        timer.Start();
        try {
            for(int i=0;i<5;i++){
                tap(i);
                // A third click beyond the former 200 ms cutoff is still in this run.
                double next=elapsed.Elapsed.TotalSeconds+(i==1?.230:.110);
                WaitFor(()=>elapsed.Elapsed.TotalSeconds>=next,"spaced tap");
            }
            double end=elapsed.Elapsed.TotalSeconds+.30;
            WaitFor(()=>elapsed.Elapsed.TotalSeconds>=end,"settle continuous taps");
            Check(!chat.IsVisible&&Read<int>(pet,"openCount")==opens&&
                Read<int>(life,"BubbleVersion")==beforeRun+3,"spaced taps opened chat or missed a line");
            for(int i=0;i<2;i++){
                int version=Read<int>(life,"BubbleVersion");
                tap(0);
                double next=elapsed.Elapsed.TotalSeconds+.32;
                WaitFor(()=>elapsed.Elapsed.TotalSeconds>=next,"two ordinary taps");
                Check(Read<int>(life,"BubbleVersion")==version+1,"slow tap did not resolve once");
            }
        } finally { timer.Stop(); }
        Check(!chat.IsVisible&&Read<int>(pet,"openCount")==opens,"slow clicks opened chat");
        elapsed.Reset();
        foreach(int count in new[]{1,3,4,12,32}){
            int version=Read<int>(life,"BubbleVersion");
            for(int i=0;i<count;i++)tap(i);
            Call(pet,"Service",.30,false);Pump();
            Check(!chat.IsVisible&&Read<int>(pet,"openCount")==opens&&
                Read<int>(life,"BubbleVersion")==version+(count==1?1:count-2),count+" taps changed focus or reply count");
        }
        tap(0);first=caption.Text;tap(1);
        Call(pet,"Service",.30,false);
        Pump();
        Check(chat.IsVisible&&Read<bool>(chat,"IsQuick")&&caption.Text==first&&Read<int>(pet,"openCount")==opens+1&&
            Composer.Text==draft&&History.Count==0&&replies==0,"reopen lost draft or sent a synthetic message");
        Console.WriteLine("Quick shortcut OK | silent doubles, 230 ms before third, slow taps, 5 spaced taps, 1/3/4/12/32 taps, Esc, draft intact");
    }
    static void Offline()
    {
        Check(!Read<bool>(store, "Online") && !Read<bool>(store, "HasKey"), "offline by default");
        Open("quick");
        Check(chat.ActualHeight < 180 && chat.Left + chat.ActualWidth <= pet.Left + 1, "compact beside pet");
        Check(!Find<Button>("发送").IsEnabled, "empty draft");
        Snapshot("quick");
        var area = SystemParameters.WorkArea;
        pet.Left = area.Left + 10;
        pet.Top = area.Top;
        Pump();
        Check(chat.Left >= pet.Left + pet.Width - 1 && chat.Top >= area.Top - 1 &&
            chat.Left + chat.ActualWidth <= area.Right + 1, "follows pet to left edge");
        CornerPanels();
        Press(Key.Escape); Pump();
        Check(!chat.IsVisible, "escape closes quick chat");
        Open("quick");
        const string draft = "我叫小满，我喜欢桂花乌龙";
        Composer.Text = draft;
        Click("展开完整聊天"); Pump();
        Check(Composer.Text == draft && History.Count == 0, "expand keeps draft");
        chat.Width = 380; chat.Height = 460;
        Pump();
        var bounds = chat.RestoreBounds;
        Click("快捷聊天"); Pump();
        Check(Composer.Text == draft && History.Count == 0, "collapse keeps draft");
        Press(Key.Return); Press(Key.Return);
        Click("展开完整聊天");
        WaitFor(() => replies == 1, "first reply");
        CheckThread();
        Check(chat.RestoreBounds == bounds, "restore full window");
        Check(Turn("你还记得我喜欢什么吗？").Contains("桂花乌龙"), "remember preference");
        Click("快捷聊天");
        Check(Turn("我叫什么？").Contains("小满"), "remember name");
        Turn("明天我要参加星河面试");
        Click("展开完整聊天");
        Check(Turn("还记得我的面试吗？").Contains("星河"), "continue offline topic");
        Click("快捷聊天");
        var reply = Turn("给我画只猫");
        Check(Read<string>(life, "Bubble") == reply, "quick reply in pet bubble");
        Click("展开完整聊天"); Click("快捷聊天"); Click("展开完整聊天"); Pump();
        Check(drawings == 1 && Read<string>(life, "Pose") == "drawing", "one requested action");
        CheckThread();
        Snapshot("continued");
        Click("切换深色");
        string multi = "未发送的第一行\r\n" + new string('雨', 500);
        Composer.Text = multi;
        Click("快捷聊天"); Pump();
        Check(chat.ActualHeight < 200 && Composer.Text == multi, "long draft stays compact");
        Snapshot("quick-dark");
        Press(Key.Escape); Pump(); Open("chat");
        Check(Composer.Text == multi && replies == 6, "multiline draft survives reopen");
        Composer.Clear();
        Click("切换浅色");
        Console.WriteLine("Offline OK | shared draft, history, name, preference, plan and single action");
    }

    // Hold each response until the UI has changed layouts. Validate what arrived
    // on the wire, including roles, ordering and the absence of offline memories.
    static void Respond(TcpListener server, string[] expected, string answer, Action during)
    {
        WaitFor(server.Pending, "local POST");
        using (var client = server.AcceptTcpClient())
        using (var stream = client.GetStream())
        {
            stream.ReadTimeout = 5000;
            var header = new StringBuilder();
            while (header.Length < 8192 && !header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                int ch = stream.ReadByte();
                Check(ch >= 0, "incomplete headers");
                header.Append((char)ch);
            }
            var reader = new StringReader(header.ToString());
            Check(reader.ReadLine() == "POST /v1/chat/completions HTTP/1.1", "local POST target");
            int size = 0;
            string line;
            while (!string.IsNullOrEmpty(line = reader.ReadLine()))
            {
                Check(!line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase), "no key");
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    size = int.Parse(line.Substring("Content-Length:".Length));
                if (line.StartsWith("Expect:", StringComparison.OrdinalIgnoreCase))
                    Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
            }
            Check(size > 0 && size < 65536, "request size");
            byte[] payload = new BinaryReader(stream).ReadBytes(size);
            var json = new JavaScriptSerializer();
            var data = (IDictionary)json.DeserializeObject(Encoding.UTF8.GetString(payload));
            var messages = (IList)data["messages"];
            Check(messages.Count == expected.Length + 1, "only the current online session");
            var role = (IDictionary)messages[0];
            string background = (string)role["content"];
            Check((string)role["role"] == "system" && !background.Contains("小满") &&
                !background.Contains("桂花乌龙") && !background.Contains("星河"), "private profile");
            for (int i = 0; i < expected.Length; i++)
            {
                var msg = (IDictionary)messages[i + 1];
                Check((string)msg["role"] == (i % 2 == 0 ? "user" : "assistant") &&
                    (string)msg["content"] == expected[i], "context " + i);
            }
            during();
            Check(!server.Pending(), "layout change must not resend");
            if (answer == null) return;
            string body = json.Serialize(new { choices = new[] { new { message = new { content = answer } } } });
            Write(stream, "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: " +
                Encoding.UTF8.GetByteCount(body) + "\r\n\r\n" + body);
        }
    }
    static void Write(Stream stream, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }
    static void Online()
    {
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        try
        {
            string url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/v1";
            Call(store, "Configure", true, "Local", url, "fiction", "");
            int before = replies;
            const string first = "说一件虚构的小事", next = "接着刚才的故事呢？", last = "我喜欢什么？";
            string answer = "纸船顺着小河漂到了桥下。\n" + new string('星', 80);
            const string second = "给我画只猫";
            Click("快捷聊天");
            Composer.Text = first;
            Click("发送");
            Respond(server, new[] { first }, answer, delegate {
                Composer.Text = next;
                Click("展开完整聊天"); Pump();
                Check(!Find<Button>("发送").IsEnabled && Composer.Text == next, "pending full draft");
                Check(Visible<TextBlock>(chat).Count(t => t.Text == first) == 1, "one pending message");
                Press(Key.Return);
                Click("快捷聊天"); Pump();
                Check(!Find<Button>("发送").IsEnabled && Composer.Text == next, "pending quick draft");
                Click("收起窗口（Esc）"); Pump();
                Check(!chat.IsVisible, "hidden during request");
            });
            WaitFor(() => replies == before + 1, "background reply");
            Check(!chat.IsVisible, "no forced reopen");
            var preview = Read<string>(life, "Bubble");
            Check(preview.StartsWith("纸船") && preview.Length < answer.Length, "short preview on pet");
            Open("chat"); CheckThread();
            Check(Composer.Text == next && Read<string>(History[History.Count - 1], "Text") == answer.Replace("。\n","\n"), "formatted full reply and new draft");
            Click("发送");
            Respond(server, new[] { first, answer, next }, second, delegate { Click("快捷聊天"); Pump(); });
            WaitFor(() => replies == before + 2, "second response");
            Check(drawings == 1, "model text does not trigger a gesture");
            Composer.Text = last;
            Press(Key.Return);
            Respond(server, new[] { first, answer, next, second, last }, null, delegate {
                Click("展开完整聊天"); Pump();
            });
            WaitFor(() => replies == before + 3, "local fallback after disconnect");
            CheckThread();
            var lines = History;
            Check(Read<string>(lines[lines.Count - 2], "Text") == last &&
                Read<string>(lines[lines.Count - 1], "Text").Contains("桂花乌龙") &&
                Composer.Text == "" && !server.Pending(), "one local answer without retyping");
            Console.WriteLine("Loopback OK | 3 sends, 3 requests, 2 model replies, 1 local fallback, no profile shared");
        }
        finally { server.Stop(); }
    }
    static void Fixture(string dir, Func<DateTime> clock, Dictionary<string,string> settings)
    {
        store = Make("ChatStore", dir, clock);
        var area = SystemParameters.WorkArea;
        pet = (Window)Make("Pet", true, settings);
        pet.Opacity = 0;
        pet.Show();
        Read<DispatcherTimer>(pet, "clock").Stop();
        pet.Left = area.Right - pet.Width - 10;
        pet.Top = area.Bottom - pet.Height - 10;
        life = Read<object>(pet, "life");
        Set(life,"Clock",clock);
        Call(store,"ConnectCare",life);
        Set(life, "Record", (Action<string>)(name => { if (name == "drawing") drawings++; }));
        Set(pet, "store", store);
        Call(pet, "EnsureChat");
        chat = Read<Window>(pet, "chat");
        chat.Opacity = 0;
        chat.ShowActivated = false;
        chat.GetType().GetEvent("RepliedTo").AddEventHandler(chat, (Action<string>)(s => replies++));
    }
    static void CrossDay()
    {
        // Cross the date boundary by reopening the same fictional profile.
        // Use actual quick/full chat buttons for mode commands on both days.
        string dir = Path.Combine(Environment.CurrentDirectory, "trip-" + Guid.NewGuid().ToString("N"));
        DateTime now = new DateTime(2027,12,31,18,0,0);
        Func<DateTime> clock = () => now;
        var settings = new Dictionary<string,string> {
            {"talk","2"},{"Roam","0"},{"Remind","1"},{"WaterMinutes","1"},{"RestMinutes","2"}
        };
        Fixture(dir, clock, settings);
        Open("quick");
        Turn("明天下午三点有一场面试");
        Click("展开完整聊天");
        Check(Turn("明天有什么安排？").Contains("面试"), "plan missing in full chat");
        Turn("先别打扰我");
        Check(Read<int>(life,"Talk")==0 && Read<string>(life,"Bubble")=="", "duplicate full chat acknowledgement");
        Call(life,"Save",settings);
        pet.Close();
        now = new DateTime(2028,1,1,15,0,0);
        Fixture(dir, clock, settings);
        Check(Read<int>(life,"Talk")==0 && History.Count==6, "quiet and plan on restart");
        Open("quick");
        string watch = Turn("凌波丽，陪我看会儿");
        Check(Read<bool>(life,"Watching") && Read<string>(life,"Bubble")==watch, "legacy name or quick confirmation");
        Press(Key.Escape); Pump();
        Call(life,"Tick",7200.0,7200u,false);
        var water = Read<object>(life,"WaterReminder");
        var rest = Read<object>(life,"RestReminder");
        foreach(var card in new[]{water,rest})
            Check(Read<bool>(card,"Pending") && !Read<bool>(card,"Expanded"), "cards while watching");
        Check(Read<string>(life,"Bubble")=="" && !Read<bool>(store,"CarePending"), "interruption while watching");
        now = now.AddHours(2);
        Open("quick");
        Turn("绫波丽，结束陪看");
        Press(Key.Escape); Pump();
        Call(life,"Tick",5.0,5u,false);
        Check(!Read<bool>(life,"Watching") && Read<int>(life,"Talk")==0, "watch exit changed quiet");
        foreach(var card in new[]{water,rest}){
            Check(Read<bool>(card,"Expanded"), "lost deferred card");
            Call(life,"AcceptReminder",card,true);
        }
        Call(life,"Tick",10.0,10u,false);
        Check(!Read<bool>(water,"Pending") && !Read<bool>(rest,"Pending")
            && Read<string>(life,"Bubble")=="", "quiet answer or duplicate card");
        Set(life,"Remind",false);
        Call(life,"Tick",3600.0,6u,false);
        Check(Read<string>(life,"Bubble")=="", "private reminder during quiet");
        Open("quick");
        Turn("可以说话了");
        Press(Key.Escape); Pump();
        Check(Read<int>(life,"Talk")==2, "did not recover earlier talk level");
        Call(life,"Tick",3600.0,6u,false);
        Check(Read<string>(life,"Bubble").Contains("面试"), "plan lost behind quiet and watch");
        Call(life,"Tick",3600.0,6u,false);
        Check(!Read<string>(life,"Bubble").Contains("面试") && History.Count==12, "repeated plan or synthetic chat turn");
        pet.Close();
        Console.WriteLine("Cross-day OK | quick/full, quiet restart, watch, two deferred cards and exactly one plan");
    }
    static void VoiceTurns(string dir)
    {
        replies=0;
        Fixture(dir,()=>new DateTime(2026,12,26,16,30,0),new Dictionary<string,string>());
        try {
            var calls=new List<string>();
            Set(life,"Voice",(Func<string,string,bool>)((cue,text)=>{calls.Add(cue+"/"+text);return true;}));
            Action<string,string> send=(question,cue)=>{
                calls.Clear();
                string answer=Turn(question);
                Check(Read<string>(life,"Bubble")==answer,"speech changed the visible reply");
                Check(cue==null?calls.Count==0:calls.Count==1&&calls[0]==cue+"/"+answer,
                    "wrong input/reply pair for "+question+" -> "+answer);
            };
            Open("quick");
            send("我回来了","欢迎回来");
            send("她说我回来了",null);
            // Sending while the previous touch overlay is active used to
            // remove the *new* hearts as the old glance was dismissed.
            var body=Read<FrameworkElement>(pet,"actor");
            Set(pet,"checkScreen",double.MaxValue);
            Action step=()=>{
                Set(pet,"last",Read<Stopwatch>(pet,"elapsed").Elapsed.TotalSeconds-.04);
                Call(pet,"Tick",null,EventArgs.Empty);
            };
            Call(pet,"Do","stand");
            for(int i=0;i<22;i++)step();
            Call(pet,"Tap",false);step();
            Check(Read<string>(body,"Pose")=="aside","missing glance before chat");
            send("牵手","牵手");
            step();
            Check(Read<string>(body,"Pose")=="hand"&&Read<double>(body,"HeartUntil")>Read<double>(body,"Time"),
                "previous glance stole hand or hearts");
            Click("展开完整聊天");
            send("送你一份礼物","收礼");
            send("今天不要说晚安",null);
            send("おやすみなさい","晚安");
            CheckThread();
            Console.WriteLine("Voice turns OK | quick/full, one caption per explicit interaction, no stale trigger");
        } finally {pet.Close();}
    }
    static void Run()
    {
        string dir = Path.Combine(Environment.CurrentDirectory, "fiction-" + Guid.NewGuid().ToString("N"));
        Fixture(dir+"-shortcut", () => DateTime.Now, new Dictionary<string,string>());
        try { DoubleClickShortcut(); } finally { pet.Close(); }
        if(baseline)return;
        Fixture(dir, () => DateTime.Now, new Dictionary<string,string>());
        Offline();
        Online();
        var beforeClose = History;
        pet.Close();
        var saved = Read<IList>(Make("ChatStore", dir), "History");
        Check(saved.Count == replies * 2, "reopen count");
        for (int i = 0; i < saved.Count; i++)
            Check(Read<string>(saved[i], "Text") == Read<string>(beforeClose[i], "Text") &&
                Read<bool>(saved[i], "IsUser") == Read<bool>(beforeClose[i], "IsUser"), "reopen line " + i);
        Console.WriteLine("Reopened OK | {0} messages, no lost or duplicate turns", saved.Count);
        replies=0;
        CrossDay();
        VoiceTurns(dir+"-voice");
    }
}
