using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// Only snapshots of these records leave the store. The UI never holds the live lists.
internal sealed class ChatLine
{
    public DateTime Time;
    public bool IsUser;
    public string Text;
}
internal sealed class MemoryEntry
{
    public string Id, Category, Text;
    public DateTime Time;
    public bool Mentioned;
}
internal sealed class DiaryEntry
{
    public DateTime Date;
    public string Text;
}

internal sealed partial class ChatStore
{
    sealed class Day
    {
        public DateTime Date;
        public int Pat, Touch, Eat, Drink, Talk, Nap, Read, Drawing;
        public int Walk = 0; // Read the historical counter from older diaries.
        public string Edited;
    }
    sealed class State
    {
        public int Schema;
        public DateTime Met;
        public bool Introduced, Online, Share;
        public bool Proactive;
        public int DailyLimit = 3, ProactiveUsed;
        public string ProactiveDay = "";
        public string Nick = "", Preferences = "", Provider = "DeepSeek";
        public string Endpoint = DefaultEndpoint("DeepSeek"), Model = DefaultModel("DeepSeek"), Key = "";
        public string RemovedDate = "";
        public List<ChatLine> Lines = new List<ChatLine>();
        public List<MemoryEntry> Notes = new List<MemoryEntry>();
        public List<Day> Journal = new List<Day>();
        public Dictionary<string,string> Ui = new Dictionary<string,string>();
    }

    readonly object sync = new object();
    readonly string folder, file, mirror;
    State state;
    bool dirty;
    string status = "离线陪伴";
    double affection;
    public event Action ResetOccurred;
    readonly Func<DateTime> clock;
    DateTime Now { get { return clock(); } }
    public ChatStore(string folder) : this(folder, () => DateTime.Now) { }
    public ChatStore(string folder, Func<DateTime> clock)
    {
        this.clock = clock;
        this.folder = Path.GetFullPath(folder);
        file = Path.Combine(this.folder, "chat.json");
        mirror = Path.Combine(this.folder, "chat.bak");
        state = Load(file);
        if (state == null) {
            state = Load(mirror);
            if (state != null) {
                state.Online = false;
                dirty = true;
                status = "已从本地备份恢复，请重新确认在线设置。";
            } else {
                state = Fresh();
                if (File.Exists(file) || File.Exists(mirror))
                    status = "原记录无法读取，已切回离线。";
            }
        }
        if (state.Online && !ValidSavedConfiguration()) {
            state.Online = false;
            dirty = true;
            status = "在线配置需要重新确认，已切回离线。";
        } else if (state.Online) status = state.Provider + " · 已启用";
        if (!state.Online) state.Proactive = state.Share = false;
    }

