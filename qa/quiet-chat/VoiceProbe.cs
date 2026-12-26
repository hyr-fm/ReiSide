using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Exercise the production HTTP and persistence paths. No credentials, saved
// settings or non-loopback services. Read the printed dialogue for tone.
internal static class VoiceProbe
{
    static readonly JavaScriptSerializer json = new JavaScriptSerializer();
    static readonly TcpListener service = new TcpListener(IPAddress.Loopback, 0);
    static string endpoint, prompt, request;
    static int checks, turns;
    const string Nick = "秋禾", Like = "松子酥", Note = "青岚号", Diary = "银叶书签";

    static void Check(bool ok, string name)
    {
        checks++;
        if (!ok) throw new InvalidOperationException(name);
    }
    static ChatStore Profile(double bond)
    {
        var store = new ChatStore(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N")));
        Check(!store.Online && !store.ShareMemories && !store.HasKey, "offline by default");
        store.SetProfile(Nick, Like);
        store.SaveMemory(null, Note);
        store.SaveDiary(DateTime.Today, Diary);
        store.Affection = bond;
        return store;
    }
    static void Write(Stream stream, string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }
    static void Serve(string answer)
    {
        var incoming = service.AcceptTcpClientAsync();
        Check(incoming.Wait(5000), "missing loopback request");
        using (var client = incoming.Result)
        using (var stream = client.GetStream()) {
            stream.ReadTimeout = stream.WriteTimeout = 5000;
            // Read one byte per character until the HTTP headers end, then
            // decode exactly Content-Length bytes as UTF-8.
            var wire = Encoding.GetEncoding(28591);
            var reader = new StreamReader(stream, wire, false);
            Check(reader.ReadLine().StartsWith("POST /v1/chat/completions "), "endpoint");
            int size = 0;
            string line;
            while (!string.IsNullOrEmpty(line = reader.ReadLine())) {
                string header = line.ToLowerInvariant();
                Check(!header.StartsWith("authorization:"), "unexpected credentials");
                if (header.StartsWith("content-length:")) size = int.Parse(line.Split(':')[1]);
                if (header.StartsWith("expect:")) Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
            }
            Check(size > 0 && size < 65536, "payload size");
            char[] body = new char[size];
            Check(reader.ReadBlock(body, 0, size) == size, "incomplete request");
            request = Encoding.UTF8.GetString(wire.GetBytes(body));
            string result = answer == null ? "" : json.Serialize(new {choices=new[]{new {message=new {content=answer}}}});
            byte[] bytes = Encoding.UTF8.GetBytes(result);
            Write(stream, "HTTP/1.1 " + (answer==null ? "503 Unavailable" : "200 OK") +
                "\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: " + bytes.Length + "\r\n\r\n");
            stream.Write(bytes, 0, bytes.Length);
        }
    }
    static string Send(ChatStore store, string input, string answer=null, bool rejected=false)
    {
        turns++;
        Task<string> pending = store.ReplyAsync(input);
        if (store.Online) {
            Serve(answer);
            var payload = (IDictionary)json.DeserializeObject(request);
            var messages = (IList)payload["messages"];
            prompt = (string)((IDictionary)messages[0])["content"];
            Check((string)payload["model"]==store.Model && messages.Count<=10, "model/context");
            Check((string)((IDictionary)messages[0])["role"]=="system" && prompt.Contains("《破》") &&
                prompt.Contains(store.Affection>=25 ? "已熟悉" : "初识"), "persona and bond");
            Check((string)((IDictionary)messages[messages.Count-1])["content"]==input, "current message");
            Check(!request.Contains(Diary), "diary");
            if (!store.ShareMemories) {
                foreach (string value in new[]{Nick, Like, Note, "nickname", "preferences", "days", "notes", "秋水", "旧灯塔"})
                    Check(!request.Contains(value), "unshared profile or local history: "+value);
            }
        }
        string reply = pending.GetAwaiter().GetResult();
        Check(reply.Length>0 && store.History.Last().Text==reply, "visible history");
        if (store.Online) {
            bool success = answer!=null && !rejected;
            Check(store.LastStatus.Contains(success ? "已连接" : "离线模式"), "unexpected route: "+store.LastStatus);
            if (success) {
                string visible=answer.TrimEnd('。').Replace("。","，");
                Check(reply.Contains(visible) || reply.Replace("，"+Nick,"").Contains(visible), "lost model content "+reply+" | "+visible);
            }
        }
        return reply;
    }
    static void Compare(double bond)
    {
        var local=Profile(bond);
        var model=Profile(bond);
        var other=Profile(bond);
        var fail=Profile(bond);
        model.Configure(true,"Local",endpoint,"sample-a","");
        other.Configure(true,"Custom",endpoint,"sample-b","");
        fail.Configure(true,"Custom",endpoint,"sample-b","");
        bool familiar=bond>=25;
        string[,] scenes = {
            {"我回来了","欢迎回来。","你回来了。一起坐一会儿吧。","嗯。回来了啊。","回来啦。我也想和你坐一会儿。"},
            {"今天好累","歇一会儿吧。","我想陪你歇一会儿。","辛苦了。","我在这里。先靠一会儿吧。"},
            {"你觉得呢？","我觉得可以歇一会儿。","我不希望你硬撑着。","休息一下吧。","我希望你先休息。"},
            {"只想说说，听就好","嗯。我听着。","我听着。不用急。","你说。","嗯。我在听。"},
            {"我暂时不想说话","好。","嗯。","嗯。","好。我在。"},
            {"你觉得我今晚要不要熬夜？","先休息比较好。","我希望你早点睡。","我不赞成。","我不想你熬夜。"},
            {"你会担心我吗？","会。","嗯。会担心。","有一点。","会。我想让你知道。"},
            {"今天很开心","真好。","听你这么说，我也很高兴。","嗯。很好。","我也觉得高兴。"},
            {"晚安","晚安。","晚安。明天见。","明天见。","晚安。睡个好觉。"}
        };
        Console.WriteLine("\n## {0}\n",familiar ? "熟悉后" : "初识");
        Console.WriteLine("| 输入 | 本机 | 模拟 A | 模拟 B | 503 回退 |\n| --- | --- | --- | --- | --- |");
        for (int i=0; i<scenes.GetLength(0); i++) {
            string input=scenes[i,0];
            string[] replies={Send(local,input),Send(model,input,scenes[i,familiar ? 2 : 1]),
                Send(other,input,scenes[i,familiar ? 4 : 3]),Send(fail,input)};
            Console.WriteLine("| {0} | {1} |",input,string.Join(" | ",replies));
            foreach (string reply in replies) {
                Check(reply.Contains(Nick)==(familiar && (i==0 || input=="晚安")), "address pacing");
                Check(!reply.Contains(Nick+"，嗯"), "pause before name");
                Check(reply.Length<=(familiar ? 32 : 16) && !reply.Contains("模型") && !reply.Contains("！"), "restraint");
                if (input.Contains("听就好") || input.Contains("不想说话")) Check(!reply.Contains("？"), "no probing");
                if (input=="你会担心我吗？") Check(!reply.Contains("紧张") && !reply.Contains("练一遍"),"concern is a question");
            }
        }
    }
    static void Switching()
    {
        var store=Profile(24.5);
        Send(store,"旧灯塔");
        store.Configure(true,"Local",endpoint,"first","");
        Check(!Send(store,"早安","早。").Contains(Nick),"early");
        var settings = new Dictionary<string,string>{{"Affection","24.5"}};
        var life = new Life(settings);
        life.Reply("早。");
        life.Save(settings);
        store.Affection = new Life(settings).Affection;
        Check(Send(store,"你好","嗯。我在。").Contains(Nick),"familiar locally");
        string role=prompt;
        Send(store,"谢谢","嗯。不用谢。");
        Check(request.Contains("嗯。我在。"),"keep original online reply");
        store.Configure(true,"Local",endpoint,"second","");
        Send(store,"我想你了","我也想见你。");
        Check(prompt==role && !request.Contains("不用谢") && store.Affection==25 && store.Nickname==Nick,"switch");
        store.ShareMemories=true;
        Send(store,"在吗","在。");
        Check(!prompt.Contains(Nick) && !prompt.Contains(Like) && !prompt.Contains(Note),"unrelated greeting");
        Send(store,"你记得我的名字吗？","我记得。");
        Check(prompt.Contains(Nick) && !prompt.Contains(Like) && !prompt.Contains(Note),"name only");
        Send(store,"聊聊青岚号","好。");
        Check(prompt.Contains(Note) && !prompt.Contains(Nick) && !prompt.Contains(Like),"related note only");
        store.ShareMemories=false;
        Send(store,"我喜欢雨天","我也喜欢听雨。");
        Check(!request.Contains("在吗"),"revoke clears session");
        store.ShareMemories=true;
        store.Configure(true,"Custom",endpoint,"third","");
        Check(!store.ShareMemories && store.Memories.Any(m=>m.Text==Note),"service change");
        store.SetProfile("秋水",Like);
        Check(Send(store,"晚上好","晚上好。").StartsWith("秋水，"),"updated local name");
        Send(store,"谢谢你","不用谢。");
        store.SetProfile("",Like);
        Check(!Send(store,"晚安","晚安。").Contains("秋水"),"removed name");
        store.Configure(false,"Custom",endpoint,"third","");
        Check(store.Affection==25 && !store.Online,"back to local");
        store.Reset();
        Check(store.Affection==0 && store.Nickname=="" && !store.Online,"explicit reset");
    }
    static void Mismatches()
    {
        var store=Profile(45);
        store.Configure(true,"Custom",endpoint,"chatty","");
        string greeting=Send(store,"你好","您好，很高兴为您服务！",true);
        Check(greeting.Contains(Nick) && !greeting.Contains("服务"),"service tone");
        Check(!Send(store,"我暂时不想说话","好呀！要聊点什么吗？",true).Contains("？"),"quiet");
        Check(!Send(store,"我好累","亲爱的，你太棒啦！！！",true).Contains("！"),"overheated");
        Send(store,"晚上好",null);
        Send(store,"在吗","嗯。我在。");
        Check(((IList)((IDictionary)json.DeserializeObject(request))["messages"]).Count==2, "no fallbacks replayed");
        Send(store,"把「很高兴为您服务」翻译成英文","很高兴为您服务可以译作 Happy to help.");
        Send(store,"我今天很开心，小说终于看完了","喜欢里面的主人公吗？");
    }
    static void Main()
    {
        Console.OutputEncoding=Encoding.UTF8;
        Console.WriteLine("# 角色语气对照\n\n测试使用虚构称呼“秋禾”。两种模型由本机模拟，回复为预设样本，最后一列模拟服务不可用。");
        Console.WriteLine("请对照同一行的语气，留意称呼、倾听和表达不同意见的分寸。");
        service.Start();
        try {
            endpoint="http://127.0.0.1:"+((IPEndPoint)service.LocalEndpoint).Port+"/v1";
            Compare(0);
            Compare(45);
            Switching();
            Mismatches();
            Console.WriteLine("\n通过 {0} 轮对话，共 {1} 项检查。",turns,checks);
        } catch(Exception error) {
            Console.Error.WriteLine(error.GetType().Name+" | "+error.Message);
            Environment.ExitCode=1;
        } finally { service.Stop(); }
    }
}
