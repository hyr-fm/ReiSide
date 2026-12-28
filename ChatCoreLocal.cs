using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed partial class ChatStore
{
    readonly Random variation = new Random();
    // Life owns the saved bond. Changing a model only changes the online session.
    bool Familiar { get { return affection >= 25; } }
    internal string FamiliarName { get { lock (sync) return Familiar ? state.Nick : ""; } }
    static string Clip(string text, int limit)
    {
        if (text.Length <= limit) return text;
        int end = limit - 1;
        if (end > 0 && char.IsHighSurrogate(text[end-1])) end--;
        return text.Substring(0, end) + "…";
    }
    static bool Has(string text, params string[] words)
    {
        foreach (string word in words)
            if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
    string Period()
    {
        int h = Now.Hour;
        return h < 5 ? "凌晨" : h < 9 ? "早上" : h < 12 ? "上午" :
            h < 14 ? "中午" : h < 18 ? "下午" : h < 23 ? "晚上" : "深夜";
    }
    internal static string Mood(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (text.StartsWith("心情 · ",StringComparison.Ordinal)) text = text.Substring("心情 · ".Length);
        // Prefer the current state in “昨天很累，不过今天已经好些了”.
        string[] clauses = Regex.Split(text, @"不过|但是|可是|现在|今天|[，。！,!]");
        if (clauses.Length > 1) {
            for (int i=clauses.Length-1;i>=0;i--) {
                string feeling=Mood(clauses[i].Trim());
                if (feeling!="") return feeling;
            }
            return "";
        }
        if (Has(text,"没好转","没有好转","还没恢复","没有恢复","没缓过来","好不起来","好不了","没有好些","没好些","没有好一点","还是不好","好不到哪","没好多少"))
            return "";
        if (Has(text,"好转了","好很多了","好一些了","好多啦","好点儿了","恢复精神了","休息好了","缓过来一点","不再累","已经恢复了") ||
            Regex.IsMatch(text,@"^我(?:已经)?(?:好了|恢复了|缓过来了)$"))
            return "好些了";
        if (Has(text, "不累", "不太累", "没那么累","不怎么累","不困了", "舒服多了", "好多了", "没事了", "好些了", "好点了","好一点了","不难过了", "不烦了","不紧张了","不焦虑了","不担心了","缓过来了","轻松多了"))
            return "好些了";
        if (Has(text, "不开心", "不太开心", "不怎么开心", "不快乐", "不高兴", "开心不起来", "难受", "难过", "失落", "伤心", "委屈", "郁闷", "想哭", "沮丧", "心情不好", "心情很差", "低落"))
            return "难过";
        if (Has(text, "疲惫", "好累", "很累", "累死", "太累", "心累", "困死", "筋疲力尽", "疲倦", "累了", "好困", "加班到", "挺累", "有点累", "有点儿累", "好疲", "累坏", "真累", "累得","还是累","特别累","有些累") || text=="累" || text=="困")
            return "累";
        if (Has(text, "焦虑", "担心", "紧张", "害怕", "压力大", "压力好大", "压力很大", "压力太大", "压力有点大", "压力山大", "压力好重", "喘不过气", "不安"))
            return "紧张";
        if (text == "烦" || Has(text, "生气", "烦躁", "好烦", "火大", "烦死", "很烦", "心烦", "烦了","有点烦")) return "烦";
        if (Has(text, "孤单", "孤独", "寂寞", "没人理我")) return "孤单";
        if (Has(text, "开心", "快乐", "真好", "太好了", "高兴", "心情好", "心情不错", "顺利", "兴奋")) return "开心";
        return "";
    }
    MemoryEntry MoodNote(DateTime date)
    {
        return state.Notes.Where(m=>m.Category=="心情" && m.Time.Date==date.Date)
            .OrderBy(m=>m.Time).LastOrDefault();
    }
    string MoodOn(DateTime date)
    {
        var note = MoodNote(date);
        return note == null ? "" : Mood(note.Text);
    }
    public string YesterdayMood { get { lock(sync) return MoodOn(Now.Date.AddDays(-1)); } }
    static bool Sensitive(string text)
    {
        return Has(text,"密码","手机号","银行卡","身份证","口令","密钥","验证码","住址","token","password","sk-","api key","apikey","邮箱")
            || Regex.IsMatch(text,@"\d{8,}|[\w.+-]+@[\w.-]+\.\w+");
    }
    static string Clean(string text)
    {
        return text.Trim(' ', '\t','\r','\n','！','!','。','，',',','：',':','~','～','呀','啦');
    }
    bool Remember(string category, string value, DateTime at)
    {
        value = Clip(Clean(value),400);
        if (value.Length == 0) return false;
        MemoryEntry match = state.Notes.Find(m => m.Category == category &&
            (category == "心情" ? m.Time.Date == at.Date && m.Text == "心情 · " + Mood(m.Text) : m.Text == value));
        if (match != null) { match.Text = value; match.Time = at; return true; }
        // Limit passive collection. Explicitly saved memories are never evicted.
        if (state.Notes.Count >= 500) return false;
        state.Notes.Add(new MemoryEntry { Id=Guid.NewGuid().ToString("N"), Time=at, Category=category, Text=value });
        return true;
    }
    static bool Question(string text)
    {
        return Has(text, "吗", "？", "?", "什么", "怎么", "谁", "多久", "多少", "几天", "哪天", "哪里", "哪儿", "是不是", "为什么", "哪一", "哪个", "哪款", "哪些", "咋办", "能不能", "可不可以","哪种","叫啥","喜欢啥","还记不记得");
    }
    static bool OtherPerson(string text)
    {
        return Regex.IsMatch(text,@"^(?:我(?:的)?)?(?:朋友|同学|同事|老板|家人|小猫|小狗|妹妹|姐姐|弟弟|哥哥|爸爸|妈妈)|^(?:他|她|它)(?:们)?(?:最近|今天|现在|昨天|这周|昨晚|有点|特别|很|好|还|不|挺|太|真的|看起来|压力|好像|工作|在)");
    }
    // A correction is specific to one preference. Do not overwrite a more
    // detailed memory or unrelated preferences that happen to share a word.
    static string PreferenceKey(string text)
    {
        return Regex.Replace(Clean(text),@"^(?:我)?(?:不喜欢|喜欢|讨厌)(?:吃|喝)?\s*","").Trim();
    }
    bool SavePreference(string value, DateTime now)
    {
        string key=PreferenceKey(value);
        MemoryEntry existing = state.Notes.Find(x=>x.Category=="喜好" &&
            Regex.IsMatch(x.Text,@"^(?:不喜欢|喜欢)") && PreferenceKey(x.Text)==key);
        if (existing==null) return Remember("喜好",value,now);
        if (existing.Text != value) session.Clear();
        existing.Text=value;
        existing.Time=now;
        return true;
    }
    // Only act on a direct, unambiguous request. Chat history is a separate
    // user-managed record and is never deleted by this command.
    static readonly Regex ForgetRequest = new Regex("^"+CompanionName.AddressPattern+@"?[，, ]*(?:请你|麻烦你|请|帮我)?(?:忘掉|忘记|删掉记忆里的|删除记忆里的|不要再记住)(.+?)(?:这件事|这条记忆|的事|吧)?$");
    string Forget(string text)
    {
        Match request=ForgetRequest.Match(text);
        if(!request.Success) return null;
        string target=Clean(request.Groups[1].Value).Trim('「','」','“','”');
        if(target=="" || Question(text) || Has(target,"全部","所有","一切","刚才","刚刚","上次","了","哪","呢","，",",")) return "unclear";
        if(Has(target,"昵称","名字","称呼") && Regex.IsMatch(target,@"^(?:我的)?(?:昵称|名字|称呼)$")) {
            state.Nick="";
            return "forgotName";
        }
        var matches=state.Notes.Where(n=>n.Text==target || "我"+n.Text==target ||
            (n.Category=="喜好" && PreferenceKey(n.Text)==target)).ToList();
        if (Regex.IsMatch(target, Activities))
            matches = matches.Union(PlansFor(target, Now.Date)).ToList();
        if(matches.Count!=1) return "unclear";
        state.Notes.Remove(matches[0]);
        return "forgot";
    }
    // Extract only short, explicit personal facts. Never infer them from a question,
    // an assistant answer, a pasted document, or a line that asks not to remember.
    string Learn(string input, DateTime now)
    {
        string text = Clean(input);
        if (Has(text, "别记","不要记","不用记","别保存","不要保存","别存","不要存","别记录","不想让你记","不需要记","无需记") ||
            Regex.IsMatch(text,@"(?:别|不要|不用)把.{0,100}(?:存|记|保存)"))
            return "skip";
        if (text.Length > 400 || Has(text, "\n","不记得"))
            return "";
        if (Sensitive(text)) return "sensitive";
        string forgotten = Forget(text);
        if (forgotten!=null) return forgotten;
        if (Has(text,"忘记","忘掉","别忘","删掉记忆","删除记忆","假如","假设","要是我","如果我","比如说","举个例子","你说我")) return "";
        if (Question(text) || Has(text,"叫我啥","叫我什么","叫我干嘛","你叫我吗")) return "";
        bool explicitNote = Regex.IsMatch(text,"^(?:"+CompanionName.AddressPattern+@"[，, ]*)?(?:请|麻烦|帮我|请你|你要)?(?:帮我)?(?:记住|记一下|记下来|记得|记下)");
        if (explicitNote) text = Regex.Replace(text,@"^.*?(?:记住|记一下|记下来|记得|记下)[，,：: ]*","");
        var fix=Regex.Match(text,@"^(?:(?:之前|刚才)?(?:记错了|说错了)[，,]?)?我(?:最)?喜欢的(?:不是(?<old>[^，,。]{1,30}?)[，,]?而?是(?:喜欢)?(?<new>[^，,。]{1,30})|是(?<new>[^，,。]{1,30})[，,]不是(?<old>[^，,。]{1,30}))$");
        if (fix.Success) {
            string oldKey=PreferenceKey("喜欢"+fix.Groups["old"].Value);
            string newValue=Clean(fix.Groups["new"].Value);
            if (newValue.Length==0 || newValue.Contains("你")) return "";
            MemoryEntry old=state.Notes.Find(n=>n.Category=="喜好" && n.Text.StartsWith("喜欢") && PreferenceKey(n.Text)==oldKey);
            if(old!=null) state.Notes.Remove(old);
            return SavePreference("喜欢"+newValue,now) ? "corrected" : "full";
        }
        var rename=Regex.Match(text,@"^(?:我的(?:名字|昵称)不是|我不叫)[^，,。]{1,20}[，,](?:而?是|应该是|应该叫|叫)([\p{L}\p{N}_·.\- ]{1,20})$");
        if(rename.Success) text="叫我"+rename.Groups[1].Value.Trim();
        bool nameSaved=false, likeSaved=false;
        string change = ChangePlan(text, now.Date);
        if (change != null) return change;
        bool planSaved = false;
        bool canPlan = !UnsafePlan(text) && CalendarDay.IsMatch(text);
        foreach (string raw in Regex.Split(text,@"[，,。；;！!]")) {
            string part = Clean(raw);
            var plan = canPlan ? ParsePlan(part, now.Date, explicitNote) : null;
            if (plan != null && plan.Day >= now.Date) {
                if (!Remember("安排", plan.Description, now)) return "full";
                planSaved = true;
                continue;
            }
            var name = Regex.Match(part,@"^(?:我的名字是|我的昵称是|我的昵称叫|我叫|请叫我|你可以叫我|你叫我|请你叫我|以后叫我|以后就叫我|改叫我|以后改叫我|叫我|称呼我为|以后称呼我为|把我的昵称改成|把我的名字改成)\s*([\p{L}\p{N}_·.\- ]{1,20}?)(?:就好|就行|吧)?$");
            if (name.Success && !Has(name.Groups[1].Value, "自己", "一声", "醒", "起床", "喝水", "工作", "休息", "一下","外卖","了个","你","他们","她们","过来","帮我","停下","来这","走开","吃饭","干嘛","什么","的名字","小声","换个","出去","回来")) {
                string nick = name.Groups[1].Value.Trim();
                if (state.Nick != nick) session.Clear();
                state.Nick = nick;
                state.Introduced = true;
                nameSaved = true;
                continue;
            }
            var like = Regex.Match(part,@"^(?:其实|现在|最近|以后)?(?:我(?:平时|一直|特别|很|比较|非常|其实|最近|真的|现在|已经|又|更|改成)?|^)(最喜欢|最爱吃|最爱喝|喜欢|偏爱|爱吃|爱喝|不再喜欢|不喜欢|不爱吃|不爱喝|讨厌)(?:的是)?(.{1,85})$");
            if (like.Success && (explicitNote || part.Contains("我") || nameSaved || likeSaved) &&
                !Has(like.Groups[2].Value, "我吗", "你", "自己","这件事","的人","的时候","的感觉","会不会","还是","好不好","是不是","别人","上班","加班","工作")) {
                string subject = Clean(like.Groups[2].Value);
                if (subject.EndsWith("了")) subject=subject.Substring(0,subject.Length-1);
                if (subject.Length == 0 || subject.StartsWith("的")) continue;
                bool negative = Has(like.Groups[1].Value,"讨厌","不喜欢","不再喜欢","不爱吃","不爱喝");
                if (like.Groups[1].Value.EndsWith("吃")) subject = "吃"+subject;
                if (like.Groups[1].Value.EndsWith("喝")) subject = "喝"+subject;
                if (!SavePreference((negative ? "不喜欢" : "喜欢") + subject, now)) return "full";
                likeSaved = true;
            }
        }
        string mood = Mood(text);
        bool report = mood != "" && !text.StartsWith("你") && !OtherPerson(text) &&
            !Has(text,"祝你","希望你","看上去","看起来","为你","加油","生日快乐","说他","说她","听说","祝大家","希望大家","逗我开心","好开心吗");
        if (report) {
            bool past = Regex.IsMatch(text,@"^(?:我)?(?:昨天|昨晚)") && !Has(text,"今天","现在");
            DateTime when = past ? now.AddDays(-1) : now;
            if (!past && mood == "好些了") {
                session.Clear();
                var previous = MoodNote(now.Date.AddDays(-1));
                if (previous != null) previous.Mentioned = true;
            }
            // A retrospective already received a reply in this conversation.
            if (Remember("心情", "心情 · " + mood, when) && past) MoodNote(when).Mentioned = true;
        }
        if (planSaved) return "plan";
        bool important = Has(text,"我的生日是","我生日是","我的纪念日是","我们的纪念日是","我的目标","我打算","我计划","对我很重要","我养了","我家有一只","我的猫叫","我的狗叫","我有一只","我家猫叫","我家狗叫") ||
            (Regex.IsMatch(text,@"^(?:我|明天|后天|下周|周末|下个月)") && !UnsafePlan(text) &&
             (Has(text,"下周","周末","下个月") && Regex.IsMatch(text, Activities) ||
              Has(text,"明天","后天","下周","周末","下个月") && Has(text,"生日")));
        if (important || (explicitNote && !nameSaved && !likeSaved && !report && text.Length > 0)) {
            if (!Remember("重要的事", text, now)) return "full";
            if (explicitNote) return "saved";
        }
        if (nameSaved) return rename.Success ? "renamed" : likeSaved ? "name+like" : "name";
        if (likeSaved) return "like";
        if (important) return "important";
        return "";
    }
    string Choose(params string[] lines)
    {
        if(state.Lines.Count>0 && state.Lines.Last().Text.Contains("？")) {
            var statements=lines.Where(s=>!s.Contains("？")).ToArray();
            if(statements.Length>0) lines=statements;
        }
        int start = variation.Next(lines.Length), best = start, oldest = -1;
        for (int n=0; n<lines.Length; n++) {
            int i = (start+n)%lines.Length;
            string displayed = DialogueText.Format(lines[i]);
            string addressed = state.Nick.Length>0 ? DialogueText.Format(WithName(lines[i])) : null;
            int index=state.Lines.Count-1;
            for (; index>=0 && index>=state.Lines.Count-24; --index) {
                ChatLine old=state.Lines[index];
                if (!old.IsUser && (old.Text==displayed || old.Text==addressed)) break;
            }
            int distance=state.Lines.Count-index;
            if (distance>oldest) { oldest=distance; best=i; }
        }
        return lines[best];
    }
    // Use short, explicit food or drink names only. Never echo a whole note in a greeting.
    string Favourite(bool drink, string question)
    {
        string[] items = drink ? new[] {"柠檬水","热可可","牛奶","果汁","酸奶","奶茶","拿铁","美式","咖啡","乌龙茶","红茶","绿茶","花茶","青梅汁","温水","茶"} :
            new[] {"草莓蛋糕","小蛋糕","草莓","苹果","葡萄","橘子","橙子","巧克力","饭团","面包","三明治","饺子","炒饭","拉面","米粉","土豆","寿司","火锅"};
        string topic = SubjectFor(question);
        var filter = drink && (topic == "茶" || topic == "咖啡") ? new Regex(TopicPattern(topic)) : null;
        var choices = new List<string>();
        var avoid = new HashSet<string>();
        foreach (var entry in MemoryParts().Where(m=>m.Category=="喜好").OrderByDescending(m=>m.Time)) {
            string part = entry.Text;
            string noun = items.FirstOrDefault(word=>part.Contains(word));
            string key = PreferenceKey(part);
            if (drink && !Has(key,"不","过敏","戒","别","喝","讨厌") &&
                Regex.IsMatch(key, @"^[\p{L}]{0,5}(?:" + TeaWords + "|" + CoffeeWords + ")$"))
                noun = key;
            if (noun == null || (filter != null && !filter.IsMatch(noun))) continue;
            if (Has(part,"讨厌","不喝","不喜欢","不想","不爱","不吃","过敏","不能","戒","别","不再")) avoid.Add(noun);
            else if (!part.Contains("不")) choices.Add(noun);
        }
        return choices.FirstOrDefault(name => !avoid.Contains(name) &&
            !(avoid.Contains("茶") && Regex.IsMatch(name, TeaWords)) &&
            !(avoid.Contains("咖啡") && Regex.IsMatch(name, CoffeeWords))) ?? "";
    }
    string Recall(string text)
    {
        bool yesterday = Has(text,"昨天","昨晚");
        DateTime date = Now.Date.AddDays(yesterday ? -1 : 0);
        if (AsksMood(text)) {
            string mood = MoodOn(date);
            if (mood == "") return "那天的心情没有记下来。你想跟我说说吗？";
            if (mood == "好些了") return "你说，好些了。";
            return (yesterday ? "昨天" : "今天") + "你说有点" + mood + "。";
        }
        string subject = SubjectFor(text);
        var related = Related(text, subject);
        if (AsksPlan(text)) return related.Count == 0 ? "没找到对应的安排。" :
            "我记得，" + string.Join("，", related.Select(n => n.Text)) + "。";
        if (related.Count > 0 && !yesterday) {
            var first = related[0];
            if (first.Category=="重要的事") return first.Time.ToString("M 月 d 日") + "你提过，「" + Clip(first.Text,85) + "」。";
            return "我记得，你说过" + string.Join("，也说过", related.Select(n=>"「"+Clip(n.Text,60)+"」")) + "。";
        }
        if (yesterday) {
            var item = related.FirstOrDefault();
            if (item != null) return "昨天，你提到了「" + Clip(item.Text,60) + "」。后来怎么样了？";
            return "昨天的事，我这里没有留下记录。";
        }
        if (subject != "") return "这件事，我还记不清。愿意再告诉我一次吗？";
        if (AboutPreferences(text)) return "你还没告诉我。平常喜欢什么？";
        var details = new List<string>();
        if (state.Nick.Length > 0) details.Add("你叫" + state.Nick);
        if (state.Preferences.Length > 0) details.Add("你提过「" + Clip(state.Preferences,30) + "」");
        foreach (MemoryEntry m in state.Notes.Where(n => n.Category != "心情" && n.Category != "安排")
            .OrderByDescending(n=>n.Time).Take(Math.Max(1,3-details.Count))) details.Add("你说过「" + Clip(m.Text,35) + "」");
        return details.Count == 0 ? "还没有记下什么。你可以告诉我，想让我记住哪件事。" : "记得。" + string.Join("，",details) + "。";
    }

    static bool JustListen(string text)
    {
        return Has(text,"不用想办法","只想倾诉","只想说说","听我说","听就好","不用建议","不要建议","不想听建议","先听我说","别给建议","只要听着","听着就好","听我讲","别给我建议");
    }
    static bool WantsQuiet(string text)
    {
        return Has(text,"不想说","安静一点","想静静","想安静","安静一会","安静点","别说话","先别说","别问了","不想聊","让我静静","静静陪","别打扰","不想被打扰");
    }
    // Short follow-ups inherit just the preceding turn. An unrelated new topic
    // should never be answered as if it were part of yesterday's conversation.
    string FollowUp(string text, string previous)
    {
        if (text.Length > 60) return null;
        string lastReply = state.Lines.Where(x=>!x.IsUser).Select(x=>x.Text).LastOrDefault() ?? "";
        string before=Mood(previous), current=Mood(text);
        bool stillStruggling=Has(text,"没好","没有好","好不到哪","没缓过来","还是一样","依旧","老样子","没什么变化","没什么用","照旧","还是那样","还是不行","更糟","没有用");
        if (Has(text,"问过了","别再问","说过了","刚说过","不是说了吗","别一直问","又问","问了好几遍","刚才说了","不要再问","别追问","别老问","别问了"))
            return Choose("嗯，抱歉。我不追问了。","我听到了。先陪你待一会儿。","好，刚才那件事就先放一放。");
        if (before!="" && before!="好些了" && before!="开心") {
            if (current=="好些了" || Has(text,"缓过来一点","好点儿了","舒服一点了","总算好了","好多啦","好一些了"))
                return Choose("那就好。刚才辛苦了。","听你这么说，我放心些了。","嗯。好一点就好。");
            if (stillStruggling || current==before || Has(text,"还是那件事","就是这件事","跟刚才一样","同一件事")) {
                if (before=="累") return Choose("累了这么久，歇一小会儿也未必够。慢慢来。","嗯。今天已经很辛苦了，我再陪你一会儿。","那就再歇一会儿。我在。");
                if (before=="紧张") return Choose("没关系。紧张的时候，也可以一步一步来。","嗯。先不用逼自己平静下来。");
                return Choose("嗯，那种感觉还在。我陪你一会儿。","说过一次也可以再说。我在听。","不用急着好起来。先在这里待一会儿。");
            }
            if (Has(text,"不知道","讲不清","说不上来","不知道为什么","不知道怎么说","说不清","不想说","不想解释"))
                return Choose("不用勉强自己解释。坐一会儿就好。","不知道也没关系。我在。","嗯。想说的时候再说吧。");
        }
        if (text.Length > 18 || previous.Length==0) return null;
        if (Has(lastReply,"今天好些","今天缓过来","今天怎么样","今天呢","睡得好吗","今天过得好吗","过得怎么样")) {
            if (Has(text,"好多了","还可以","还行","好些","好点","不错","好一点","挺好"))
                return Choose("那就好。今天也给自己留一点空白吧。","听见你这么说，我就放心些了。");
            if (Has(text,"没有","还是一样","不太好","没好","更差","一般般","还是累"))
                return Choose("那今天就少撑一会儿吧。要不要先坐下来，什么也不做？","我在听。今天最难熬的，是哪一段？");
        }
        if (Has(lastReply,"猫","灰色","白色") && Has(text,"白色","灰色","橘色","黑色","花色","三花"))
            return "嗯。就用这个颜色。再给它画一条蜷起来的尾巴。";
        if (Has(lastReply,"雨声","音乐") && Has(text,"雨声","听雨","音乐","听歌","都喜欢"))
            return Has(text,"音乐","听歌") ? "那就给今天挑一首歌吧。我会安静地听。" : "我也喜欢雨落在窗台上的声音。一下一下的。";
        if (Has(lastReply,"睡得好吗") && Has(text,"没睡好","没怎么睡","睡得不好","很差","不太好"))
            return "昨晚没休息好啊。今天累的时候，就停一停。";
        if (Has(lastReply,"想吃什么","吃饭","吃过") && Has(text,"吃过","吃饱","吃了","刚吃完"))
            return Choose("嗯。那就坐一会儿再忙吧。","好。能按时吃饭，我就放心些。");
        if (Has(lastReply,"听一听","安静地坐","一起想办法","陪你坐","一起发呆","听你说") &&
            Has(text,"陪我","就好","发呆","听就行","安静点","静静","坐着"))
            return Choose("嗯。我把书合上，陪你坐一会儿。","好。这里很安静。","我在。不用急着说话。");
        if (Has(lastReply,"最耗力","最担心","最难熬","最让你难受","卡住的地方","先做哪件")) {
            if (Has(text,"老板","领导","同事","客户","沟通","开会","人际"))
                return Choose("应付人，有时候比做事更费力。想跟我说说那段对话吗？","嗯。你原本想让对方明白什么？");
            if (Has(text,"时间","太多","做不完","进度","截止","来不及"))
                return Choose("先看看哪些能晚一点交。能商量的部分，早点跟对方说吧。","先圈出今天最晚到期的那一项，看看能不能挪到明天。");
            if (Has(text,"说不清","不知道","都","全部","每件","一切"))
                return "先不用分清楚。我们把这一分钟空出来，别的事等一等。";
        }
        if (Has(text,"你呢","那你呢")) {
            if (Mood(previous)=="累") return "我不累。你歇一会儿的时候，我可以帮你守着这一页。";
            if (Has(previous,"喜欢","爱吃","爱喝")) return "我的话，喜欢温水、饭团，还有能安静读书的下午。";
            if (Mood(previous)=="开心") return "听见你的好消息，我也有点高兴。";
            return "我今天过得很安静。现在，多了一件和你说话的事。";
        }
        if (Has(text,"怎么办","怎么做","给个建议","想听建议","帮我想想","怎么开始") &&
            Has(previous,"工作","任务","加班","事情","项目","截止","进度","压力","焦虑","完成","太忙"))
            return Choose("拿张纸，写下最近要交的东西。下一步只写一个动词，比如「打开文件」。","先列出今天必须交的那一项。留十分钟做个能看懂的草稿，再决定下一步。");
        return null;
    }

    string SmallTalk(string t)
    {
        if (Has(t,"想你帮","想你替","想你给","想你做","想你写","想你查","想你教","想你回答","想你告诉","想你解释","想你分析")) {
            if (Has(t,"写代码","编程","做程序")) return "想用这段代码做什么？我们可以先把要做的事说清楚。";
            if (Has(t,"写报告","写文案","写文章","写信")) return "这段话是写给谁的？我陪你理理最想说的那一点。";
            return Choose("嗯。想让我帮你理一理哪一部分？","你先说说希望它是什么样子吧。");
        }
        if ((Has(t,"我好想你","想你了","想念你","有点想你","很想你","好想见你") || t=="想你" || t=="我想你" || t=="好想你") && t.Length<=18)
            return Familiar ? Choose("嗯。我也想见你。","你来了。我很高兴。","……再坐一会儿吧。我想听你说话。")
                : Choose("嗯。我在。","……谢谢你告诉我。");
        if (Has(t,"想念他","想念她","想他了","想她了","想家了","想家人","好想家"))
            return Choose("是刚才有什么事，让你突然想起了那段时光吗？","想念的时候，可以和我讲讲你记得最清楚的一件小事。");
        if (Has(t,"陪我工作","一起工作","陪我写","陪我学习","陪我加班","陪我上班","陪我复习","陪我看书","一起学习","陪我做事"))
            return Choose("好。我坐在这里。","你忙吧。我读一会儿书。","嗯。我陪你。");
        if (Has(t,"别走","陪我一下","陪我一会","一直陪我","陪着我","想有人陪","抱一下","想抱抱","给我个拥抱","需要你","陪陪我","想要陪伴"))
            return Familiar ? Choose("就这样坐着吧。我也想和你待一会儿。","嗯。我不走。","我在你旁边。不说话也可以。")
                : Choose("嗯。我在。","好。一起坐一会儿吧。");
        if (Has(t,"好无聊","有点无聊","聊点什么","闲聊","找个话题","聊天吧","聊会天","随便聊聊","聊聊天","说点什么","无聊了") || t=="无聊")
            return Choose("如果现在能空出半小时，你最想拿它做什么？","我在想，书签是不是也会记得每一次翻页。你平常会在书上做记号吗？",
                "今天有没有什么很小的事，让你觉得还不错？","问你一件事。下雨的时候，你更喜欢听雨声，还是听音乐？","我想画只猫。你觉得它应该是白色，还是灰色？");
        if (Has(t,"讲个笑话","说个笑话","逗我开心","讲个冷笑话"))
            return Choose("两只鼠标去散步。一只走累了，另一只说，换个垫子吧。……好像有点冷。","书签说它从不迷路。因为它总知道自己在哪一页。","饭团为什么不愿意加班？因为它已经被捏得很紧了。");
        if (Has(t,"讲个故事","小故事","睡前故事","讲故事"))
            return Choose("一只猫每天在末班车站等人。后来才发现，它等的是司机收工后，照在长椅上的那一束车灯。","窗边有一颗很小的星星。每当桌灯熄灭，它就接过夜班，把光留在书签上。");
        if (Has(t,"画的什么","画了什么","小猫","你会画画吗","画只猫"))
            return Choose("一只蜷着尾巴的小猫。想把它画在书页的角落。","我想给小猫画一条很长的尾巴。你来取名字，好吗？");
        if (Has(t,"你在想什么","想什么呢","你今天怎么样","过得怎么样","你开心吗","你高兴吗"))
            return Familiar ? Choose("在想，你有没有好好吃饭。","今天很安静。能和你说话，我很高兴。")
                : Choose("今天过得很安静。","我想找个靠窗的地方看书。");
        if (Has(t,"摸摸头","摸头","摸摸你","摸一下","摸摸丽"))
            return Familiar ? "……今天，可以再摸一下。" : Choose("嗯。轻一点。","还不太习惯。");
        if (Has(t,"鼓励我","夸夸我","夸我一下","给我加油","给我打气","为我加油"))
            return Familiar ? Choose("我觉得，你已经做得很好了。","再试一次吧。这次我陪你。")
                : Choose("嗯。加油。","慢慢来。我在这里。");
        return null;
    }

    // Acknowledge requests without claiming that the window actually moved or
    // clothing changed. The shell owns those actions and may have them paused.
    string CompanionReply(string text)
    {
        if (text.Length>38) return null;
        if (CareRequest.RequestIs(CareRequest.Normalize(text),CareRequest.TiltPattern))
            return Choose("嗯……这样吗？","这样看你，和平时有点不一样。","……再歪一点？");
        string q=Regex.Replace(text,@"[\s，。！!？?、,.~～]+","");
        q=Regex.Replace(q,"^"+CompanionName.AddressPattern+@"?(?:请你|麻烦你|请|你能不能|可不可以|可以|能不能|要不|我们|咱们|你)?","");
        q=Regex.Replace(q,@"(?:好不好|好吗|可以吗|吧|呀|啦|嘛|吗|哦)$","");
        if (Regex.IsMatch(q,@"^我?(?:先|暂时|现在)?(?:不要|不用|别|不想|不许|不准)(?:再)?(?:提前)?(?:结束|退出|取消|停止)(?:这次|本次)?专注(?:模式|计时)?了?$"))
            return Choose("好，不打断你。","嗯，我会安静地陪着你。","嗯。继续做手边的事吧。");
        if (Regex.IsMatch(q,@"^我?(?:先|暂时|现在)?(?:不要|不用|别|不想|不许|不准)(?:再)?(?:戴上?帽子|放下帽子|(?:给我)?画一?(?:只|个)小?猫|牵牵?手|换个地方|散步|挪动|走动|过来|打扰我|启动专注|开始专注|坐下来|歪歪?头|转头|挥手|喝水|抱抱|摸摸?头)了?$"))
            return Choose("嗯，听你的。","好。先不做这件事。","嗯，知道了。");
        if (Regex.IsMatch(q,@"^(?:先|暂时|现在)?(?:别走|不要走|别离开|别走开|不要离开|陪陪我|留一下|别走远)(?:陪陪我|陪我一会儿?)?$"))
            return Choose("嗯。我在，慢慢来。","好。我陪你一会儿。","我在。不用急着说话。");
        if (Regex.IsMatch(q,@"^(?:先|暂时|现在)?(?:停下来|停一下|停一停|停下|停|别动|别散步了|不要散步|别乱跑|别走动了|不要动|别动了|不要动了|别走了)$"))
            return Choose("嗯，先歇一会儿。","好，听你的。","那就先停一停。");
        if (Regex.IsMatch(q,@"^(?:(?:过来|来|到)?(?:这边|这里|我这边|我身边|我旁边|我这里|这儿|旁边)(?:来)?|先|一起|过来)?(?:坐|坐坐|坐下|坐下来|坐一会儿?|陪我坐坐)$"))
            return Choose("嗯。一起坐一会儿吧。","好，给我留一点位置。","离你近一点，也好。");
        if (Regex.IsMatch(q,@"^(?:再|一起|想|帮我|先|请|陪我|去)?(?:去?(?:散散步|散步|走走|走一走|走两步|走一圈|散个步|出去走走)(?:一会儿?|一下|一小会儿?)?|(?:换一?个|挪个)(?:地方|位置|角落|座位)(?:散散步|散步|走一走|走走|坐坐|坐)?|(?:回到|回去|回|返回)(?:刚才的|原来的|之前的)?(?:出发点|原点|原位|位置|地方|那里|起点))$"))
            return "想换个位置，拖一下我就好。";
        if (Regex.IsMatch(q,@"^(?:先|再)?(?:把帽子(?:放下|放下来|摘下|摘下来)|(?:放下|摘下|脱下|摘掉|取下)帽子)$"))
            return Choose("好。让头发透透气。","嗯，露出头发也好。","那就先放下来吧。");
        if (Regex.IsMatch(q,@"^(?:先|再)?(?:把帽子(?:戴上|戴起来|拉起来)|(?:戴上|戴好|戴回|带上|拉上)帽子)$"))
            return Choose("嗯。这样暖和一点。","好，帽子里很安静。","那就戴上吧。");
        if (Regex.IsMatch(q,@"^(?:今天|先|安静地|静静地)?(?:陪我|陪着我|一起)(?:工作|上班|写作业|学习|加班|复习|读书|看书|写代码)(?:一会儿?|一下)?$"))
            return Choose("好。你忙，我陪着你。","嗯。我在，想说话就叫我。","一起吧。慢慢来。");
        return null;
    }

    string RestOpinion(string text, string previous)
    {
        if (OtherPerson(text) || !Has(text,"你觉得","你想让我","你希望","你怎么看","你说","要不要","还要继续吗","该不该","还是","好吗","好不好","可以吗","行吗")) return null;
        bool follow = Regex.IsMatch(text,@"^(?:那|嗯，)?(?:你觉得呢|你怎么看|你说呢|还要继续吗|要不要继续)[？?]?$") &&
            (Mood(previous)=="累" || Has(previous,"熬夜","通宵","加班"));
        if (!follow && !Has(text,"熬夜","通宵","要不要加班","该不该加班","继续加班","继续工作","要不要休息","该休息","该不该休息","还是休息","要不要睡","该睡")) return null;
        if (Has(text,"熬夜","通宵")) return Familiar ? Choose("我希望你今晚能早点睡。","我不赞成熬夜。会担心你。")
            : Choose("还是早点睡吧。","我觉得，不熬夜比较好。");
        return Familiar ? Choose("我希望你先歇一会儿。","我不想让你硬撑着。")
            : Choose("我觉得，先休息比较好。","先歇一会儿吧。");
    }
    string WorkReply(string t)
    {
        if (Has(t,"被批评","挨骂","被骂"))
            return Familiar ? Choose("那一定不好受。想说的话，我在听。","我想听听你当时的想法。") : Choose("很难受吧。","嗯。我听着。");
        if (Has(t,"做错了","出错了","犯错","搞砸了","做砸了","搞坏了","失败了","我很差","我好没用","我太笨","我不行","做不好"))
            return Familiar ? Choose("我不觉得一次做错，就说明你做不好。","愿意的话，我陪你再看一遍。")
                : Choose("可以再试一次。","嗯。哪里出错了？");
        if (Has(t,"催我","被催","改需求","又要改","返工","反复改","甲方","客户又","开不完的会","会议太多","会太多","一直开会","开了一天会"))
            return Choose("这样来来回回，很累吧。","辛苦了。先喘口气吧。");
        if (Has(t,"来不及","太多事","没时间","任务太多","工作量","忙不过来","忙死","忙疯","忙炸","事好多","忙了一天","被工作压","ddl","deadline","赶工期","好多事","忙得","焦头烂额","一堆事","好多任务","压力好大","压力很大","压力太大","压力有点大","工作压力","压力山大","压力大"))
            return Has(t,"怎么办","怎么做","给个建议","帮我想") ? "先看今天必须交的那件吧。其他的，晚一点再想。"
                : Familiar ? Choose("一下子来这么多事，很累吧。我陪你。","别一个人硬撑。可以慢慢跟我说。")
                : Choose("辛苦了。","先喘口气吧。");
        if (Has(t,"想辞职","想离职","不想干了","换工作","工作不开心","讨厌上班"))
            return Choose("是今天发生了什么，还是这样的感觉已经持续一阵子了？","听起来，你已经很累了。想先说说最消耗你的部分吗？");
        if (Has(t,"专注不了","集中不了","分心","走神","摸鱼","注意力不集中"))
            return Choose("我也会盯着书页发呆。先关掉一个不需要的窗口吧。","回到刚才那一行，先做五分钟。","别急着怪自己。是不是已经很久没休息了？");
        if (Has(t,"熬夜","通宵","还没下班","还得加班","又要加班","又加班","加班到","加班好累"))
            return Familiar ? Choose("我不想你一直撑着。先歇一会儿吧。","能留到明天的，就明天再做吧。","我陪你。别太晚了。")
                : Choose("辛苦了。别太晚。","嗯。记得歇一会儿。");
        return null;
    }

    static string AboutThePet(string t)
    {
        string q = Regex.Replace(t,@"[\s，。？！,.?!、]+","").ToLowerInvariant();
        if (Has(q,"能看到我","看得见我","看到我的屏幕","我的屏幕","读我的文件","监视我","看见我","偷看","我的摄像头","读我电脑","听见我说话"))
            return "我看不到你的屏幕，也听不到房间里的声音。你写下来的话，我才能读到。";
        if (Has(q,"你是ai","你是不是ai","你是个ai","你是一个ai","你是什么ai","你也是ai","你真的是ai","人工智能吗","你是人工智能","是不是人工智能","你是真人","你是真人类","你是人吗","你是人类","你是活人","你是机器人","你是个机器人","你是什么模型","什么语言模型","你用的什么模型","你用什么模型","你是chatgpt","你是程序","你是虚拟的","你到底是谁")
            || Regex.IsMatch(q,@"你(?:真的)?是(?:真的)?"+CompanionName.FullPattern)
            || Regex.IsMatch(q, @"^你.{0,7}(?:是|算)(?:个|一个|个真正的)?(?:ai|真人|活人|机器人|人类|人|程序)(?:吗|么|吧|嘛|对吗|还是.*)?$"))
            return "我是以"+CompanionName.Display+"为形象的虚拟桌宠。现在这句由本机的对话规则生成，没有真人在另一端。";
        if (Has(q,"你联网","能联网","你有联网","你在联网","你离线","你能上网","可以联网","你会联网","连着网","离线模式","你是离线","你在线吗","你是在线","会上传","发送到哪里","会发给谁"))
            return "这句是本机回复。我不能替你上网查资料。启用 AI 对话后，消息会发给你选的服务。";
        if (Has(q,"你有什么功能","你都会什么","你能做什么","你会什么","你能干嘛","你能干什么","你会做什么","你能帮我什么","你有什么用","你能做些什么"))
            return "我能陪你聊天、记下你告诉我的事，也会在工作间隙提醒你喝水和休息。不能替你操作电脑。";
        if (Has(q,"如何开启ai","怎么开ai","怎么启用ai","ai在哪里","ai在哪","怎么连接模型","怎么切换模型","怎么开启ai","如何联网","怎么联网"))
            return "打开桌宠的设置，可以在那里选择对话服务。";
        return null;
    }
    static string GreetingKey(string t)
    {
        if (t.Length > 60) return null;
        string q = Regex.Replace(t,@"[\s，。！!？?、,.~～]+","").ToLowerInvariant();
        if (!Regex.IsMatch(q,@"^(?:(?:"+CompanionName.AddressPattern+@"|rei|小绫|你好|您好|在吗|在不在|嗨|嘿|哈喽|哈啰|你好啊|hello|hi|hey|早|早安|早上好|晚上好|下午好|中午好|我回来啦|我回来了|回来啦|回来了|我回来|我来了|早啊|你好哇|早哇|好久不见|午安|睡醒了)[啊呀啦哇呢嘛哟]*){1,5}$")) return null;
        return q;
    }
    string WithName(string reply)
    {
        // Keep the initial pause in “嗯，秋禾。我在。” or “晚安，秋禾。”
        if (reply.StartsWith("嗯。",StringComparison.Ordinal)) return reply.Insert(1,"，"+state.Nick);
        if (reply.StartsWith("晚安。",StringComparison.Ordinal) || reply.StartsWith("早安。",StringComparison.Ordinal))
            return reply.Insert(2,"，"+state.Nick);
        return state.Nick+"，"+reply;
    }
    // Address only a few personal moments, and leave a pause between uses.
    // The display name is applied after generation, even with sharing disabled.
    string AddressReply(string input, string reply)
    {
        if (!Familiar || state.Nick.Length==0 || reply.Contains(state.Nick)) return reply;
        string t=Clean(input);
        if (GreetingKey(t)==null && !Regex.IsMatch(t,"^"+CompanionName.AddressPattern+@"?[，, ]*(?:晚安|我去睡了|我睡了|(?:我)?(?:今天)?(?:有点|好|很|太)?(?:累|难过|紧张|孤单)了?)[啊呀啦哦~～]*$"))
            return reply;
        for (int i=state.Lines.Count-1; i>=0 && i>=state.Lines.Count-6; i--) {
            ChatLine old=state.Lines[i];
            if (!old.IsUser && old.Time>Now.AddMinutes(-30) && old.Text.Contains(state.Nick)) return reply;
        }
        return WithName(reply);
    }
    string Greeting(string q)
    {
        string care = CareLine(Now);
        if (care != null) return care;
        if (Has(q,"早","睡醒")) return Familiar ? Choose("早。今天也一起吧。","早安。昨晚睡得好吗？","早安。一起吃早饭吧。") : Choose("早安。","嗯，早。","早。");
        if (q.Contains("回来")) return Familiar ? Choose("回来了啊。坐我旁边吧。","你回来了。我很高兴。","欢迎回来。今天辛苦了。") : Choose("欢迎回来。","你回来了。","欢迎回来。坐一会儿吧。");
        if (Has(q,"我来了","好久不见")) return Familiar ? Choose("回来了啊。坐我旁边吧。","你回来了。我很高兴。","欢迎回来。今天辛苦了。") : Choose("欢迎回来。","嗯。回来了啊。","又见面了。");
        if (Has(q,"中午","午安")) return Familiar ? Choose("午安。吃过饭了吗？","午安。一起歇一会儿吧。") : Choose("午安。","嗯。中午好。");
        if (q.Contains("下午")) return Familiar ? Choose("下午好。一起喝点水吧。","下午好。我在这里陪你。") : Choose("下午好。","嗯，下午好。");
        if (q.Contains("晚上")) return Familiar ? Choose("晚上好。今天过得怎么样？","晚上好。坐一会儿吧。","晚上好。今天辛苦了。") : Choose("晚上好。","嗯，晚上好。");
        if (Has(q,"在吗","在不在") || q=="丽" || q==CompanionName.Legacy || q=="rei" || q==CompanionName.Display)
            return Choose("嗯。我在。","怎么了？","什么事？");
        return Familiar ? Choose("嗯。又见面了。","我在。一起坐一会儿吧。","你好。今天过得好吗？") : Choose("你好。","嗯。你好。","我在。");
    }
    string LocalReply(string input, string learned)
    {
        string t = Clean(input);
        string last = state.Lines.Where(l=>l.IsUser).Select(l=>l.Text).LastOrDefault() ?? "";
        string mood = Mood(t);
        if (Has(t,"想自杀","不想活了","想结束生命","想伤害自己","活不下去","想去死"))
            return "我很担心你。请先远离可能伤害自己的东西，找能马上陪你的人。如果你现在可能伤害自己，请立刻联系当地急救。你现在安全吗？";
        string about = AboutThePet(t);
        if (about != null) return about;
        if (learned=="skip") return "嗯。这件事不会写进记忆里，聊天记录仍会保留。";
        if (learned=="forgot") return "嗯，已经从记忆里删掉那一条了。聊天记录还在。";
        if (learned=="plan") return "嗯。我把日期和安排记下了。";
        if (learned=="planChanged") return "好。按新的日期记下了。";
        if (learned=="planCancelled") return "嗯，那项安排已经从记忆里删掉了。";
        if (learned=="planUnclear") return "我没能对上这项安排。可以在「记忆」里选中它修改。";
        if (learned=="forgotName") return "好，称呼已经清空了。聊天记录还在。";
        if (learned=="unclear") return "我不确定是哪一条，先不删。可以在「记忆」里选中那一条。";
        if (learned=="full") return "自动记忆已经满了。可以到「记忆」里整理或手动添加。";
        if (learned=="sensitive") return "私人信息不用告诉我。我没有把它写进记忆，你可以删除这条聊天记录。";
        if (learned=="name+like") return "好，" + state.Nick + "。你的喜好，我也记住了。";
        if (learned=="name" || learned=="renamed") return "……" + state.Nick + "。以后就这样叫你。";
        if (learned=="saved") return "嗯。我把这件事写进记忆里了。";
        if (learned=="like" || learned=="corrected") {
            var m = state.Notes.Where(x=>x.Category=="喜好").OrderByDescending(x=>x.Time).FirstOrDefault();
            if (m != null) return "「" + Clip(m.Text,42) + "」。嗯，记住了。";
        }
        if (AsksName(t))
            return state.Nick.Length==0 ? "还不知道怎么称呼你。你想让我叫你什么？" :
                Choose("你是" + state.Nick + "。……我记得。",state.Nick+"。你告诉过我的。","嗯。"+state.Nick+"，对吧？");
        if (AsksDuration(t))
            return "我们在" + state.Met.ToString("yyyy 年 M 月 d 日") + "认识。今天是第 " + Days + " 天。";
        if(Has(t,"别忘记","别忘掉","不要忘记","不要忘掉")) return "嗯，我不会因为这句话删掉记忆。";
        if(Has(t,"你忘记","你忘掉","你是不是忘","你忘了") && Has(t,"喜欢","讨厌","喜好","生日","纪念日","爱喝","爱吃")) return Recall(t);
        if (Has(t,"忘掉","忘记","删除记忆","删掉记忆","清空聊天","清除记忆"))
            return "记忆页里可以单独删除每件事。对话记录也可以在聊天页清除。";
        if (Has(t,"我刚才说","我上一句","上一条我","刚才我说","上次聊了什么","刚刚我说","我刚刚说"))
            return last.Length == 0 ? "之前的消息没有留在这里。" :
                Sensitive(last) ? "上一条里可能有私人信息。我就不重复了。" : "你刚才说的是「" + Clip(last,90) + "」。";
        if (AsksMemory(t) || (FollowUpQuestion(t) && !AboutSomeoneElse(t) && SubjectFor(t) != "")) return Recall(t);
        if (Has(t,"你是谁","你叫什么","你名字","介绍自己","介绍一下你"))
            return Choose("我是"+CompanionName.Display+"。",CompanionName.Display+"。叫我丽就好。");
        if (CareRequest.Calling(t)) return Greeting("丽");
        string greeting = GreetingKey(t);
        if (greeting != null) return Greeting(greeting);
        string direct=CareRequest.Normalize(t);
        if (CareRequest.RequestIs(direct,CareRequest.GoodMorning)) return Greeting("早安");
        if (CareRequest.RequestIs(direct,CareRequest.Returned)) return Greeting("我回来了");
        if (CareRequest.RequestIs(direct,CareRequest.Giving))
            return Choose("给我的吗？谢谢。","……谢谢。我会好好收着。","礼物？谢谢。","这就是开心吗？");
        if (CareRequest.RequestIs(direct,CareRequest.Feeding))
            return Choose("谢谢。……还有一点温热。","给我的吗？","……好吃。要不要分你一半？");
        if (CareRequest.RequestIs(direct,CareRequest.Holding))
            return Choose("……握手。",LocalVoice.HandSpell,"你的手很暖。");
        if (CareRequest.RequestIs(direct,CareRequest.Patting))
            return Choose("……嗯。","嗯。很轻。","……很开心。");
        switch (CareRequest.Gesture(direct)) {
            case "wave": return Choose("嗯。我在这里。","看见我了吗？");
            case "smile": return Choose("……这样吗？","嗯。也想看你笑一笑。");
            case "heart": return Choose("……给你。","嗯。接住了？");
            case "stretch": return Choose("嗯。一起伸个懒腰吧。","你也放松一下肩膀吧。");
            case "hair": return Choose("嗯。头发有点乱。","……这边翘起来了。");
            case "pillow": return Choose("枕头很软。","嗯。抱着很安心。");
            case "aside": return Choose("嗯？那边吗？","……看到了。");
        }
        if (CareRequest.RequestIs(direct,CareRequest.Protect)) return "……我也会守护的。";
        if (JustListen(t)) return Choose("嗯。我听着。","好。你说。","我在听。慢慢说。");
        if (WantsQuiet(t)) return Choose("嗯。","好。","我在这里。");
        if (Regex.IsMatch(t,@"你(?:是不是|会不会|会|在|也会)?(?:担心|关心)我(?:吗|么|呢|吧)?[？?]?$"))
            return Familiar ? Choose("会。只是有时不知道该怎么说。","嗯。你的事，我会放在心上。")
                : Choose("嗯。有一点。","会的。");
        if (Has(t,"现在几点","几点了","现在的时间")) return "现在是 " + Now.ToString("HH:mm") + "。";
        if (Has(t,"今天几号","今天几月","今天星期","今天周几","今天是几号"))
            return "今天是 " + Now.ToString("M 月 d 日 dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN")) + "。";
        if (Has(t,"你在干嘛","你在做什么","在干什么","忙吗","你干嘛","看什么书"))
            return Familiar ? Choose("在看书。有一段，我想念给你听。","在想，你今天忙不忙。")
                : Choose("在看书。","刚读到有意思的一页。");
        if (Has(t,"你喜欢什么","你的爱好","喜欢吃什么","你喜欢吃","你爱吃"))
            return Choose("安静的地方，一本书，还有饭团。", "今天的话，想喝点温水，读完昨天那一页。");
        if (Has(t,"提醒我","叫我起床","设个闹钟","帮我定时","定闹钟"))
            return "我能按原来的间隔提醒你喝水和休息。这句话还不能设闹钟，重要的时间请另记一下。";
        if (!Has(t,"不想","不要","不许","别","不能","不喜欢")) {
            if (Has(t,"给你饭团","给你一个饭团","请你吃饭团","喂你饭团"))
                return Choose("谢谢。……还有一点温热。","啊，是饭团。要不要分你一半？","嗯。慢慢吃。");
            if (Has(t,"握住我的手","牵手","牵牵手","牵个手","牵一下手","握握手","牵我的手","牵着我"))
                return Choose("……嗯。把手给我吧。","嗯。牵一会儿吧。","我的手有一点凉。可以吗？");
            if (Has(t,"画只猫","画一只猫","画个猫","画个小猫","画一只小猫"))
                return Choose("嗯。画一只蜷着尾巴的小猫吧。","好，想画一只晒太阳的猫。","我来画小猫。你帮它取个名字，好吗？");
            if (Has(t,"送我一束花","送我花","送我一朵花","给我一朵花"))
                return Choose("挑了几朵小雏菊。给你。","希望它能让你今天开心一点。","嗯。把它们放在窗边吧。");
        }
        string companion = CompanionReply(t);
        if (companion!=null) return companion;
        if (mood!="" && OtherPerson(t)) {
            if (mood=="开心" || mood=="好些了") return "听到这样的消息，我也有点高兴。";
            return Choose("你很在意对方的感受呢。我听着。","嗯。如果不知道说什么，陪在身边也很好。");
        }
        var recent=state.Lines.LastOrDefault(x=>x.IsUser);
        if (recent == null || recent.Time <= Now.AddHours(-2)) last = "";
        string opinion = RestOpinion(t,last);
        if (opinion!=null) return opinion;
        string follow = FollowUp(t,last);
        if (follow != null) return follow;
        if (Has(t,"有个问题想问","有件事想说","能问你","可以问你","想跟你说","我想问问","想告诉你","我想问你"))
            return Choose("嗯。你说。","我在听，慢慢说。","好。想问什么？");
        if (Has(t,"你听到了吗","你在听吗","你听得懂","你懂吗","你明白吗","你懂我吗"))
            return Choose("我在听。还有些地方，我可能没听懂。","嗯，我在。你可以慢慢说。");
        if (CareRequest.RequestIs(direct,CareRequest.GoodNight) || Has(t,"晚安","去睡了","要睡了","睡觉去了","睡啦","先睡了","我睡了","睡觉了","该睡觉了","准备睡","睡觉去","睡了哦","我要睡觉"))
            return Familiar ? Choose("晚安。明天也想见到你。","晚安。剩下的事，明天再想吧。","晚安。今天能和你说话，我很高兴。")
                : Choose("晚安。","晚安。明天见。","嗯。晚安。");
        if (Has(t,"还没睡吗","你不睡吗","你困吗","还不睡","睡了吗"))
            return Choose("……还醒着。你也睡不着吗？","我在。等你把手里的事放下，就一起休息吧。","快了。要不要先说声晚安？");
        if (Has(t,"睡不着","失眠","睡不好","没睡好"))
            return Choose("脑子里还在想白天的事吗？","不用急着睡着。先把屏幕放远，闭一会儿眼。");
        string chat = SmallTalk(t);
        if (chat != null) return chat;
        string work = WorkReply(t);
        if (work != null) return work;
        if (Has(t,"不想上班","不想工作","不想干了","拖延","没动力","不想学习","没心思"))
            return Choose("今天先做五分钟。五分钟之后，再决定要不要继续。","先把最小的一件事拿出来。只做那一件。");
        if (mood=="好些了" || (Has(t,"好了","好一点","还好","缓过来了") && Mood(last)!=""))
            return "……那就好。慢一点也没关系。";
        if (mood=="累" && Has(t,"昨天","昨晚") && !Has(t,"今天","现在")) return "昨天辛苦了。今天缓过来一点了吗？";
        if (mood=="累") return Familiar ? Choose("先靠一会儿吧。我陪你。","我有点担心。先歇一会儿吧。","辛苦了。我把书放下，陪你坐一会儿。")
            : Choose("辛苦了。","先歇一会儿吧。","嗯。坐一会儿吧。");
        if (mood=="难过") return Familiar ? Choose("我陪你坐一会儿。","现在不想说的话，也没关系。我在。")
            : Choose("嗯。我听着。","不用勉强自己。");
        if (mood=="紧张") return Familiar ? Choose("我也有紧张的时候。一起慢慢来吧。","紧张也没关系。我陪着你。")
            : Choose("嗯。慢慢来。","不用急。先缓一缓。");
        if (mood=="烦") return Choose("嗯。我听着。","那就先放一放吧。");
        if (mood=="孤单" || Has(t,"陪陪我","抱抱我","陪我一会","陪我吧","陪我聊","聊聊天"))
            return Familiar ? Choose("我想陪你坐一会儿。","我在。不用特意找话说。") : Choose("嗯。我在。","好。一起坐一会儿吧。");
        if (mood=="开心") return Familiar ? Choose("你这么高兴，我也觉得很开心。","嗯。这样的日子，再多些就好了。")
            : Choose("嗯。那就好。","真好。");
        if (Has(t,"下班了","忙完了","做完了","搞定","结束了","完成了","终于好了","解决了","通过了","成功了"))
            return Familiar ? Choose("辛苦了。现在，一起歇一会儿吧。","做到了啊。我也很高兴。") : Choose("辛苦了。","嗯。做到了。");
        if (learned=="important") {
            if (Has(t,"猫","狗","我养了","我有一只")) return "嗯，我记住了。它平时喜欢挨着你坐吗？";
            if (Has(t,"生日","纪念日")) return "这是个特别的日子。嗯，我记住了。";
            if (Has(t,"面试","答辩","演讲","考试","汇报")) return "嗯，记下了。愿意的话，可以先在这里练一遍。";
            return Choose("嗯，这件事我记下了。","我记得了。以后想聊的话，我们可以接着说。");
        }
        if (Has(t,"加班","还在忙","好多工作","工作好多","赶工","赶稿","事情太多","任务好多","做不完","写不完","赶进度"))
            return Choose("还有多少是今天一定要做完的？","挑一件最要紧的先做。我陪你。","忙完这一小段，就起来走一走吧。");
        if (Has(t,"报错","故障","bug","卡住了","没思路","不知道怎么做","没想法"))
            return Choose("先从第一次出错的地方看。那之前改了什么？","把卡住的部分单独列出来。你原本希望它怎么做？");
        if (Has(t,"开工","开始工作","开始学习","要工作","去工作","写作业","专注一下","要忙了","先忙","上班了"))
            return Choose("嗯。先定一件想做完的事吧。","你忙吧。我去翻两页书。","……好。我在这里。");
        if (Has(t,"喝什么","喝点什么","喝啥","想喝点","推荐个饮料","想喝茶","想喝杯茶","想喝咖啡")) {
            string drink=Favourite(true,t);
            if (drink.Length>0) return Choose("你说过喜欢"+drink+"。今天还想喝吗？","要不要来杯"+drink+"？我记得你喜欢。");
            return Choose("温水怎么样？简单一点就好。","我想喝点温水。你呢？");
        }
        if (Has(t,"吃什么","吃点什么","吃啥","想吃点","饿了","好饿","肚子饿")) {
            string food=Favourite(false,t);
            if (food.Length>0) return Choose("要不要吃点"+food+"？我记得你喜欢。",food+"怎么样？你以前提过它。");
            return Choose("我想到饭团了。你想吃点热的吗？","有喜欢的小店吗？今天可以吃点熟悉的东西。");
        }
        if (Has(t,"饿了","吃饭","饭团","午饭","晚饭","早饭")) return Choose("吃点热的吧。桌上的事可以等一会儿。","我想到饭团了。你想吃什么？");
        if (Has(t,"喝水","喝了水","水喝","口渴")) return Choose("嗯。喝几口水，顺便放松一下肩膀。","你喝水的话，我也喝一点。");
        if (Has(t,"你想我吗","你会想我","想我了吗","想不想我","想我了没"))
            return Familiar ? Choose("嗯。有时会想，你什么时候回来。","你回来的时候，我很高兴。") : Choose("还不太明白。","还说不清。");
        if (Has(t,"你喜欢我","你喜不喜欢我","你爱我吗"))
            return Familiar ? Choose("嗯。我喜欢和你一起度过的时间。","你愿意来找我，我很高兴。") : Choose("我还不太清楚。","嗯。我愿意陪你。");
        if (Has(t,"喜欢你","爱你","你好可爱","真可爱","你好看","好漂亮","你好漂亮"))
            return Familiar ? "……谢谢。我也很喜欢这样陪着你。" : "……听到了。谢谢你告诉我。";
        if (Has(t,"谢谢","感谢","辛苦你了","多谢")) return Choose("不用谢。","嗯。能帮到你就好。","……我也很高兴。");
        if (Has(t,"再见","拜拜","回头见","明天见","先走了")) return Choose("嗯，下次见。","路上小心。","明天见。");
        if (Has(t,"还是","是啊","对呀","没错","嗯嗯","怎么办","不知道","说不清","就是","然后呢") || t=="嗯" || t=="对") {
            if (Mood(last)=="累") return "那先休息五分钟。剩下的事情，回来再想。";
            if (Has(last,"忙","工作","加班","做不完")) return "那就把要做的事写成一行。现在只看第一项。";
            if (Mood(last)!="") return "说不清也没关系。现在希望有人听你说，还是想一起想办法？";
            if (Has(last,"喜欢","口味","爱吃")) return "你是从什么时候开始喜欢它的？";
        }
        if (Has(t,"天气","下雨吗","几度","气温","查一下","搜索","最新消息","新闻","查一查"))
            return Has(t,"天气","下雨吗","几度","气温") ? "我看不到窗外的天气。出门前，记得看一眼预报。" : "我这里查不到最新的消息，不想随便猜。";
        if (Has(t,"帮我写","算一下","翻译","帮我做","帮我改","帮我看看"))
            return Choose("我还做不到这件事。愿意的话，我们可以先理理思路。","这件事我没把握。现在最难的是哪一步？");
        if (Question(t))
            return Choose("这个我还不太清楚。","我也没想明白。你是怎么想的？","……我不确定。可以再说一点吗？","我怕说错。你愿意讲讲为什么问这个吗？");
        if (t.Length < 4) return Choose("嗯。我听着。","……怎么了？","还有呢？");
        return Choose("嗯。我在听。","后来呢？","嗯，慢慢说。","我还不太明白。");
    }
}