    State Fresh() { return new State { Schema = 1, Met = Now.Date }; }
    static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer { MaxJsonLength = 48 * 1024 * 1024, RecursionLimit = 25 };
    }
    static DateTime LocalDate(DateTime value)
    {
        return value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
    }
    static State Load(string path)
    {
        try {
            if (!File.Exists(path) || new FileInfo(path).Length > 64L * 1024 * 1024) return null;
            State s = Json().Deserialize<State>(File.ReadAllText(path, Encoding.UTF8));
            if (s == null || s.Schema != 1 || s.Met.Year < 2000 || s.Lines == null ||
                s.Notes == null || s.Journal == null || s.Ui == null || s.Nick == null ||
                s.Preferences == null || s.Provider == null || s.Model == null ||
                s.Endpoint == null || s.Key == null) return null;
            s.Met = LocalDate(s.Met).Date;
            if (s.DailyLimit < 0 || s.DailyLimit > MaxDailyLimit || s.ProactiveUsed < 0) {
                s.Proactive = false;
                s.DailyLimit = 0;
                s.ProactiveUsed = MaxDailyLimit;
            }
            foreach (ChatLine l in s.Lines) {
                if (l == null || l.Text == null) return null;
                l.Time = LocalDate(l.Time);
            }
            foreach (MemoryEntry m in s.Notes) {
                if (m == null || m.Category == null || string.IsNullOrEmpty(m.Id) || m.Text == null) return null;
                m.Time = LocalDate(m.Time);
            }
            foreach (Day d in s.Journal) {
                if (d == null || d.Date.Year < 2000) return null;
                d.Date = LocalDate(d.Date).Date;
            }
            return s;
        } catch (Exception) { return null; }
    }
    static void Replace(string target, byte[] content)
    {
        string tmp = target + ".tmp";
        try {
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) {
                f.Write(content, 0, content.Length);
                f.Flush(true);
            }
            if (File.Exists(target)) File.Replace(tmp, target, null);
            else File.Move(tmp, target);
        } finally {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
    // Both files contain the SAME snapshot, so a deleted memory or key cannot come
    // back from the previous generation when recovering a damaged primary file.
    void Commit(bool required)
    {
        dirty = true;
        try {
            Directory.CreateDirectory(folder);
            byte[] content = Encoding.UTF8.GetBytes(Json().Serialize(state));
            Replace(file, content);
            Replace(mirror, content);
            dirty = false;
        } catch (Exception) {
            status = "无法写入本机记录，请检查文件夹权限或磁盘空间。";
            if (required) throw new InvalidOperationException(status);
        }
    }
    public void Flush() { lock (sync) { if (dirty) Commit(false); } }
    public string Nickname { get { lock (sync) return state.Nick; } }
    public string Preferences { get { lock (sync) return state.Preferences; } }
    public bool FirstRun { get { lock (sync) return !state.Introduced; } }
    public DateTime MetDate { get { lock (sync) return state.Met; } }
    public int Days { get { lock (sync) return Math.Max(1, (Now.Date - state.Met).Days + 1); } }
    public string LastStatus { get { lock (sync) return status; } }
    public double Affection
    {
        get { lock (sync) return affection; }
        set { lock (sync) affection = double.IsNaN(value) ? 0 : Math.Min(100, Math.Max(0, value)); }
    }
    public List<ChatLine> History
    {
        get { lock (sync) return state.Lines.Select(l => new ChatLine { Text=l.Text, Time=l.Time, IsUser=l.IsUser }).ToList(); }
    }
    public List<MemoryEntry> Memories
    {
        get {
            lock (sync) return state.Notes.OrderByDescending(m => m.Time).Select(m =>
                new MemoryEntry { Id=m.Id, Text=m.Text, Category=m.Category, Time=m.Time, Mentioned=m.Mentioned }).ToList();
        }
    }
    public List<DiaryEntry> Diary
    {
        get {
            lock (sync) return state.Journal.OrderByDescending(d => d.Date).Select(d =>
                new DiaryEntry { Date=d.Date, Text=d.Edited ?? Narrative(d) }).ToList();
        }
    }

    static string Check(string text, int max, string field, bool allowEmpty)
    {
        string result = (text ?? "").Trim();
        if (!allowEmpty && result.Length == 0) throw new InvalidOperationException(field + "不能为空。");
        if (result.Length > max) throw new InvalidOperationException(field + "请控制在 " + max + " 字以内。");
        return result;
    }
    public void SetProfile(string nickname, string preferences)
    {
        string name = Check(nickname, 20, "称呼", true);
        string prefs = Check(preferences, 500, "喜好", true);
        if (name.Any(char.IsControl)) throw new InvalidOperationException("称呼不能换行。");
        lock (sync) {
            if (state.Nick != name || state.Preferences != prefs) InvalidateSession(true);
            state.Nick = name; state.Preferences = prefs; state.Introduced = true;
            Commit(true);
        }
    }
    public void SaveUi(string key, string value)
    {
        lock (sync) {
            if (string.IsNullOrEmpty(key)) return;
            if (value == null) state.Ui.Remove(key);
            else state.Ui[key] = value;
            dirty = true;
        }
    }
    public string ReadUi(string key, string fallback)
    {
        lock (sync) {
            string value;
            return state.Ui.TryGetValue(key, out value) && value != null ? value : fallback;
        }
    }
    public void SaveMemory(string id, string text) { SaveMemory(id, text, null); }
    public void SaveMemory(string id, string text, string category)
    {
        text = Check(text, 400, "记忆", false);
        lock (sync) {
            MemoryEntry m = state.Notes.Find(x => x.Id == id);
            if (m == null && !string.IsNullOrEmpty(id)) throw new InvalidOperationException("这条记忆已被删除。");
            DateTime now = Now;
            if (string.IsNullOrWhiteSpace(category)) category = m == null ? "其他" : m.Category;
            if (category == "安排" && (m == null || m.Text != text || m.Category != category)) {
                var plan = ParsePlan(text, now.Date, true);
                if (plan == null) throw new InvalidOperationException("请写一项带日期的安排，例如「明天下午三点面试」。");
                text = plan.Description;
                if (m != null && PlanDate(m) != plan.Day) m.Mentioned = false;
            }
            if (m == null) {
                m = new MemoryEntry { Id=Guid.NewGuid().ToString("N"), Time=now };
                state.Notes.Add(m);
            }
            if (m.Category != category) m.Mentioned = false;
            m.Category = category;
            // A revised preference is current. Preserve original dates on
            // events and moods, where the day itself is part of the fact.
            if (m.Category == "喜好" && m.Text != text) m.Time = now;
            m.Text = text;
            InvalidateSession(true);
            Commit(true);
        }
    }
    public void DeleteMemory(string id)
    {
        lock (sync) {
            if (state.Notes.RemoveAll(x => x.Id == id) == 0) return;
            InvalidateSession(true);
            Commit(true);
        }
    }
    public void DeleteLine(int index)
    {
        lock (sync) {
            if (index < 0 || index >= state.Lines.Count) return;
            state.Lines.RemoveAt(index);
            InvalidateSession();
            Commit(true);
        }
    }
    public void ClearHistory()
    {
        lock (sync) {
            state.Lines.Clear();
            InvalidateSession();
            Commit(true);
        }
    }
    public void Reset()
    {
        lock (sync) {
            InvalidateSession();
            state = Fresh();
            affection = 0;
            status = "离线陪伴";
            Commit(true);
        }
        Action reset = ResetOccurred;
        if (reset != null) reset();
    }

    static string Stamp(DateTime date)
    {
        return date.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
    }
    Day ForDay(DateTime date)
    {
        Day d = state.Journal.Find(x => x.Date == date.Date);
        if (d == null) {
            d = new Day { Date = date.Date };
            state.Journal.Add(d);
        }
        return d;
    }
    public void SaveDiary(DateTime date, string text)
    {
        text = Check(text, 4000, "日记", false);
        lock (sync) {
            ForDay(date).Edited = text;
            if (state.RemovedDate == Stamp(date)) state.RemovedDate = "";
            Commit(true);
        }
    }
    public void DeleteDiary(DateTime date)
    {
        lock (sync) {
            state.Journal.RemoveAll(d => d.Date == date.Date);
            // Do not silently re-create an entry after its owner has deleted it.
            if (date.Date == Now.Date) state.RemovedDate = Stamp(date);
            Commit(true);
        }
    }
    public void Record(string action)
    {
        lock (sync) {
            DateTime today = Now.Date;
            if (state.RemovedDate == Stamp(today)) return;
            bool first = !state.Journal.Any(x => x.Date == today);
            Day d = ForDay(today);
            if (d.Edited != null) return;
            switch (action) {
                case "pat": d.Pat++; break;
                case "touch": d.Touch++; break;
                case "eat": d.Eat++; break;
                case "drink": d.Drink++; break;
                case "nap": case "sleep": d.Nap++; break;
                case "read": case "book": d.Read++; break;
                case "drawing": d.Drawing++; break;
                case "chat": d.Talk++; break;
                default: if (!first) return; break;
            }
            dirty = true;
            if (first && action != "chat") Commit(false);
        }
    }
    string Narrative(Day d)
    {
        int day = Math.Max(1, (d.Date-state.Met).Days+1);
        var lines = new List<string>();
        if (day == 1) lines.Add("今天认识了一个人。");
        else if (day % 10 == 0 || day == 7) lines.Add("原来，已经一起度过 " + day + " 天了。");
        else lines.Add(new[] { "今天也留在了熟悉的位置。", "又在这里见面了。", "今天，我还是坐在角落里。" }[day%3]);
        if (d.Read > 0) lines.Add("我在旁边读了一会儿书。");
        if (d.Drawing > 0) lines.Add("画了一只小猫，送给了身边的人。");
        if (d.Walk > 0) lines.Add("走了一小段路，换了个地方陪你。");
        if (d.Talk > 0) lines.Add(d.Talk > 4 ? "今天聊了好多。我也比平常多说了几句。" : "我们说了几句话。");
        if (d.Drink > 0) lines.Add("想起来，该停下来喝点水了。");
        if (d.Eat > 0) lines.Add(d.Eat > 1 ? "今天有好几个饭团。" : "收到了一个饭团。还留着一点米香。");
        if (d.Nap > 0) lines.Add("趴在桌上睡了一会儿。");
        if (d.Pat > 0) lines.Add(d.Pat > 2 ? "被摸了好几次头。……并不讨厌。" : "有人轻轻摸了摸我的头。");
        else if (d.Touch > 0) lines.Add("你轻轻碰了我一下。我知道，是你。");
        if (lines.Count == 1) lines.Add("没有打扰。安静地陪着就够了。");
        return string.Join("", lines);
    }
}
