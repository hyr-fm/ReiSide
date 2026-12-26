using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed partial class ChatStore
{
    // The editable note is the only schedule. Resolve relative dates on input,
    // never on startup. A calendar date must not move with a UTC conversion.
    const string DayFormat = "yyyy年M月d日";
    sealed class Plan
    {
        public DateTime Day;
        public string Time, Title;
        public string Description {
            get { return Day.ToString(DayFormat, CultureInfo.InvariantCulture) + " " +
                (Time == "" ? "" : Time + " ") + Title; }
        }
        public DateTime From {
            get {
                switch (Time) {
                    case "清晨": case "早晨": case "早上": return Day.AddHours(7);
                    case "上午": return Day.AddHours(9);
                    case "中午": return Day.AddHours(12);
                    case "下午": return Day.AddHours(13);
                    case "傍晚": return Day.AddHours(17);
                    case "晚上": return Day.AddHours(18);
                    case "": return Day.AddHours(7);
                    default: return Day + TimeSpan.ParseExact(Time, @"hh\:mm", CultureInfo.InvariantCulture);
                }
            }
        }
    }

    static readonly Regex CalendarDay = new Regex(
        @"大后天|后天|明天|今天|昨天|前天|(?:下下|下|本|这)?(?:周|星期)[一二三四五六日天]|" +
        @"(?<![0-9])(?:(?<y>[0-9]{4})年)?(?<m>[0-9]{1,2})月(?<d>[0-9]{1,2})[日号]|" +
        @"(?<![0-9])(?<y>[0-9]{4})[-/](?<m>[0-9]{1,2})[-/](?<d>[0-9]{1,2})(?![0-9])");
    static DateTime? ResolveDay(Match date, DateTime today)
    {
        string value = date.Value;
        if (value == "前天") return today.AddDays(-2);
        if (value == "昨天") return today.AddDays(-1);
        if (value == "今天") return today;
        if (value == "明天") return today.AddDays(1);
        if (value == "后天") return today.AddDays(2);
        if (value == "大后天") return today.AddDays(3);
        if (Has(value, "周", "星期")) {
            int weekday = "一二三四五六日".IndexOf(value.Replace('天','日').Last());
            int offset = weekday - ((int)today.DayOfWeek + 6) % 7;
            if (value.StartsWith("下")) offset += value.StartsWith("下下") ? 14 : 7;
            else if (offset < 0 && !Has(value,"本","这")) offset += 7;
            return today.AddDays(offset);
        }
        int year;
        bool implicitYear = !int.TryParse(date.Groups["y"].Value, out year);
        if (implicitYear) year = today.Year;
        int month = int.Parse(date.Groups["m"].Value), day = int.Parse(date.Groups["d"].Value);
        if (implicitYear && (month < today.Month || month == today.Month && day < today.Day)) year++;
        if (year < 2000 || year > 9999 || month < 1 || month > 12 ||
            day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
        return new DateTime(year, month, day);
    }

    const string PartOfDay = "清晨|早晨|早上|上午|中午|下午|傍晚|晚上";
    static readonly Regex ClockPart = new Regex(@"^(?<period>" + PartOfDay + @")?(?:" +
        @"(?<h>[0-9]{1,2})[:：](?<min>[0-9]{2})|" +
        @"(?<h>[0-9]{1,2}|十[一二]?|[一二两三四五六七八九])点(?:(?<half>半)|(?<min>[0-9]{1,2})分|整)?)?");
    static bool ReadTime(ref string rest, out string time)
    {
        Match match = ClockPart.Match(rest);
        rest = rest.Substring(match.Length);
        time = match.Groups["period"].Value;
        if (Regex.IsMatch(rest, @"^(?:[0-9零一二两三四五六七八九十]+(?:点|分|[:：])|"+PartOfDay+@")")) return false;
        string h = match.Groups["h"].Value;
        if (h == "") return true;
        int hour, minute;
        if (!int.TryParse(h, out hour)) hour = Array.IndexOf(
            new[]{"","一","二","三","四","五","六","七","八","九","十","十一","十二"}, h.Replace('两','二'));
        if (!int.TryParse(match.Groups["min"].Value, out minute)) minute = match.Groups["half"].Success ? 30 : 0;
        if (time == "下午" || time == "晚上" || time == "傍晚" || time == "中午" && hour < 6) {
            if (hour < 12) hour += 12;
        }
        if (hour < 0 || hour > 23 || minute > 59) return false;
        time = new TimeSpan(hour, minute, 0).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        return true;
    }

    const string Activities = "面试|考试|答辩|开会|会议|汇报|演讲|出差|约会|交稿|发布|搬家|旅行|比赛|复查|体检|复诊|看牙|手术|培训|报到|上课|上班|出发|出行|聚会|见面|演出|签约|预约|交作业|交报告|交论文|毕业典礼";
    static bool UnsafePlan(string text)
    {
        return text.Length > 90 || Sensitive(text) || Question(text) || OtherPerson(text) ||
            Has(text, "如果","可能","也许","假如","比如","假设","要是","举例","听说","别人","希望","打算不",
                "不确定","不一定","或许","据说","提醒我","闹钟","别记","不要记","取消","不用","不去","不想",
                "不需要","没有","已经","结束了","不会","“","”","「","」","\"","\r","\n","他说","她说","你说","例如",
                "要不要","会不会","几点","几号","哪日","何时","有没有","是否");
    }
    static Plan ParsePlan(string text, DateTime today, bool explicitNote)
    {
        text = Clean(text);
        if (UnsafePlan(text)) return null;
        string s = Regex.Replace(text, @"\s+", "");
        var days = CalendarDay.Matches(s);
        if (days.Count != 1) return null;
        var date = days[0];
        var day = ResolveDay(date, today);
        if (!day.HasValue) return null;
        string left = s.Substring(0, date.Index);
        string rest = s.Substring(date.Index + date.Length).TrimStart('，',',');
        if (left == "" && rest.StartsWith("我") && !OtherPerson(rest)) {
            left = rest.StartsWith("我们") ? "我们" : "我";
            rest = rest.Substring(left.Length);
        }
        string time;
        if (!ReadTime(ref rest, out time)) return null;

        // Require a first-person statement or a recognisable activity. A bare
        // date, a question or a quoted plan is not permission to schedule it.
        bool intent = Regex.IsMatch(left + rest, @"^(?:我们?要|要去|要参加|要交|要做|(?:我们?)?(?:计划|打算|准备|得去|有一场|去参加))");
        string title;
        if (Regex.IsMatch(left, @"^(?:我们?)?(?:要在?|会|在|将于|计划在?|打算在?|准备)?$"))
            title = Regex.Replace(rest, @"^(?:我们?)?还?(?:打算|计划|准备|需要|得|要|会(?!议))?(?:去?参加|有一?场|有一?个|有)?", "");
        else if (rest == "" && Regex.IsMatch(left, @"(?:定在|安排在|是在|在)$"))
            title = Regex.Replace(Regex.Replace(left, @"(?:定在|安排在|是在|在)$", ""), @"^我(?:的)?", "");
        else return null;
        title = title.TrimEnd('了','呢','哦');
        if (Regex.IsMatch(title, @"^去(?:" + Activities + @")$")) title = title.Substring(1);
        if (title.Length < 2 || title.Length > 36 || OtherPerson(title) ||
            Regex.IsMatch(title, @"^(?:你|他|她|别人|不|别|想|没|取消|可能|如果|万一|希望)|[，,。；;！!]|改到|改成|推迟|延期|提前到|改为|还是|或者|不参加|去不了")) return null;
        if (!explicitNote && !intent && !Regex.IsMatch(title, Activities)) return null;
        return new Plan { Day=day.Value, Time=time, Title=title };
    }

    static DateTime? PlanDate(MemoryEntry m)
    {
        int split = m.Text.IndexOf(' ');
        DateTime day;
        return m.Category == "安排" && split > 0 &&
            DateTime.TryParseExact(m.Text.Substring(0,split), DayFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out day) ? day : (DateTime?)null;
    }

    static Plan ReadPlan(MemoryEntry m)
    {
        DateTime? day = PlanDate(m);
        if (!day.HasValue || Sensitive(m.Text)) return null;
        string[] words = m.Text.Split(' ');
        if (words.Length < 2 || words.Length > 3) return null;
        string time = words.Length == 3 ? words[1] : "";
        if (time != "" && !Regex.IsMatch(time, @"^(?:" + PartOfDay + @"|(?:[01][0-9]|2[0-3]):[0-5][0-9])$")) return null;
        return new Plan { Day=day.Value, Time=time, Title=words.Last() };
    }

    // Select exactly one live note before changing anything. A second date
    // alone can mean another appointment, so it never replaces the first.
    IEnumerable<MemoryEntry> PlansFor(string target, DateTime today)
    {
        var dates = CalendarDay.Matches(target);
        if (dates.Count > 1) yield break;
        DateTime? day = dates.Count == 0 ? null : ResolveDay(dates[0], today);
        if (dates.Count == 1 && !day.HasValue) yield break;
        string time = "", topic = target;
        if (day.HasValue) {
            int end = dates[0].Index + dates[0].Length;
            string tail = target.Substring(end).Trim();
            if (!ReadTime(ref tail, out time)) yield break;
            topic = target.Substring(0,dates[0].Index) + tail;
        }
        topic = Regex.Replace(topic, @"^(?:我|把|那场|这场|的|那次|那件事|安排|时间|要|去|参加)+|(?:的安排|的时间|时间|的日期|日期)$", "");
        foreach (var m in state.Notes) {
            var plan = ReadPlan(m);
            if (plan != null && (day.HasValue ? plan.Day == day : plan.Day >= today) && (time == "" || time == plan.Time) &&
                (topic == "" || topic.Length >= 2 && plan.Title.Contains(topic))) yield return m;
        }
    }

    static readonly Regex Reschedule = new Regex(
        @"^(?:(?:不对|我?说错了|记错了|更正一下)[，,]?)?(?<target>.*?)(?:(?:改到|改成|改为|改在|推迟到|延到|延期到|提前到|挪到|换到)(?:了)?|不是(?<old>.+?)(?:[，,]而?是|而是))(?<new>.+?)了?$");
    static readonly Regex CancelPlan = new Regex(@"^(?:(?:请|帮我)?取消(?<what>.+?)|(?<what>.+?)取消)了?$");
    static bool PlanEditRequest(string text)
    {
        if (text.Length > 90 || Question(text)) return false;
        return CancelPlan.IsMatch(text) && Regex.IsMatch(text, Activities) ||
            CalendarDay.IsMatch(text) && Reschedule.IsMatch(text);
    }
    string ChangePlan(string text, DateTime today)
    {
        if (text.Length > 90) return null;
        var change = Reschedule.Match(text);
        var cancel = CancelPlan.Match(text);
        if (!change.Success && !cancel.Success) return null;
        string target = (cancel.Success ? cancel.Groups["what"].Value :
            change.Groups["target"].Value + change.Groups["old"].Value).Trim('，',',',' ');
        if (change.Success && !CalendarDay.IsMatch(change.Groups["new"].Value)) return null;
        if (OtherPerson(target) || Has(text,"别","不要","如果","可能","假设","比如","他说","她说","“","”","「","」","不想")) return null;
        var matches = PlansFor(target, today).Take(2).ToList();
        if (matches.Count != 1) return matches.Count == 0 && !change.Success ? null : "planUnclear";
        var note = matches[0];
        if (cancel.Success) { state.Notes.Remove(note); return "planCancelled"; }

        var plan = ReadPlan(note);
        string value = change.Groups["new"].Value.Trim();
        Match date = CalendarDay.Match(value);
        var day = ResolveDay(date, today);
        string rest = value.Substring(date.Index + date.Length).Trim(), time;
        if (date.Index != 0 || !day.HasValue || day.Value < today || !ReadTime(ref rest, out time) ||
            rest != "" && rest != plan.Title) return "planUnclear";
        if (time != "") plan.Time = time;
        if (plan.Day != day.Value) note.Mentioned = false;
        plan.Day = day.Value;
        note.Text = plan.Description;
        return "planChanged";
    }

    static bool AsksPlan(string text)
    {
        if (AboutSomeoneElse(text) || AboutPreferences(text) || AsksMood(text) ||
            Regex.IsMatch(text, @"(?:你|他|她|同事|同学|朋友)(?:的|明天|今天|后天|有|要|打算|准备)")) return false;
        bool dated = CalendarDay.IsMatch(text);
        if (Has(text,"安排","计划","日程","行程"))
            return Has(text,"记得","说说","告诉我","有什么","有哪些","有啥","安排呢","是什么","有没有","哪天","几号","几点","什么时候","如何安排") ||
                (dated || text.Contains("我的")) && Has(text,"?","？","吗");
        if (dated && (Has(text,"要做什么","要干什么","要去哪","要忙什么","要做啥") ||
            Regex.IsMatch(text, @"有(?:什么|啥)(?:事[情儿]?|要做的事)?[呢吗？?。]*$"))) return true;
        return Regex.IsMatch(text,Activities) && (Has(text,"几点","几号","何时","哪天","什么时候","记得","还记不记得") ||
            dated && Has(text,"吗","是不是","有没有","?","？"));
    }
    List<MemoryEntry> RelatedPlans(string text)
    {
        var dates = CalendarDay.Matches(text);
        if (dates.Count > 1 || dates.Count == 0 && Has(text,"上周","本周","下周","上个月","下个月","周末"))
            return new List<MemoryEntry>();
        DateTime today = Now.Date;
        DateTime? day = dates.Count == 1 ? ResolveDay(dates[0], today) : null;
        if (dates.Count == 1 && !day.HasValue) return new List<MemoryEntry>();
        string topic = Regex.Match(text, Activities).Value;
        return state.Notes.Select(m => new { Note=m, Plan=ReadPlan(m) })
            .Where(x => x.Plan != null && (day.HasValue ? x.Plan.Day == day : x.Plan.Day >= today) &&
                (topic == "" || x.Plan.Title.Contains(topic)))
            .OrderBy(x => x.Plan.From).Select(x => x.Note).Take(2).ToList();
    }

    // Chat greetings and the desktop compete for the same single mention.
    // No queued text survives an edit, deletion, reset or sharing change.
    Func<bool> careEnabled = () => true;
    public void ConnectCare(Life life)
    {
        careEnabled = () => life.Talk > 0 && !life.Napping && !life.Focusing;
        life.Care = this;
    }
    string CareLine(DateTime now)
    {
        Plan unused;
        return CareLine(now, out unused);
    }
    string CareLine(DateTime now, out Plan appointment)
    {
        appointment = null;
        if (!careEnabled() || now.Hour < 7 || now.Hour >= 22) return null;
        var due = state.Notes.Where(m => !m.Mentioned && PlanDate(m) == now.Date)
            .Select(m => new { Note=m, Plan=ReadPlan(m) })
            .Where(x => x.Plan != null && x.Plan.From <= now)
            .OrderBy(x => x.Plan.From).FirstOrDefault();
        if (due != null) {
            due.Note.Mentioned = true;
            appointment = due.Plan;
            string title = Clip(due.Plan.Title,14);
            if (due.Plan.Time != "" && now >= due.Plan.From.AddHours(2))
                return "「" + title + "」是今天吧。想聊的话，我在。";
            if (Regex.IsMatch(title,@"^(?:去|开会|出差|搬家|出发|交|上班|上课|参加|做|看牙)"))
                return "你说今天要" + title + "。愿一切顺利。";
            return "今天的" + title + "，我还记得。愿一切顺利。";
        }
        var yesterday = MoodNote(now.Date.AddDays(-1));
        if (yesterday == null || yesterday.Mentioned || yesterday.Time < now.AddHours(-36) ||
            MoodNote(now.Date) != null) return null;
        string feeling = Mood(yesterday.Text);
        if (feeling != "累" && feeling != "难过" && feeling != "紧张") return null;
        yesterday.Mentioned = true;
        return "昨天你说有点" + feeling + "。今天好些了吗？";
    }
}
