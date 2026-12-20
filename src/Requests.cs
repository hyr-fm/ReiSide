using System;
using System.Text.RegularExpressions;

internal sealed partial class Life
{
    public Action<string> DeskRequest=delegate{};
    public double FocusLeft{get;private set;}
    public bool Focusing{get{return FocusLeft>0;}}
    bool focusDue;
    public void Focus(int minutes){
        away=Napping=focusDue=false;Reconnect();
        FocusLeft=60*Math.Min(120,Math.Max(0,minutes));
        usual=Focusing?"read":"desk";
        postureLeft=180;ResetStroll();Play(usual,2.5);
        Say(Focusing?"嗯，我在旁边看书。"+minutes+" 分钟后见。":"……辛苦了。休息一会儿吧。");
    }
    void FinishFocus(){
        focusDue=false;usual="desk";postureLeft=180;ResetStroll();ResetTalk();
        restElapsed=waterElapsed=0;checkLeft=120;
        Play("offer",8);Say("时间到了。喝点水，歇一会儿吧。");
    }
    static int Duration(string s){
        var m=Regex.Match(s.Normalize(System.Text.NormalizationForm.FormKC),@"(\d+|[零一二两三四五六七八九十百半]+)\s*(小时|分钟|分)");
        if(!m.Success)return 25;
        string v=m.Groups[1].Value.Replace("两","二");
        bool hour=m.Groups[2].Value=="小时";
        if(v=="半")return hour?30:0;
        int n;
        if(!int.TryParse(v,out n)){
            int hundreds=0;
            if(v.StartsWith("一百")){hundreds=100;v=v.Substring(2).TrimStart('零');}
            const string numbers="零一二三四五六七八九";
            int t=v.IndexOf('十');
            if(t<0)n=v.Length==0?0:v.Length==1?numbers.IndexOf(v[0]):-1;
            else{
                if(t>1||v.Length>t+2)return 0;
                int tens=t==0?1:numbers.IndexOf(v[0]);
                int ones=t+1==v.Length?0:numbers.IndexOf(v[t+1]);
                if(tens<1||ones<0)return 0;
                n=tens*10+ones;
            }
            if(n<0)return 0;
            n+=hundreds;
        }
        return n>120?0:hour?n*60:n;
    }
    // Match the complete request. A quoted command, past event or negative
    // sentence cannot fall through to a second keyword-based gesture handler.
    static bool RequestIs(string s,string pattern){
        return Regex.IsMatch(s,@"\A(?:"+pattern+@")\z");
    }
    void RequestedAction(string message){
        string s;
        try{s=message.Normalize(System.Text.NormalizationForm.FormKC);}
        catch(ArgumentException){return;}
        s=Regex.Replace(s,@"[\s,、]+","").TrimEnd('。','.','?','!','~','…');
        if(s.Length==0||s.Length>42)return;
        s=Regex.Replace(s,@"^(?:凌波丽|绫波丽|小丽|丽丽|丽)(?:啊|呀)?","");
        s=Regex.Replace(s,@"(?:凌波丽|绫波丽|小丽|丽丽|丽)$","");
        s=Regex.Replace(s,@"^(?:麻烦你|拜托你|请你|麻烦|请|要不|我们|咱们)?(?:你能不能|你可不可以|你可以|你能|可不可以|能不能|可以|能否|能)?","");
        s=Regex.Replace(s,@"(?:可以吗|行不行|好不好|好吗|行吗|好么|吧|呀|啦|嘛|吗|哦|啊|哟|呗)$","");
        if(s.Length==0)return;
        if(RequestIs(s,@"(?:提前|现在|先)?(?:结束|取消|退出|停止)(?:这次|本次)?专注(?:模式|计时)?")){
            if(Focusing)Focus(0);
            return;
        }
        if(RequestIs(s,@"(?:先|暂时|现在)?(?:(?:别|不要)(?:再)?(?:走开?|走动|动|散步|离开|乱跑)|停下来|停一下|停一停|停下|停)了?(?:陪陪我|陪我一会儿?)?")){
            if(Pose=="walk")SitHere();
            return;
        }
        if(RequestIs(s,@"(?:(?:过来|来|到|在)?(?:这边|这儿|这里|这|我身边|我旁边|我这里|旁边)来?|先|一起|过来)?(?:坐坐|坐下|坐下来|坐一会儿?|陪我坐坐|坐)")){
            SitHere();return;
        }
        const string duration=@"(?:[0-9]{1,3}|[零一二两三四五六七八九十百半]{1,5})(?:小时|分钟|分)";
        if(RequestIs(s,@"(?:一起|陪我|开始|现在开始|一起开始|和我一起|陪我一起)专注(?:一会儿?|"+duration+@")?|专注计时(?:"+duration+@")?|(?:专注|陪我工作|陪我学习)"+duration)){
            int minutes=Duration(s);
            if(minutes>=1&&minutes<=120)Focus(minutes);
            return;
        }
        if(RequestIs(s,@"(?:先|再)?(?:把帽子(?:放下|摘下)来?|(?:放下|摘下|脱下|摘掉|取下)帽子)")){DeskRequest("down");return;}
        if(RequestIs(s,@"(?:先|再)?(?:把帽子(?:戴上|戴起来|拉起来)|(?:戴上|戴好|戴回|带上|拉上)帽子)")){DeskRequest("up");return;}
        if(RequestIs(s,@"先?(?:回到|回去|回|返回)(?:刚才的|原来的|之前的)?(?:出发点|原点|原位|位置|起点)")){DeskRequest("home");SitHere();return;}
        if(RequestIs(s,@"(?:先|再|一起|陪我|帮我)?(?:换一?个|挪个)(?:地方|角落|位置|座位)(?:散散步|散步|走一走|走走|坐坐|坐)?|(?:先|一起|陪我)?去?(?:散散步|散步|走走|走一走|走两步|走一圈|散个步|出去走走|溜达)(?:一会儿?|一下|一小会儿?)?")){
            if(Roam)StartWalk();
            return;
        }
        if(RequestIs(s,@"(?:今天|先|安静地|静静地)?(?:陪我|陪着我|一起)(?:工作|上班|写作业|学习|加班|复习|读书|看书|写代码)(?:一会儿?|一下)?|别打扰我?|别说话|安静一会儿?|安静陪我|安静点|专注一下|我要工作了?|我先忙了?")){
            Play("read",75);return;
        }
        if(RequestIs(s,@"晚安|睡觉去|睡|我?(?:准备睡觉|准备睡|要睡觉|睡了|去睡了|去睡觉了|先睡了|要睡了)"))Play("pillow",30);
        else if(RequestIs(s,@"(?:给你|喂你|请你吃|吃)(?:一个|个)?饭团")){Play("eat",8);Record("eat");}
        else if(RequestIs(s,@"(?:我想|想|和我|跟我|和你|我想和你|想和你|一起)?(?:握住我的手|牵牵手|牵手|牵个手|牵一下手|握握手|牵我的手|牵着我|抱一下|抱抱我?|陪我一下)"))Play("hand",6);
        else if(RequestIs(s,@"(?:帮我|给我|为我)?画一?(?:只|个)小?猫(?:给我)?")){Play("drawing",10);Record("drawing");}
        else if(RequestIs(s,@"(?:送我|给我)(?:一束|一朵)?花"))Play("flowers",9);
        else if(RequestIs(s,@"(?:一起|来|想和你|我想和你|和我|陪我|我想)?喝(?:一口|口|点)?水|我?(?:有点|好)?口渴了?")){Play("offer",8);Record("drink");}
        else if(RequestIs(s,@"我回来了?|好久不见了?|我来了"))Play("wave",5);
        else if(RequestIs(s,@"歪歪头|歪一下头|歪个头|歪头(?:看看|一下)?"))Play("tilt",4);
        else if(RequestIs(s,@"转(?:一下|个)?头(?:看看|看一看|看一下|一下)?|看看旁边|看向旁边"))Play("aside",4);
        else if(RequestIs(s,@"摸头|摸摸头|摸摸你|摸摸你的头"))Record("pat");
        else if(RequestIs(s,@"挥挥手|挥个手|打个招呼"))Play("wave",4);
        else if(RequestIs(s,@"笑一笑|笑一下|微笑一下"))Play("smile",4);
    }
}
