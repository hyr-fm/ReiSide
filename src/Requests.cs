using System;
using System.Text.RegularExpressions;

// The chat history and the desktop must acknowledge exactly the same commands.
// A quoted command, past event, or negated exit does not change modes.
internal sealed class CareRequest
{
    internal const string TiltPattern=@"歪歪头|歪一下头|歪个头|歪头(?:看看|一下)?";
    internal const string GoodMorning=@"早|早安|早上好|おはよう(?:ございます)?";
    internal const string GoodNight=@"晚安|おやすみ(?:なさい)?|欧亚斯密";
    internal const string Returned=@"我回来了?|回来了|ただいま";
    internal const string Giving=@"(?:送你|给你|送给你)(?:(?:一?[件个份])?小?礼物|(?:一束|一朵)?花)";
    internal const string Feeding=@"(?:给你|喂你?|请你吃|吃)(?:一个|个)?饭团";
    internal const string Patting=@"摸头|摸摸头|摸摸你|摸摸你的头";
    internal const string Holding=@"(?:我想|想|和我|跟我|和你|我想和你|想和你|一起)?(?:握住我的手|牵牵手|牵手|牵个手|牵一下手|握握?手|牵我的手|牵着我)";
    internal const string Introduction=@"你是谁|你叫什么(?:名字)?|介绍一下你自己";
    internal const string Protect=@"我也?会(?:保护|守护)你(?:的)?";
    // Use the same whole-message matches for the offline reply and its pose.
    internal static string Gesture(string s){
        if(string.IsNullOrEmpty(s))return null;
        if(RequestIs(s,@"挥挥?手|挥个手|挥一下手|打个招呼"))return "wave";
        if(RequestIs(s,@"笑一笑|笑一下|微笑(?:一下)?|笑一个"))return "smile";
        if(RequestIs(s,@"(?:给我)?比(?:个|一个)?心"))return "heart";
        if(RequestIs(s,@"伸(?:个|一个)?懒腰"))return "stretch";
        if(RequestIs(s,@"(?:理理?|整理)(?:一下)?头发|把头发(?:理理|整理一下)"))return "hair";
        if(RequestIs(s,@"抱(?:着|起|个)?枕头"))return "pillow";
        if(RequestIs(s,@"转(?:一下|个)?头(?:看看|看一看|看一下|一下)?|看看旁边|看向旁边"))return "aside";
        return null;
    }
    internal static bool Calling(string message){
        if(string.IsNullOrWhiteSpace(message)||message.Length>42)return false;
        string s=Regex.Replace(message,@"[\s，、,]+","").TrimEnd('。','.','?','？','!','！','~','～','…');
        return RequestIs(s,@"(?:"+CompanionName.AddressPattern+@"|小绫|(?i:rei)|綾波レイ|レイ)(?:啊|呀|哇|呢)?(?:你?在吗|你?在不在|いる)?");
    }
    internal readonly bool? Quiet, Watch;
    static CareRequest Watching(bool enabled){
        return new CareRequest(enabled,WatchReply(enabled));
    }
    CareRequest(bool watch,string reply){Watch=watch;Reply=reply;}
    internal static string WatchReply(bool watching){
        return watching?"嗯，我陪你看":"好，先看到这里";
    }
    internal readonly int Minutes;
    internal readonly string Reply;
    internal CareRequest(bool quiet){
        Quiet=quiet;
        Reply=!quiet?"嗯，又能和你说话了":"嗯，我会安静地陪着你";
    }
    internal CareRequest(int minutes){
        Minutes=minutes;
        Reply=minutes>0?"嗯，"+minutes+" 分钟后见":"辛苦了，歇一会儿吧";
    }
    static int Duration(string s){
        var m=Regex.Match(s,@"(\d+|[零一二两三四五六七八九十百半]+)(小时|分钟|分)");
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
    internal static bool RequestIs(string s,string pattern){
        return Regex.IsMatch(s,@"\A(?:"+pattern+@")\z");
    }
    internal static string Normalize(string message){
        if(string.IsNullOrWhiteSpace(message)||message.Length>85)return "";
        string s;
        try{s=message.Normalize(System.Text.NormalizationForm.FormKC);}
        catch(ArgumentException){return "";}
        s=Regex.Replace(s,@"[\s,、]+","").TrimEnd('。','.','?','!','~','…');
        if(s.Length==0||s.Length>42)return "";
        const string address="(?:"+CompanionName.AddressPattern+@"|綾波レイ|レイ|(?i:rei))";
        s=Regex.Replace(s,"^"+address+@"(?:啊|呀)?","");
        s=Regex.Replace(s,address+"$","");
        s=Regex.Replace(s,@"^(?:麻烦你|拜托你|请你|麻烦|请|要不|我们|咱们)?(?:你能不能|你可不可以|你?可以(?!说话了|找我了|打扰我了)|你能|可不可以|能不能|能否|能)?","");
        s=Regex.Replace(s,@"(?:可以吗|行不行|好不好|好吗|行吗|好么|吧|呀|啦|嘛|吗|哦|啊|哟|呗)$","");
        return s;
    }
    internal static CareRequest Parse(string s){
        if(s=="")return null;
        if(RequestIs(s,@"(?:现在|先)?(?:陪我(?:一起)?看一?会儿?|(?:开始|开启|打开)陪看(?:模式)?)"))return Watching(true);
        if(RequestIs(s,@"(?:现在|先)?(?:(?:结束|退出|停止|关闭|取消)(?:这次)?陪看(?:模式)?|不用陪我看了)"))return Watching(false);
        if(RequestIs(s,@"你?(?:先|暂时|现在)?(?:别|不要)(?:再)?(?:打扰我?|说话|主动找我)了?|"+
                       @"(?:先|现在)?(?:开启|打开|进入|切换到|保持)?安静(?:模式|一下|一点儿?|点儿?|一会儿?|陪我)?|"+
                       @"(?:我想|让我)(?:静静|安静(?:一下|一会儿?)?)|我不想被打扰"))
            return new CareRequest(true);
        if(RequestIs(s,@"(?:现在|先)?(?:(?:关闭|结束|退出|解除|取消)安静(?:模式)?|恢复(?:主动关心|陪伴)|"+
                       @"你?可以(?:说话|找我|打扰我)了|不用(?:再)?(?:保持)?安静了)"))
            return new CareRequest(false);
        if(RequestIs(s,@"(?:提前|现在|先)?(?:结束|取消|退出|停止)(?:这次|本次)?专注(?:模式|计时)?"))
            return new CareRequest(0);
        const string duration=@"(?:[0-9]{1,3}|[零一二两三四五六七八九十百半]{1,5})(?:小时|分钟|分)";
        if(RequestIs(s,@"(?:一起|陪我|开始|现在开始|一起开始|和我一起|陪我一起|进入|开启)专注(?:模式|一会儿?|"+duration+@")?|"+
                       @"专注(?:模式|计时)?(?:"+duration+@")?|(?:陪我工作|陪我学习)"+duration)){
            int minutes=Duration(s);
            if(minutes>=1&&minutes<=120)return new CareRequest(minutes);
        }
        return null;
    }
}

internal sealed partial class Life
{
    public Action<string> DeskRequest=delegate{};
    public double FocusLeft{get;private set;}
    public bool Focusing{get{return FocusLeft>0;}}
    bool focusDue;
    public void Quiet(bool on){
        if(Suspended||on==(Talk==0))return;
        SetTalk(on?0:normalTalk);
        ConfirmQuietMode();
    }
    public void ConfirmQuietMode(){
        lastGesture=active;
        if(Talk==0&&!Napping&&!WatchSession&&!Suspended&&!Focusing&&!focusDue){
            usual="read";postureLeft=180;
        }
        Say(new CareRequest(Talk==0).Reply);
    }
    public void Focus(int minutes){
        if(Suspended||WatchSession&&minutes>0)return;
        Napping=focusDue=false;Reconnect();
        minutes=Math.Min(120,Math.Max(0,minutes));
        FocusLeft=60*minutes;
        HoldPose(Focusing?"read":"desk");
        Play(usual,2.5);
        Say(new CareRequest(minutes).Reply);
    }
    void FinishFocus(){
        focusDue=false;HoldPose("desk");ResetTalk();
        if(Talk!=0)RestartIntervals();
        checkLeft=120;
        Play("offer",8);
        if(Talk!=0){
            Say("时间到了，喝口水歇一会儿吧");
            Speak(LocalVoice.Timer,Bubble);
        }
    }
    static bool RequestIs(string s,string pattern){return CareRequest.RequestIs(s,pattern);}
    void RequestedAction(string s,string reply){
        if(RequestIs(s,@"(?:(?:过来|来|到|在)?(?:这边|这儿|这里|这|我身边|我旁边|我这里|旁边)来?|先|一起|过来)?(?:坐坐|坐下|坐下来|坐一会儿?|陪我坐坐|坐)")){
            SitHere();return;
        }
        if(RequestIs(s,@"(?:先|再)?(?:把帽子(?:放下|摘下)来?|(?:放下|摘下|脱下|摘掉|取下)帽子)")){DeskRequest("down");return;}
        if(RequestIs(s,@"(?:先|再)?(?:把帽子(?:戴上|戴起来|拉起来)|(?:戴上|戴好|戴回|带上|拉上)帽子)")){DeskRequest("up");return;}
        if(RequestIs(s,@"(?:今天|先|安静地|静静地)?(?:陪我|陪着我|一起)(?:工作|上班|写作业|学习|加班|复习|读书|看书|写代码)(?:一会儿?|一下)?|专注一下|我要工作了?|我先忙了?")){
            Play("read",75);return;
        }
        if(RequestIs(s,CareRequest.GoodMorning))Speak(LocalVoice.Morning,reply);
        else if(RequestIs(s,CareRequest.GoodNight)){Play("pillow",30);Speak(LocalVoice.Night,reply);}
        else if(RequestIs(s,@"睡觉去|睡|我?(?:准备睡觉|准备睡|要睡觉|睡了|去睡了|去睡觉了|先睡了|要睡了)"))Play("pillow",30);
        else if(RequestIs(s,CareRequest.Feeding)){Play("eat",8);Record("eat");Speak(LocalVoice.Food,reply);}
        else if(RequestIs(s,CareRequest.Giving))Speak(LocalVoice.Gift,reply);
        else if(RequestIs(s,CareRequest.Holding)){Play("hand",6);Speak(LocalVoice.Hand,reply);}
        else if(RequestIs(s,@"(?:我想|想|和我|跟我|和你|我想和你|想和你|一起)?(?:抱一下|抱抱我?|陪我一下)"))Play("hand",6);
        else if(RequestIs(s,CareRequest.Introduction))Speak(LocalVoice.Name,reply);
        else if(RequestIs(s,CareRequest.Protect))Speak(LocalVoice.Care,reply);
        else if(RequestIs(s,@"(?:帮我|给我|为我)?画一?(?:只|个)小?猫(?:给我)?")){Play("drawing",10);Record("drawing");}
        else if(RequestIs(s,@"(?:送我|给我)(?:一束|一朵)?花"))Play("flowers",9);
        else if(RequestIs(s,@"(?:一起|来|想和你|我想和你|和我|陪我|我想)?喝(?:一口|口|点)?水|我?(?:有点|好)?口渴了?")){Play("offer",8);Record("drink");}
        else if(RequestIs(s,CareRequest.Returned)){Play("wave",5);Speak(LocalVoice.Welcome,reply);}
        else if(RequestIs(s,@"好久不见了?|我来了"))Play("wave",5);
        else if(RequestIs(s,CareRequest.TiltPattern))Play("tilt",4);
        else if(RequestIs(s,CareRequest.Patting))RecordPat(reply);
        else{
            string pose=CareRequest.Gesture(s);
            if(pose!=null)Play(pose,pose=="pillow"?20:pose=="stretch"?5:4);
        }
    }
}
