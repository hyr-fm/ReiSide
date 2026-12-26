using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Part of Memory. Exercise the same clock, actual files and loopback service
// through desktop ticks, without invoking the scheduler's internal methods.
internal static partial class Probe
{
    const string ModelLine = "今天也会有微风";
    static void Connect(DayReplay d, Model model)
    {
        Call(d.Store, "Configure", true, "Local", model.Endpoint, "fiction", "");
    }
    static void Allow(DayReplay d, int limit)
    {
        Call(d.Store, "ConfigureProactive", true, limit);
    }
    static int Used(DayReplay d) { return Read<int>(d.Store, "UsedToday"); }
    static string WaitForBubble(DayReplay d, int timeout = 5000)
    {
        var timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < timeout) {
            string line = d.Pause(.01);
            if (line.Length > 0) return line;
            Thread.Sleep(10);
        }
        throw new Exception("missing care bubble");
    }
    static void CheckContext(Model model)
    {
        var payload = (IDictionary)new JavaScriptSerializer().DeserializeObject(model.Body);
        var messages = (IList)payload["messages"];
        Check(messages.Count == 2 && (string)((IDictionary)messages[0])["role"] == "system" &&
            (string)((IDictionary)messages[1])["role"] == "user", "unexpected care context");
        foreach (string marker in new[]{"小舟","纸风车","山谷回声","日记标记","邮票","毕业典礼","桂花乌龙"})
            Check(!model.Body.Contains(marker), "private or unrelated data in proactive request: " + marker);
    }
    static void Proactive(string root)
    {
        using (var model = new Model()) {
            var d = new DayReplay(root);
            Check(!Read<bool>(d.Store,"ProactiveEnabled") && Used(d)==0, "default local care");
            d.Send("明天上午九点有一场面试");
            d.Send("我明天上午十点要参加考试");
            d.Send("明天下午三点开会");
            d.Send("后天我要参加答辩");
            d.Send("我喜欢桂花乌龙");
            Save(d.Store,null,"喜欢邮票","喜好");
            Save(d.Store,null,"明天晚上毕业典礼","安排");
            Call(d.Store,"SaveDiary",d.Now,"日记标记");
            Connect(d,model);
            Allow(d,2);
            d.Now = new DateTime(2028,1,1,8,50,0);
            d.Reopen();
            Check(Read<bool>(d.Store,"ProactiveEnabled") && Read<int>(d.Store,"DailyLimit")==2 &&
                !Read<bool>(d.Store,"ShareMemories"), "independent consent on reopen");
            d.Pause();
            Check(!model.Pending && Used(d)==0, "not due");
            d.Now = d.Now.Date.AddHours(9);
            d.Reopen(0);
            Check(d.Pause()=="" && !model.Pending && Used(d)==0, "quiet before due event");
            d.Reopen();
            Call(d.Desktop,"Focus",20);
            d.Pause(600);
            Check(!model.Pending && Used(d)==0, "focus blocks proactive calls");
            d.Reopen();
            d.Pause(4000,5,true);
            var panel = Make("ChatWindow",d.Store,null);
            Call(panel,"Navigate","chat");
            Set(d.Desktop,"Talking",true);
            d.Pause(4000);
            Call(panel,"ShutdownPanel");
            Set(d.Desktop,"Talking",false);
            Check(!model.Pending && Used(d)==0, "hidden desktop or merely opening chat");
            model.Exchange(d.Store,"今天聊纸风车吧");
            Check(model.Requests==1 && Used(d)==0, "normal chat has no proactive charge");
            int history = Read<IList>(d.Store,"History").Count;
            Check(d.Pause()=="" && Used(d)==1, "one durable reservation; no early local bubble");
            model.Answer(ModelLine+"。", beforeReply:delegate {
                for (int i=0;i<40;i++) Check(d.Pause(.1)=="", "duplicate while awaiting model");
            });
            CheckContext(model);
            Check(!model.Body.Contains("面试") && !model.Body.Contains("考试") && !model.Body.Contains("开会"),
                "unshared event details");
            Check(WaitForBubble(d)==ModelLine && !model.Pending && model.Requests==2, "one generated bubble");
            Check(Read<IList>(d.Store,"History").Count==history, "proactive output leaked into chat");
            model.Exchange(d.Store,"再聊聊吧");
            Check(!model.Body.Contains(ModelLine) && Used(d)==1, "no proactive line replayed into normal chat");

            d.Reopen();
            Check(Used(d)==1 && !d.Pause().Contains("面试") && !model.Pending, "no replay after restart");
            Share(d.Store,true);
            d.Now = d.Now.Date.AddHours(10);
            d.Reopen();
            model.Exchange(d.Store,"山谷回声");
            Check(d.Pause()=="" && Used(d)==2, "second due event");
            model.Answer(ModelLine+"。");
            CheckContext(model);
            Check(model.Body.Contains("考试") && !model.Body.Contains("面试") && !model.Body.Contains("开会") &&
                WaitForBubble(d)==ModelLine, "only current event shared");
            Call(d.Store,"ConfigureProactive",false,2);
            Allow(d,2);
            d.Now = d.Now.Date.AddHours(15);
            d.Reopen();
            Check(Used(d)==2 && d.Pause().Contains("开会") && !model.Pending, "limit survives toggles and restart");
            model.Exchange(d.Store,"下午好");
            Check(model.Requests==6 && Used(d)==2, "ordinary chat still works at limit");
            d.Now = d.Now.Date.AddDays(1).AddHours(10);
            Check(Used(d)==0 && d.Pause(6000)=="" && Used(d)==1, "live date rollover");
            model.Answer(ModelLine+"。");
            CheckContext(model);
            Check(model.Body.Contains("答辩") && WaitForBubble(d)==ModelLine &&
                model.Requests==7 && !model.Pending, "next day one new call");
            Console.WriteLine("Proactive | 4 manual + 3 due, quiet/focus/hidden/open chat/early/limit 0, context and rollover OK");
        }
        if (!string.IsNullOrEmpty(previousPath)) UpgradeConsent(root);
        CarePermissions(root);
        InterruptedCare(root);
        FailedCare(root);
    }

    static void UpgradeConsent(string root)
    {
        using (var model = new Model()) {
            string dir = Path.Combine(root, "legacy-online");
            var current = assembly;
            try {
                assembly = System.Reflection.Assembly.Load(File.ReadAllBytes(previousPath));
                var old = Open(dir);
                Call(old,"SetProfile","小舟","");
                Call(old,"Configure",true,"Local",model.Endpoint,"fiction","");
                Share(old,true);
            } finally { assembly = current; }
            var s = Open(dir);
            Check(Read<bool>(s,"Online") && Read<bool>(s,"ShareMemories") && !Read<bool>(s,"ProactiveEnabled") &&
                Read<int>(s,"DailyLimit")==3 && Read<int>(s,"UsedToday")==0 && !model.Pending, "upgrade consent");
            Console.WriteLine("Legacy | online chat and sharing retained, proactive stays off");
        }
    }

    static DayReplay Due(string root, Model model)
    {
        var d = new DayReplay(root);
        d.Send("明天上午要参加面试");
        Connect(d,model);
        Allow(d,1);
        d.Now = new DateTime(2028,1,1,10,0,0);
        d.Reopen();
        return d;
    }
    static void CarePermissions(string root)
    {
        using (var model = new Model()) {
            var d = Due(root,model);
            Share(d.Store,true);
            Call(d.Store,"ConfigureProactive",false,1);
            Check(d.Pause().Contains("面试") && Used(d)==0, "sharing alone cannot start a request");
            d = Due(root,model);
            Allow(d,0);
            d.Reopen();
            Check(d.Pause().Contains("面试") && Used(d)==0, "zero allowance");
            d = Due(root,model);
            Call(d.Store,"Configure",false,"Local",model.Endpoint,"fiction","");
            Connect(d,model);
            Check(!Read<bool>(d.Store,"ProactiveEnabled") && d.Pause().Contains("面试"), "reconnect requires consent");
            d = Due(root,model);
            Share(d.Store,true);
            Call(d.Store,"Configure",true,"Local",model.Endpoint+"/other","fiction","");
            Check(!Read<bool>(d.Store,"ShareMemories") && !Read<bool>(d.Store,"ProactiveEnabled") &&
                d.Pause().Contains("面试"), "no consent carried into a new destination");
            d = Due(root,model);
            Call(d.Store,"Configure",true,"Local",model.Endpoint,"alternate","");
            Check(!Read<bool>(d.Store,"ProactiveEnabled") && d.Pause().Contains("面试"), "new model needs consent");
            d = new DayReplay(root);
            d.Send("今天有点累");
            Connect(d,model);
            Allow(d,1);
            d.Now = new DateTime(2028,1,1,9,0,0);
            d.Reopen();
            Check(RecallsFatigue(d.Pause()) && Used(d)==0, "mood remains local");
            d = Due(root,model);
            using (File.Open(Path.Combine(d.folder,"chat.json.tmp"),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                Check(d.Pause().Contains("面试") && Used(d)==0, "no network without durable reservation");
            d = Due(root,model);
            using (File.Open(Path.Combine(d.folder,"chat.bak.tmp"),FileMode.CreateNew,FileAccess.Write,FileShare.None))
                Check(d.Pause().Contains("面试"), "mirror failure must also stay local");
            d.Reopen();
            Check(Used(d)==0 && !d.Pause().Contains("面试"), "phantom charge after mirror failure");
            Check(!model.Pending && model.Requests==0,"unexpected request for local-only care");
            Console.WriteLine("Proactive | revoked, sharing only, zero, changed service, mood and write failure: 0 requests");
        }
    }
    static void InterruptedCare(string root)
    {
        using (var model = new Model()) {
            foreach (string change in new[]{"sharing","proactive","focus","date","quiet","chat","edit"}) {
                var d = Due(root,model);
                Share(d.Store,true);
                Check(d.Pause()=="","waiting for " + change);
                model.Answer(ModelLine+"。");
                switch (change) {
                    case "sharing": Share(d.Store,false); break;
                    case "proactive": Call(d.Store,"ConfigureProactive",false,1); break;
                    case "focus": Call(d.Desktop,"Focus",20); break;
                    case "date": d.Now=d.Now.AddDays(1); break;
                    case "quiet": Call(d.Desktop,"Quiet",true); break;
                    case "chat": Set(d.Desktop,"Talking",true); break;
                    case "edit": Save(d.Store,FindNote(d.Store,"面试"),"明天下午面试","安排"); break;
                }
                Check(d.Pause(10)=="" && d.Pause(10)=="", "late answer after " + change);
                d.Reopen();
                Allow(d,2);
                Check(!d.Pause().Contains("面试") && !model.Pending, "duplicate after " + change);
                Check(Used(d)==(change=="date"?0:1), "attempt accounting after " + change);
            }
            Check(model.Requests==7,"interrupt count");
            Console.WriteLine("Proactive | revoked sharing, opt-out, focus, date change, quiet and chat discard pending replies");
        }
    }
    static void FailedCare(string root)
    {
        using (var model = new Model()) {
            foreach (bool disconnect in new[]{false,true}) {
                var d = Due(root,model);
                Check(d.Pause()=="", "no local preview");
                model.Answer("不可见",fail:true,disconnect:disconnect);
                string fallback = WaitForBubble(d);
                Check(fallback.Contains("面试") && Used(d)==1, "one local fallback");
                bool gone = false;
                for (int i=0;i<90;i++) {
                    string line = d.Pause(1);
                    if (line=="") gone = true;
                    else Check(!gone && line==fallback, "repeated fallback");
                }
                d.Reopen();
                Allow(d,2);
                Check(gone && Used(d)==1 && !d.Pause().Contains("面试") && !model.Pending, "failure retried on reopen");
            }
            var slow = Due(root,model);
            Check(slow.Pause()=="","no early answer to slow model");
            model.Answer(null, disconnect:true, beforeReply:delegate {
                Check(WaitForBubble(slow,13000).Contains("面试"), "timeout fallback");
            });
            Check(Used(slow)==1 && slow.Pause(20)=="" && !model.Pending, "timeout retried");
            var pending = Due(root,model);
            Check(pending.Pause()=="", "start care");
            model.Answer(ModelLine+"。", disconnect:true, beforeReply:delegate {
                string quiet = "先别打扰我";
                var ack = (Task<string>)Call(pending.Store,"ReplyAsync",quiet);
                Check(ack.Wait(1000) && ack.Result.Length>0, "mode change must not wait for model");
                Call(pending.Desktop,"ReactToMessage",quiet);
            });
            Check(pending.Pause(10)=="" && pending.Pause()=="" && !model.Pending, "late care after quiet");
            pending = Due(root,model);
            Check(pending.Pause()=="", "start before delete");
            model.Answer(ModelLine+"。");
            Call(pending.Store,"DeleteMemory",FindNote(pending.Store,"面试"));
            Check(pending.Pause(10)=="" && !model.Pending && model.Requests==5, "stale bubble after delete");
            // A UI-thread video or lock notification can arrive just after an
            // answer, even with no desktop tick between the two transitions.
            foreach(string reason in new[]{"lock","watch"}){
                pending = Due(root,model);
                Check(pending.Pause()=="" && Read<bool>(pending.Store,"CarePending"), "start before "+reason);
                model.Answer(ModelLine+"。");
                if(reason=="lock"){
                    Call(pending.Desktop,"SetSession",true,null,10.0);
                    Call(pending.Desktop,"SetSession",false,null,11.0);
                }else{
                    var signal=assembly.GetType("VideoSignal");
                    Call(pending.Desktop,"ObserveVideo",Enum.Parse(signal,"Playing"),10.0);
                    Call(pending.Desktop,"ObserveVideo",Enum.Parse(signal,"Ended"),11.0);
                }
                Check(!Read<bool>(pending.Store,"CarePending") && !pending.Pause(60).Contains(ModelLine)
                    && Used(pending)==1 && !model.Pending, "late care after "+reason);
            }
            Check(model.Requests==7, "unexpected proactive retry");
            Console.WriteLine("Proactive | HTTP 503, disconnect and timeout each fall back once, no retries or late bubbles");
        }
    }
}
