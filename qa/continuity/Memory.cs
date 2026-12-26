using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static partial class Probe
{
    // Only public store operations, on throwaway data. Optionally create the
    // starting profile using a separate 2.0 / 2.0.1 binary, like Migration.
    static object Open(string dir) { return Make("ChatStore", dir); }
    static string Ask(object store, string question)
    {
        return ((Task<string>)Call(store, "ReplyAsync", question)).GetAwaiter().GetResult();
    }
    static void Save(object store, string id, string text, string category)
    {
        store.GetType().InvokeMember("SaveMemory", BindingFlags.InvokeMethod | flags, null, store,
            new object[] { id, text, category });
    }
    static string FindNote(object store, string word)
    {
        var notes = Read<IEnumerable>(store, "Memories").Cast<object>();
        return Read<string>(notes.Single(n => Read<string>(n, "Text").Contains(word)), "Id");
    }
    static void Share(object store, bool enabled)
    {
        store.GetType().GetProperty("ShareMemories").SetValue(store, enabled, null);
    }
    static void Seed(string dir)
    {
        var current = assembly;
        try {
            if (!string.IsNullOrEmpty(previousPath)) assembly = Assembly.Load(File.ReadAllBytes(previousPath));
            var s = Open(dir);
            Check(Read<bool>(s,"FirstRun") && !Read<bool>(s,"Online") && !Read<bool>(s,"ShareMemories"), "offline default");
            Call(s, "SetProfile", "小舟", "喜欢靛蓝色；爱吃山楂糕");
            Call(s, "SaveDiary", DateTime.Today, "茶园的日记标记");
            Ask(s, "记住，我喜欢桂花乌龙。");
            Ask(s, "记住，我喜欢听山谷回声。");
            Ask(s, "我家猫叫雪球。");
            for (int i = 0; i < 12; i++) Save(s, null, "喜欢收集第" + i + "套邮票", "喜好");
            Call(s, "Flush");
        } finally { assembly = current; }
    }
    const string Tea = "你记得我喜欢喝什么茶吗？";
    static void Offline(string dir)
    {
        Seed(dir);
        var s = Open(dir);
        var oldId = FindNote(s, "桂花乌龙");
        Check(Read<string>(s,"Nickname") == "小舟" && Read<IEnumerable>(s,"History").Cast<object>().Count() == 6,
            "old profile and chat");
        string answer = Ask(s, Tea);
        Check(answer.Contains("桂花乌龙") && !answer.Contains("邮票"), "older tea among recent unrelated preferences");
        Check(Ask(s, "我平时喜欢喝什么？").Contains("桂花乌龙"), "drink without literal verb");
        Save(s, null, "喜欢喝拿铁", "喜好");
        Check(Ask(s, "今晚喝什么茶？").Contains("桂花乌龙"), "tea recommendation despite newer coffee");
        Check(Ask(s, "你记得山谷回声吗？").Contains("山谷回声"), "free-form topic");
        Check(Ask(s, "我喜欢什么颜色？").Contains("靛蓝色"), "profile preference");
        Check(Ask(s, "我喜欢桂花乌龙吗？").Contains("桂花乌龙"), "specific item");
        Save(s, oldId, "喜欢碧螺春", "喜好");
        Check(Ask(s, "你还记得我喜欢什么吗？").Contains("碧螺春"), "general question after specific edit");
        Save(s, oldId, "喜欢桂花乌龙", "喜好");
        Check(!Ask(s, "我喜欢龙井吗？").Contains("乌龙"), "no adjacent substitute");
        Ask(s, "我们来聊聊茶吧。");
        Ask(s, "嗯嗯。");
        Check(Ask(s, "那我最喜欢哪一种？").Contains("桂花乌龙"), "short follow-up after acknowledgement");
        Save(s, oldId, "喜欢茉莉花茶", "喜好");
        Check(Ask(s, "那我喜欢哪种？").Contains("茉莉花茶"), "edit during follow-up");
        Check(Ask(s, Tea).Contains("茉莉花茶") && FindNote(s,"茉莉花茶") == oldId, "same record edited");
        s = Open(dir);
        Check(Ask(s, Tea).Contains("茉莉花茶"), "edit after restart");
        Call(s, "DeleteMemory", oldId);
        Check(!Read<IEnumerable>(s, "Memories").Cast<object>().Any(n => Read<string>(n,"Text").Contains("花茶")), "deleted from list");
        for (int i=0; i<2; i++) {
            if (i == 1) s = Open(dir);
            answer = Ask(s, Tea);
            Check(!answer.Contains("花茶") && !answer.Contains("乌龙") && !answer.Contains("邮票")
                && !answer.Contains("靛蓝"), "no fallback to unrelated or deleted answers");
        }
        Check(Ask(s, "我家猫叫什么？").Contains("雪球"), "unrelated note preserved");
        Check(Read<IEnumerable>(s,"History").Cast<object>().Any(l => Read<string>(l,"Text").Contains("桂花乌龙")),
            "original chat retained");
        Check(Read<IEnumerable>(s,"Diary").Cast<object>().Any(d => Read<string>(d,"Text").Contains("日记标记")),
            "original diary retained");
        Ask(s, "我喜欢喝红茶");
        Ask(s, "我喜欢的不是红茶，是绿茶");
        Check(Ask(s, "你还记得我喜欢什么吗？").Contains("绿茶"), "corrected topic");
        Ask(s, "我现在不喜欢绿茶了");
        Check(Ask(s, "我喜欢绿茶吗？").Contains("不喜欢绿茶"), "corrected polarity");
        Check(!Ask(s, "今晚喝什么茶？").Contains("绿茶"), "negative preference not recommended");
        Console.WriteLine("Local recall, topic changes, edit, delete and reopen OK");
    }

    // Accept one real HTTP request on an ephemeral loopback port. Answer only
    // with a fictional fact actually present in the model context.
    sealed class Model : IDisposable
    {
        readonly TcpListener server = new TcpListener(IPAddress.Loopback, 0);
        public string Endpoint;
        public string Body;
        public int Requests;
        public Model()
        {
            server.Start();
            Endpoint = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/v1";
        }
        public void Dispose() { server.Stop(); }
        public bool Pending { get { return server.Pending(); } }
        public void ChangeDuringRequest(object s, string id)
        {
            var incoming = server.AcceptTcpClientAsync();
            var pending = (Task<string>)Call(s, "ReplyAsync", Tea);
            Check(incoming.Wait(5000), "pending request did not start");
            using (var client = incoming.Result) {
                int before = Read<IEnumerable>(s, "History").Cast<object>().Count();
                Save(s, id, "喜欢茉莉花茶", "喜好");
                bool cancelled = false;
                try { pending.GetAwaiter().GetResult(); }
                catch (InvalidOperationException) { cancelled = true; }
                Check(cancelled && Read<IEnumerable>(s, "History").Cast<object>().Count() == before, "stale reply after edit");
            }
        }
        static void Write(Stream stream, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }
        public string Exchange(object s, string question, bool fail = false)
        {
            var pending = (Task<string>)Call(s, "ReplyAsync", question);
            Answer(null, fail);
            return pending.GetAwaiter().GetResult();
        }
        public void Answer(string answer, bool fail = false, bool disconnect = false, Action beforeReply = null)
        {
            var incoming = server.AcceptTcpClientAsync();
            Check(incoming.Wait(5000), "mock service did not receive a request");
            using (var client = incoming.Result)
            using (var stream = client.GetStream()) {
                stream.ReadTimeout = 5000;
                var header = new StringBuilder();
                int length = 0;
                while (true) {
                    int b = stream.ReadByte();
                    Check(b >= 0 && header.Length < 8192, "incomplete HTTP header");
                    if (b != '\n') { header.Append((char)b); continue; }
                    string line = header.ToString().Trim();
                    if (line.Length == 0) break;
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line.Split(':')[1]);
                    if (line.StartsWith("Expect:", StringComparison.OrdinalIgnoreCase)) Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
                    header.Clear();
                }
                Check(length > 0 && length < 512 * 1024, "request length");
                byte[] bytes = new BinaryReader(stream).ReadBytes(length);
                Check(bytes.Length == length, "truncated request");
                Body = Encoding.UTF8.GetString(bytes);
                Requests++;
                Check(!Body.Contains("日记标记") && !Body.Contains("邮票"), "diary or unrelated memory sent");
                if (beforeReply != null) beforeReply();
                if (disconnect) return;
                if (answer == null)
                    answer = Body.Contains("桂花乌龙") ? "桂花乌龙" : Body.Contains("茉莉花茶") ? "茉莉花茶" : "收到";
                string json = new JavaScriptSerializer().Serialize(new { choices = new[] { new { message = new { content = answer } } } });
                Write(stream, "HTTP/1.1 " + (fail ? "503 Unavailable" : "200 OK") + "\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: "
                    + Encoding.UTF8.GetByteCount(json) + "\r\n\r\n" + json);
            }
        }
    }
    static void Online(string dir)
    {
        Seed(dir);
        using (var model = new Model()) {
            object s = Open(dir);
            string id = FindNote(s,"桂花乌龙");
            Call(s,"Configure",true,"Local",model.Endpoint,"fiction","");
            model.Exchange(s, Tea);
            Check(!model.Body.Contains("桂花乌龙") && !model.Body.Contains("小舟") && !model.Body.Contains("靛蓝"),
                "no persistence without sharing");
            Share(s, true);
            model.Exchange(s, "你喜欢什么茶？");
            Check(!model.Body.Contains("桂花乌龙"), "pet question does not share user preferences");
            model.Exchange(s, "我喜欢梨吗？");
            Check(!model.Body.Contains("桂花乌龙") && !model.Body.Contains("靛蓝"), "no broad fallback for unknown item");
            model.Exchange(s, "我同事喜欢喝什么茶？");
            Check(!model.Body.Contains("桂花乌龙"), "other person");
            model.Exchange(s, "今天听了个关于相识的故事。");
            Check(!model.Body.Contains("days"), "duration was not requested");
            model.Exchange(s, "我们聊聊茶吧");
            Check(model.Body.Contains("桂花乌龙"), "introduce a topic");
            Check(model.Exchange(s, Tea).Contains("桂花乌龙") && !model.Body.Contains("小舟")
                && !model.Body.Contains("靛蓝") && !model.Body.Contains("雪球") && !model.Body.Contains("山谷回声"),
                "topic-only model context");
            Check(model.Exchange(s, "那我喜欢哪种？").Contains("桂花乌龙"), "online follow-up");
            model.Exchange(s, "我喜欢什么颜色？");
            Check(model.Body.Contains("靛蓝") && !model.Body.Contains("山楂糕") && !model.Body.Contains("桂花乌龙"),
                "profile clause isolation and no previous model echo");
            model.Exchange(s, "我叫什么？");
            Check(model.Body.Contains("小舟") && !model.Body.Contains("靛蓝"), "nickname when asked");
            model.Exchange(s, "我们认识多久了？");
            Check(model.Body.Contains("days") && !model.Body.Contains("小舟"), "days only when asked");
            model.Exchange(s, "今天聊聊别的吧。");
            Check(!model.Body.Contains("days") && !model.Body.Contains("小舟") && !model.Body.Contains("桂花乌龙"), "neutral topic");
            model.Exchange(s, Tea);
            model.ChangeDuringRequest(s, id);
            Check(model.Exchange(s, "那我喜欢哪种？").Contains("茉莉花茶") && !model.Body.Contains("乌龙"), "model edit on follow-up");
            s = Open(dir);
            Check(model.Exchange(s, Tea).Contains("茉莉花茶") && !model.Body.Contains("乌龙"), "model edit reopened");
            Share(s, false);
            model.Exchange(s, Tea);
            Check(!model.Body.Contains("茉莉花茶"), "revoked sharing clears session");
            Check(model.Exchange(s, Tea, true).Contains("茉莉花茶") && !model.Body.Contains("茉莉花茶"), "local fallback only");
            Share(s, true);
            model.Exchange(s, Tea);
            Call(s, "DeleteMemory", id);
            model.Exchange(s, Tea);
            Check(!model.Body.Contains("花茶") && !model.Body.Contains("乌龙"), "model delete");
            s = Open(dir);
            model.Exchange(s, Tea);
            Check(!model.Body.Contains("花茶") && !model.Body.Contains("乌龙"), "model delete reopened");
            model.Exchange(s, "我喜欢喝红茶");
            model.Exchange(s, "我喜欢的不是红茶，是绿茶");
            model.Exchange(s, Tea);
            Check(model.Body.Contains("绿茶") && !model.Body.Contains("红茶"), "no obsolete statement after chat correction");
            var forget = (Task<string>)Call(s, "ReplyAsync", "请忘掉绿茶");
            Check(forget.Wait(2000) && !model.Pending, "forget should not issue HTTP");
            model.Exchange(s, Tea);
            Check(!model.Body.Contains("绿茶") && !model.Body.Contains("红茶"), "local forget while online");
        }
        Console.WriteLine("Loopback requests, consent, relevance, fallback, edit and delete OK");
    }
    // Share a fictional local calendar between conversation and desktop.
    // Reopen the store, never move saved dates forward in the fixture.
    sealed class DayReplay
    {
        public readonly string folder;
        public DateTime Now = new DateTime(2027,12,31,19,10,0);
        public object Store, Desktop;
        public DayReplay(string root) {
            folder = Path.Combine(root,Guid.NewGuid().ToString("N"));
            Reopen();
            Check(Read<bool>(Store,"FirstRun") && !Read<bool>(Store,"Online"), "fresh event replay");
            Call(Store,"SetProfile","小舟","");
        }
        public void Reopen(int talk = 1) {
            Func<DateTime> clock = () => Now;
            Store = Make("ChatStore",folder,clock);
            var cfg = new System.Collections.Generic.Dictionary<string,string> {
                {"talk",talk.ToString()},{"Roam","0"},{"Remind","0"}
            };
            Desktop = Make("Life",cfg);
            Set(Desktop,"Clock",clock);
            Call(Store,"ConnectCare",Desktop);
            Call(Desktop,"Greet");
        }
        public string Send(string text) { return Ask(Store,text); }
        // Advance through the full companion interval after the launch greeting,
        // including in the cases where no care should be shown.
        public string Pause(double seconds = 3600, uint idle = 6, bool hidden = false) {
            Call(Desktop,"Tick",seconds,idle,hidden);
            return Read<string>(Desktop,"Bubble");
        }
        public string[] Notes(string category) {
            return Read<IEnumerable>(Store,"Memories").Cast<object>().Where(n => Read<string>(n,"Category") == category)
                .Select(n => Read<string>(n,"Text")).ToArray();
        }
    }
    static void Events(string root)
    {
        var d = new DayReplay(root);
        d.Send("我明天下午三点有一场面试。");
        d.Send("明天下午三点面试");
        d.Send("我明天15:00去面试");
        for (int i=0; i<12; i++) Save(d.Store,null,"喜欢收集第"+i+"套邮票","喜好");
        Check(d.Notes("安排").Length == 1 && d.Send("我明天有什么安排？").Contains("面试"), "remember date and deduplicate");
        Check(!d.Pause().Contains("面试"),"day before");
        d.Now = new DateTime(2028,1,1,9,0,0);
        d.Reopen();
        Check(d.Send("我今天要做什么？").Contains("面试") && !d.Send("我明天有什么安排？").Contains("面试"),"fixed day on reopen");
        Check(!d.Pause().Contains("面试"),"too early");
        d.Now = d.Now.Date.AddHours(15);
        Check(!d.Pause(6000,4,true).Contains("面试"),"hidden desktop");
        Set(d.Desktop,"Talking",true);
        Check(!d.Pause(6000).Contains("面试"),"chat on screen");
        Set(d.Desktop,"Talking",false);
        Check(!d.Pause(1,0).Contains("面试"),"typing");
        string line = d.Pause(8400);
        Check(line.Contains("面试"),"at first suitable pause");
        Console.WriteLine("New year, afternoon | " + line);
        Check(!d.Pause(3800).Contains("面试"),"no second desktop mention");
        d.Reopen();
        Check(!d.Send("下午好").Contains("面试") && !d.Pause().Contains("面试"),"mention persisted");
        d.Now = d.Now.AddDays(4);
        d.Reopen();
        Check(!d.Pause().Contains("面试") && !d.Send("我的安排是什么？").Contains("面试"),"retired event");

        d = new DayReplay(root);
        d.Send("明天要参加考试");
        string id = FindNote(d.Store,"考试");
        d.Send("考试改到后天了");
        Check(FindNote(d.Store,"考试") == id && !d.Send("明天有什么安排？").Contains("考试"), "reschedule, same editable note");
        d.Now = d.Now.AddDays(1);
        d.Reopen();
        Check(!d.Pause().Contains("考试") && d.Send("明天有什么安排？").Contains("考试"),"no obsolete date");
        Save(d.Store,id,"2028年2月29日上午九点半 考试","安排");
        d.Now = d.Now.AddDays(1);
        d.Reopen();
        Check(!d.Pause().Contains("考试"),"edited date persisted");
        d.Now = new DateTime(2028,2,29,9,29,0);
        d.Reopen();
        Check(!d.Pause().Contains("考试"),"before edited time");
        d.Now = d.Now.AddMinutes(1);
        Check(d.Send("早安").Contains("考试") && !d.Pause().Contains("考试"),"chat first, leap day once");
        d.Reopen();
        Check(!d.Pause().Contains("考试"),"chat mention persisted");

        d = new DayReplay(root);
        d.Send("明天我要参加答辩");
        d.Send("我明天要开会");
        d.Send("改到后天");
        Check(d.Send("明天有什么安排？").Contains("开会") && d.Send("明天有什么安排？").Contains("答辩"),"ambiguous correction");
        d.Now = d.Now.AddDays(1);
        d.Reopen();
        Call(d.Store,"DeleteMemory",FindNote(d.Store,"答辩"));
        d.Send("忘掉开会");
        Check(!d.Pause().Contains("答辩") && d.Notes("安排").Length == 0,"delete in both paths before due bubble");
        d.Reopen();
        Check(!d.Pause().Contains("开会") && !d.Send("今天有什么安排？").Contains("答辩"),"delete survives reopen");
        d.Send("我下周一要出差");
        d.Send("出差取消了");
        Check(d.Notes("安排").Length == 0,"cancel event");
        foreach (string s in new[]{"明天有考试吗？","我朋友明天考试","假如我明天开会","明天不开会","明天要出差，别记",
            "明天面试，密码是1234","我2028年2月30日要交稿","明天25:80出差","我明天不用开会","她说“明天去面试”",
            "她说，明天要考试","如果有时间，明天去面试","我明天是否要开会","明天面试几点","明天小猫要去体检"})
            d.Send(s);
        Check(d.Notes("安排").Length == 0,"no questions, third parties, invalid dates, secrets or opt-outs");
        d.Send("我周一要练琴");
        d.Send("练琴不是周一，是周二");
        Check(!d.Send("周一有什么安排？").Contains("练琴") && d.Send("周二有什么安排？").Contains("练琴"),
            "weekday correction, personal activity");
        // The lunch ritual used to pre-empt longer talk intervals. Vary the
        // elapsed time on either side of lunch without reading timer fields.
        for (int hour=9; hour<=12; hour++) {
            d = new DayReplay(root);
            d.Send("我明天要做展板");
            d.Pause(65);
            d.Now = d.Now.Date.AddDays(1).AddHours(hour);
            int mentions = 0;
            string previous = "";
            for (int i=0; i<7200; i++) {
                string current = d.Pause(1);
                if (current != previous && current.Contains("展板")) mentions++;
                previous = current;
                d.Now = d.Now.AddSeconds(1);
            }
            Check(mentions == 1, "continuous run from " + hour + "h; plan mentions " + mentions);
        }
        d.Send("明天有汇报");
        Call(d.Store,"Reset");
        d.Now = d.Now.AddDays(1);
        d.Reopen();
        Check(!d.Pause().Contains("汇报"),"reset clears future care");
        d = new DayReplay(root);
        d.Send("明天我上午九点要开会");
        d.Send("明天下午两点开会");
        d.Send("开会改到后天");
        Check(d.Notes("安排").Length == 2 && !d.Send("后天有什么安排？").Contains("开会"), "same title is ambiguous");
        d.Send("把明天上午九点的开会改到后天上午十点");
        Check(d.Send("后天有什么安排？").Contains("10:00") && d.Send("明天有什么安排？").Contains("14:00"),
            "specific reschedule does not move same-name appointment");
        d.Now = new DateTime(2028,1,1,10,0,0);
        d.Reopen();
        Check(!d.Pause().Contains("开会"),"original morning slot cancelled");
        d.Now = d.Now.Date.AddHours(22);
        d.Reopen();
        Check(!d.Pause().Contains("开会"),"no late night check-in");
        d.Now = d.Now.Date.AddDays(1).AddHours(8);
        d.Reopen();
        Check(!d.Pause().Contains("开会") && d.Send("昨天有什么安排？").Contains("14:00") &&
            !d.Send("今天有什么安排？").Contains("14:00"),"missed slot only recalled for its own date");
        d.Now = d.Now.AddHours(2);
        Check(d.Pause(6000).Contains("开会"),"new morning slot after unanswered morning greeting");
        Console.WriteLine("Calendar, dated recall, correction, deletion and single mention OK");
    }
    static bool RecallsFatigue(string line)
    {
        // A routine eye-rest suggestion can also contain “累”.
        return line.Contains("累") && line.Contains("昨天");
    }
    static void CareAndMood(string root)
    {
        var d = new DayReplay(root);
        d.Send("我喜欢喝桂花乌龙");
        d.Send("今天有点累");
        d.Now = new DateTime(2028,1,1,9,0,0);
        d.Reopen();
        Check(RecallsFatigue(d.Pause()), "recent fatigue");
        d.Reopen();
        Check(!d.Send("早安").Contains("累") && !RecallsFatigue(d.Pause()), "one concern between greetings and desktop");
        d.Now = d.Now.AddDays(4);
        d.Reopen();
        Check(!d.Send("早安").Contains("累") && !d.Send("你记住了什么？").Contains("累") &&
            !d.Send("我的心情怎么样？").Contains("累") && d.Send(Tea).Contains("桂花乌龙"),"mood fades; preference stays");
        d.Send("我今天好累");
        d.Now = d.Now.AddDays(5);
        d.Reopen();
        Check(!RecallsFatigue(d.Pause()) && !d.Send("早安").Contains("累") && d.Send(Tea).Contains("桂花乌龙"),
            "missed concern expires even if never shown");

        d = new DayReplay(root);
        d.Send("我今天特别疲惫。");
        d.Now = new DateTime(2028,1,1,9,0,0);
        d.Reopen();
        d.Send("现在已经好转了");
        Check(d.Send("我的心情怎么样？").Contains("好") && !RecallsFatigue(d.Pause()),"improvement before first pause");
        d.Reopen();
        Check(!d.Send("早安").Contains("累") && !RecallsFatigue(d.Pause()),"no renewed concern on restart");
        d.Send("今晚我好累");
        d.Send("我不累了");
        d.Now = d.Now.AddDays(1);
        d.Reopen();
        Check(!RecallsFatigue(d.Pause()),"latest mood wins at equal timestamps");
        d.Send("我昨天很累");
        Check(!d.Send("你好").Contains("昨天") && !d.Pause().Contains("昨天"), "no second question after retrospective");

        d = new DayReplay(root);
        d.Send("今天好累，明天我要汇报");
        d.Now = new DateTime(2028,1,1,9,0,0);
        d.Reopen(0);
        Check(d.Pause()=="" && d.Pause(4000)=="" && !d.Send("早上好").Contains("汇报") &&
            !d.Send("你好").Contains("累"),"explicit quiet, including greetings");
        d.Reopen();
        Call(d.Desktop,"Focus",20);
        Check(!d.Pause(65).Contains("汇报"),"focus");
        d.Reopen();
        Check(d.Pause().Contains("汇报"),"quiet and focus do not consume plan");
        Console.WriteLine("Quiet, focus, recovery, recent concern and durable preference OK");
    }
    static void LocalCareWithModel(string root)
    {
        var d = new DayReplay(root);
        using (var model = new Model()) {
            d.Send("明天上午要去复查");
            d.Send("明天晚上我要参加面试");
            Call(d.Store,"Configure",true,"Local",model.Endpoint,"fiction","");
            d.Now = new DateTime(2028,1,1,10,0,0);
            d.Reopen();
            Check(Read<bool>(d.Store,"Online") && d.Pause().Contains("复查") && !model.Pending,"care must stay local");
            model.Exchange(d.Store,"我今天有什么安排？");
            Check(!model.Body.Contains("复查"),"event without consent");
            Share(d.Store,true);
            model.Exchange(d.Store,"我今天有什么安排？");
            Check(model.Body.Contains("复查"),"relevant event with consent");
            model.Exchange(d.Store,Tea);
            Check(!model.Body.Contains("复查"),"unrelated request");
            model.Exchange(d.Store,"面试怎么准备？");
            Check(!model.Body.Contains("晚上") && !model.Body.Contains("复查"),"general advice is not a schedule request");
            model.Exchange(d.Store,"我朋友今天有什么安排？");
            Check(!model.Body.Contains("复查"),"other person's calendar");
            var changed = (Task<string>)Call(d.Store,"ReplyAsync","面试改到明天");
            Check(changed.Wait(2000) && !model.Pending,"edit locally when online");
            model.Exchange(d.Store,"我今天有什么安排？");
            Check(!model.Body.Contains("面试") && model.Body.Contains("复查"),"original day not shared after rescheduling");
            model.Exchange(d.Store,"我明天有什么安排？");
            Check(model.Body.Contains("面试") && !model.Body.Contains("复查"),"only rescheduled date shared");
            Call(d.Store,"DeleteMemory",FindNote(d.Store,"复查"));
            model.Exchange(d.Store,"我今天有什么安排？");
            Check(!model.Body.Contains("复查"),"deleted event");
            model.Exchange(d.Store,"我今天有点累");
            model.Exchange(d.Store,"现在我已经不累了");
            model.Exchange(d.Store,"我的心情怎么样？");
            Check(!model.Body.Contains("有点累") && model.Body.Contains("好些"), "newest self-report only");
            d.Now = d.Now.AddDays(3);
            model.Exchange(d.Store,"我的心情怎么样？");
            Check(!model.Body.Contains("好些") && !model.Body.Contains("有点累"), "old moods no longer sent");
        }
        Console.WriteLine("Connected chat, local care, date-based sharing and deletion OK");
    }
    static void Run()
    {
        string root = Path.Combine(Environment.CurrentDirectory, "fiction-" + Guid.NewGuid().ToString("N"));
        Offline(Path.Combine(root, "local"));
        Online(Path.Combine(root, "model"));
        Events(root);
        CareAndMood(root);
        LocalCareWithModel(root);
        Proactive(root);
    }
}
