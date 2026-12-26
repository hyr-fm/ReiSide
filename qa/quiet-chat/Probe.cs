using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
internal class Probe
{
    static int checks;
    static ChatStore s;
    static string dir;
    static void Check(bool ok, string detail) {
        checks++;
        if(!ok) { Console.WriteLine("Failed " + detail); Environment.Exit(1); }
    }
    static string Send(string q) {
        string answer = s.ReplyAsync(q).GetAwaiter().GetResult();
        Console.WriteLine(q+" → "+answer);
        Check(answer.Length>0 && !answer.Contains("AI") && !answer.Contains("模型"),q);
        return answer;
    }
    static void Main() {
        Console.OutputEncoding=Encoding.UTF8;
        if(Environment.GetEnvironmentVariable("REI_TEST_TRACE")=="1"){
            var shown=new HashSet<string>();
            AppDomain.CurrentDomain.FirstChanceException+=(sender,args)=>{
                if(shown.Add(args.Exception.Message))Console.WriteLine("QA: "+args.Exception);
            };
        }
        dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"mock-"+Guid.NewGuid().ToString("N"));
        s=new ChatStore(dir);
        Check(!s.Online && s.FirstRun,"offline");
        foreach (string q in new[]{"来这边坐坐","换个地方","先别走","停下来","陪我工作","散步一会儿","回到出发点","放下帽子","戴上帽子","丽，来这边坐坐吧","请你把帽子放下来","你能不能陪我工作？","一起散散步吧","别动","换个位置"}) {
            string line=Send(q);
            if(q=="换个地方"||q=="换个位置"||q=="回到出发点"||q.Contains("步"))
                Check(line.Contains("拖"),"manual placement guidance for "+q);
            Check(line.Length<23 && !line.Contains("？") && !line.Contains("已经") && !line.Contains("怎么") && !line.Contains("还有呢"),q);
        }
        Check(s.Memories.Count==0,"actions");
        foreach(string q in new[]{"不要结束专注","我不想结束专注","别提前取消专注","丽，先别停止这次专注"}) {
            string a=Send(q);
            Check(a.Contains("不打断")||a.Contains("安静地陪")||a.Contains("继续做"),q);
        }
        foreach(string q in new[]{"牵牵手","给我画只猫","歪歪头","换个地方走走","坐下来吧","一起专注25分钟","结束专注","一起专注二十五分钟","和我一起专注半小时","提前结束专注"}) {
            string a=Send(q);
            Check(a.Length<25 && !a.Contains("怎么") && !a.Contains("已经") && !a.Contains("还有呢") &&
                !a.Contains("后来呢") && !a.Contains("不确定") && !a.Contains("哪一部分") && !a.Contains("画好啦"),q);
        }
        foreach (string q in new[]{"我朋友很累","他很开心","如果我喜欢咖啡","你知道我叫什么吗","我喜欢你","我叫外卖","我叫你来这边坐坐","我想逗我开心","我喜欢茶吗","我很累，不要记","忘掉所有记忆","我的密码是abc","我同事明天要考试","不要把这个记下来，我喜欢红茶","我家猫跑了"}) Send(q);
        Check(s.Nickname=="" && s.Memories.Count==0,"minimal capture");
        Send("我叫早春，我喜欢喝咖啡");
        Check(s.Nickname=="早春" && s.Memories.Count==1,"name");
        Send("我现在不喜欢咖啡了");
        Check(s.Memories.Count==1 && s.Memories.Single().Text=="不喜欢咖啡","change preference");
        Send("不对，我现在喜欢喝咖啡");
        Check(s.Memories.Count==1 && s.Memories.Single().Text=="喜欢喝咖啡","restore preference");
        Send("我喜欢的不是咖啡，是红茶");
        Check(s.Memories.Count==1 && s.Memories.Single().Text=="喜欢红茶","correct preference");
        Send("我喜欢绿茶");
        Send("改叫我小白吧");
        Check(s.Nickname=="小白" && Send("你还记得我喜欢什么吗").Contains("红茶"),"correct name");
        Send("别忘掉红茶");
        Send("你忘记我喜欢红茶了吗？");
        Send("忘掉茶");
        Check(s.Memories.Count==2,"ambiguous");
        Send("请忘掉我喜欢红茶这件事");
        Check(s.Memories.Count==1 && Send("我喜欢什么").Contains("绿茶"),"forget one");
        Send("忘掉我的昵称");
        Check(s.Nickname=="","forget name");
        s.Flush();
        Console.WriteLine(dir+" "+s.LastStatus);
        Check(File.Exists(Path.Combine(dir,"chat.json")) && File.Exists(Path.Combine(dir,"chat.bak")),"primary & backup");
        s=new ChatStore(dir);
        Check(s.Nickname=="" && s.Memories.Count==1 && s.Memories[0].Text=="喜欢绿茶","reopen");
        Check(ChatStore.Mood("我不太开心")=="难过" && ChatStore.Mood("我很累")=="累" && ChatStore.Mood("我不累了")=="好些了","prior moods");
        Check(ChatStore.Mood("很开心，但是现在很难过")=="难过","current mood");
        Check(ChatStore.Mood("今天压力很大，不过现在好多了")=="好些了","recovery");
        Send("我今天好累");
        Check(!Send("还是有点累").Contains("？"),"repeated");
        Check(!Send("没好转").Contains("？"),"no progress");
        Check(!Send("不想听建议，听我说就好").Contains("？"),"listen");
        Send("我心里很难过");
        Check(!Send("不知道怎么说").Contains("？"),"unsure");
        Check(!Send("你已经问过了").Contains("？"),"stop prompting");
        Send("昨天我很累");
        Check(s.YesterdayMood=="累","yesterday");
        Send("早安");
        Check(!Send("早安").Contains("昨天你说有点"),"yesterday once only");
        Check(s.History.Count>80,"history");
        s.Reset();
        Send("我叫小白，喜欢热可可");
        Check(s.Nickname=="小白" && s.Memories.Single().Text=="喜欢热可可","joint facts");
        Send("我的名字不是小白，是小青");
        Send("我喜欢的是柠檬水，不是热可可");
        Check(s.Nickname=="小青" && s.Memories.Single().Text=="喜欢柠檬水","reversed correction");
        s.Reset();
        s.SetProfile("小青","喜欢雨声");
        Check(Send("我是谁？").Contains("小青"),"nickname");
        Send("记住，我喜欢热可可");
        Check(Send("你记得我喜欢什么吗？").Contains("热可可"),"likes");
        Send("我昨天很累了");
        Check(s.YesterdayMood=="累","past mood");
        foreach(string q in new[]{"陪我工作","早安","你好","摸摸头","想牵手","给你一个饭团","我想静静","你能画只猫吗","想和你喝水","晚安"}) Send(q);
        s=new ChatStore(dir);
        Check(s.History.Count==28 && s.Diary.Count==1 && s.Memories.Count>=2,"persistence");
        s.ClearHistory();s.DeleteDiary(DateTime.Today);s.Record("walk");
        s=new ChatStore(dir);
        Check(s.History.Count==0 && s.Diary.Count==0 && s.Memories.Count>=2,"local deletion");
        s.Reset();
        Check(s.Memories.Count==0 && s.History.Count==0 && s.Diary.Count==0,"reset");
        Console.WriteLine("Passed " + checks + " assertions.");
    }
}
