using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed partial class ChatStore
{
    // A subject is a search hint, never a saved answer. It lives only in this
    // conversation. Edits may keep the question, but always discard model replies.
    string recentSubject = "";
    DateTime subjectTime;
    int subjectGap;
    bool topicIntroduced;

    static bool AboutPreferences(string text)
    {
        return Has(text,"爱吃","爱喝","喜欢","偏好","喜好","讨厌","口味","爱好","最爱","偏爱");
    }
    static bool AsksMood(string text)
    {
        return !AboutSomeoneElse(text) && !Regex.IsMatch(text, @"(?:你|他|她|同事|朋友)(?:今天|现在|最近|昨天|的|累|心情|情绪)") &&
            (Question(text) || Has(text,"说说","还记得","告诉我","累不累")) &&
            Has(text,"心情","情绪","累不累","累吗","昨天怎么样","昨天怎么了");
    }
    static bool AboutSomeoneElse(string text)
    {
        return OtherPerson(text) || Regex.IsMatch(text, @"(?:你|他|她|朋友|同事|同学)(?:们|平时|最|比较|很|会|不)?(?:喜欢|爱吃|爱喝|最爱|讨厌|偏好|喜好|爱好)");
    }
    static bool AsksMemory(string text)
    {
        if (AsksPlan(text) || AsksMood(text)) return true;
        return !AboutSomeoneElse(text) && (Question(text) || Has(text,"告诉我","说说","还记得","回忆","来着")) &&
            (Has(text,"记得","记住了什么","记忆里","我说过","我的生日","昨天","昨晚","我的心情","重要的事",
                "记下了什么","我家猫","我家狗","我的猫","我的狗","我养的","我明天要","你还记不记得")
             || (text.Contains("我") && AboutPreferences(text)));
    }
    static bool AsksName(string text)
    {
        return Has(text,"我叫什么","我叫啥","我是谁","我的名字","我的昵称","怎么叫我","怎么称呼我","记得我的名","你叫我什么","你叫我啥");
    }
    static bool AsksDuration(string text)
    {
        return Has(text,"认识多久","认识几天","认识多少","哪天认识","什么时候认识","陪我多久","陪了我多久","在一起多久","认识了多久","认识了几天","认识了多少")
            || (text.Contains("相识") && Has(text,"多久","几天","多少天","哪天","什么时候","多长时间","天数"));
    }
    static bool FollowUpQuestion(string text)
    {
        return text.Length <= 32 && Has(text,"哪种","哪一种","哪款","哪个","哪一个","那种呢","这个呢","那个呢","它呢",
            "刚才那个","接着说","继续说","再说一遍","是什么来着","然后呢","还有呢","还记得吗","那我呢","那件事呢");
    }

    // Strip question scaffolding before matching. In particular, matching on
    // “喜欢”, “记得” or a single arbitrary character would expose unrelated notes.
    static readonly Regex TopicBreaks = new Regex(
        @"[^\p{L}\p{N}]+|绫波丽|凌波丽|小丽|我们|咱们|我家|以前|之前|平时|最近|刚才|刚刚|刚说|上次|原来|现在|今天|今晚|早上|下午|晚上|昨天|昨晚|一般|通常|一直|曾经|小时候|" +
        @"还记不记得|记不记得|还记得|记得|记住了|记下了|记忆里|说过|提过|知道|忘记|忘掉|告诉|关于|说说|聊聊|聊一聊|谈谈|想聊|聊到|说到|提到|换个话题|接着说|继续说|再说一遍|然后呢|" +
        @"什么样|什么|哪一?[种个款杯本只]|哪天|几月|几号|哪些|啥|那种|那个|这个|那件事|有没有|是不是|怎么|叫什么|名字|最爱|特别|比较|最|喜不喜欢|不喜欢|喜欢|偏爱|讨厌|口味|喜好|爱好|偏好|" +
        @"来着|推荐|适合|一点|一杯|一件事|一下|一种|一只|一壶|[我你它的了呢嘛吗吧呀啊还又也那就想是有会来在和很更请说叫爱喝吃点杯]");
    static string SubjectOf(string text)
    {
        string[] parts = TopicBreaks.Split(text);
        string term = parts.Where(t => t.Length >= 2 || Has(t,"茶","书","猫","狗","歌","花"))
            .OrderByDescending(t => t.Length).FirstOrDefault();
        if (term == "泡茶" || term == "品茶" || term == "茶馆" || term == "买茶") return "茶";
        if (term == "听音乐" || term == "听歌") return "音乐";
        if (term == "看书" || term == "读书") return "书";
        if (term == "明天要做" || term == "明天要干" || term == "明天要" || term == "明天") return "明天";
        if (term != null) return term;
        // A specific but unfamiliar one-character item (e.g. “梨”) must not
        // silently turn a yes/no question into a request for all preferences.
        if (AboutPreferences(text) && !Has(text,"什么","哪","啥")) {
            string item = parts.LastOrDefault(t => t.Length == 1);
            if (item != null) return item;
        }
        if (text.Contains("喝")) return "饮料";
        if (text.Contains("吃")) return "食物";
        return "";
    }
    string SubjectFor(string text)
    {
        string term = SubjectOf(text);
        bool follow = FollowUpQuestion(text) || (AboutPreferences(text) &&
            (topicIntroduced || Has(text,"那我","刚才","其中","呢")));
        if (follow && recentSubject != "" && subjectGap <= 3 && subjectTime > Now.AddHours(-2)) {
            if (term.Length == 0) return recentSubject;
            if (term == "饮料" && Regex.IsMatch(recentSubject, TeaWords + "|" + CoffeeWords)) return recentSubject;
        }
        return term;
    }
    void TrackSubject(string text)
    {
        if (text.Length > 160 || Sensitive(text) || AboutSomeoneElse(text)) { recentSubject = ""; return; }
        string term = SubjectOf(text);
        if ((term.Length == 0 && (AboutPreferences(text) || FollowUpQuestion(text))) ||
            Regex.IsMatch(text, @"^(?:嗯+|好啊?|好的|对呀?|是的|知道了|然后|继续|没错|谢谢)[。！!，,~～]*$")) {
            subjectGap++;
            return;
        }
        // A greeting, nickname change or mood update isn't a topic constraint
        // on the next general “我喜欢什么”. Only carry an actual topic cue.
        topicIntroduced = Has(text,"聊","谈谈","说到","提到","关于","推荐") ||
            (!AboutPreferences(text) && Has(text,"喝","吃","茶","咖啡"));
        recentSubject = topicIntroduced || Has(text,"说说","记得","喜欢","喜好","偏好","讨厌") ? term : "";
        subjectTime = Now;
        subjectGap = 0;
    }

    const string TeaWords = "茶|乌龙|龙井|普洱|铁观音|大红袍|碧螺春|毛尖";
    const string CoffeeWords = "咖啡|拿铁|美式|卡布奇诺|摩卡|冷萃";
    static string TopicPattern(string subject)
    {
        switch (subject) {
            case "茶": case "茶叶": case "茶饮": return TeaWords;
            case "咖啡": return CoffeeWords;
            case "饮料": case "饮品": case "饮水":
                return TeaWords + "|" + CoffeeWords + "|喝|牛奶|可可|果汁|汽水|可乐|豆浆|酸奶|柠檬水|温水";
            case "食物": case "美食": case "饭菜":
                return "吃|饭|面包|饺子|火锅|蛋糕|饼干|巧克力|水果|草莓|苹果|葡萄|橘子|橙子|寿司|拉面|米粉|三明治|土豆|糕";
            case "颜色": case "色彩": return "颜色|色彩|[红橙黄绿青蓝紫黑白灰粉棕靛]色|浅蓝|深蓝|淡紫";
            case "宠物": return "宠物|猫|狗";
            case "猫咪": case "小猫": return "猫";
            case "小狗": case "狗狗": return "狗";
            case "书": case "书籍": case "阅读": return "书|阅读|小说|散文|诗集|漫画";
            case "音乐": case "歌": case "歌曲": return "音乐|歌|乐曲|摇滚|爵士|民谣|钢琴";
            case "天气": return "天气|雨天|晴天|阴天|雪天|下雨|下雪";
            case "运动": return "运动|跑步|游泳|骑行|羽毛球|篮球|足球|网球|爬山";
            default: return Regex.Escape(subject);
        }
    }

    static readonly Regex Clauses = new Regex(@"[。！？!?，,；;、\r\n]+");
    IEnumerable<MemoryEntry> MemoryParts()
    {
        // User-entered profile preferences can contain several unrelated facts.
        // Split only for lookup; neither the note nor its ID/date is rewritten.
        foreach (MemoryEntry note in state.Notes) {
            if (note.Category == "安排" || note.Category == "心情") continue;
            foreach (string part in Clauses.Split(note.Text)) {
                string value = part.Trim();
                if (value.Length != 0)
                    yield return new MemoryEntry { Category=note.Category, Text=value, Time=note.Time };
            }
        }
        foreach (string part in Clauses.Split(state.Preferences)) {
            string value = part.Trim();
            if (value.Length != 0) yield return new MemoryEntry { Category="喜好", Text=value };
        }
    }

    // Scan the live store before applying any limit. Rank an explicit mention
    // ahead of a related category, using recency only to break ties.
    List<MemoryEntry> Related(string text, string subject)
    {
        if (AsksPlan(text)) return RelatedPlans(text);
        bool taste = AboutPreferences(text);
        bool dislike = Has(text,"讨厌","不喜欢","不爱吃","不爱喝");
        bool confirm = Has(text,"吗","是不是","喜不喜欢","？","?") && !Has(text,"什么","哪","啥");
        bool yesterday = Has(text,"昨天","昨晚");
        bool mood = AsksMood(text);
        DateTime day = Now.Date.AddDays(yesterday ? -1 : 0);
        bool important = Has(text,"重要的事","让我记","让你记");
        if (mood) {
            string feeling = MoodOn(day);
            if (feeling == "") return new List<MemoryEntry>();
            return new List<MemoryEntry> { new MemoryEntry { Category="心情", Text=(yesterday ? "昨天" : "今天") + feeling } };
        }
        if (important && subject == "重要") subject = "";
        if (subject.Length == 0 && !AsksMemory(text)) return new List<MemoryEntry>();
        if (subject.Length == 0 && !taste && !important && !yesterday) return new List<MemoryEntry>();
        var pattern = new Regex(TopicPattern(subject), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var matches = MemoryParts().Where(m => {
            if (yesterday && m.Time.Date != day) return false;
            if (important && m.Category != "重要的事") return false;
            if (taste) {
                if (m.Category != "喜好" && !AboutPreferences(m.Text) && (subject == "" || m.Category != "其他")) return false;
                bool direct = confirm && subject.Length > 0 && PreferenceKey(m.Text).Equals(subject, StringComparison.OrdinalIgnoreCase);
                if (!direct && dislike != Has(m.Text,"不喜欢","讨厌","不爱喝","不爱吃","不再喜欢")) return false;
            }
            if (subject.Length == 1 && !Has(subject,"茶","书","猫","狗","歌","花"))
                return PreferenceKey(m.Text).Equals(subject, StringComparison.OrdinalIgnoreCase);
            return pattern.IsMatch(m.Text);
        });
        return matches.Where(m => !Sensitive(m.Text))
            .OrderByDescending(m => m.Text.IndexOf(subject, StringComparison.OrdinalIgnoreCase) >= 0)
            .ThenByDescending(m => m.Time).GroupBy(m => m.Text).Select(g => g.First()).Take(2).ToList();
    }
}
