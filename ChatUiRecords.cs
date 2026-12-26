using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

internal sealed partial class ChatWindow
{
    private int diaryCount = 16, memoryCount = 20;
    private TextBlock sharingTip;
    private bool profileTip;

    private void RefreshSharingTip()
    {
        if (sharingTip == null) return;
        bool share = store.Online && store.ShareMemories;
        if (profileTip) sharingTip.Text = share ?
            "已开启记忆分享。问到称呼时会发送昵称，喜好只发送与话题相关的部分。" : "昵称和喜好保存在本机。";
        else sharingTip.Text = share ?
            "已开启记忆分享。聊天时最多发送两条相关记忆或喜好。" +
            (store.ProactiveEnabled && store.DailyLimit > 0 ? "主动关心时只附到期安排的名称。" : "") :
            "记忆保存在本机。请勿记录密码或密钥。";
    }

    private TextBlock SharingTip(bool profile)
    {
        sharingTip = Label("", 12, "muted");
        profileTip = profile;
        RefreshSharingTip();
        return Spaced(sharingTip, 0, 9, 0, 0);
    }

    private void CloseSheet()
    {
        var share = windowShare;
        windowShare = null;
        if (share != null) share.Dispose();
        abortEdit = null;
        sharingTip = null;
        overlay.Children.Clear();
        overlay.Visibility = Visibility.Collapsed;
        surface.IsEnabled = true;
        ScheduleCollapse();
    }

    private void OpenSheet()
    {
        collapse.Stop();
        overlay.Children.Clear();
        overlay.Visibility = Visibility.Visible;
        surface.IsEnabled = false;
        abortEdit = CloseSheet;
        overlay.Children.Add(PanelBox(null, "veil", 16, new Thickness(0)));
    }

    private void Sheet(string title, UIElement form, string primary, Action commit,
                       bool destructive, TextBox focus)
    {
        OpenSheet();
        var dialog = new DockPanel();
        var titleBlock = Label(title, 17, "ink", true);
        DockPanel.SetDock(titleBlock, Dock.Top);
        dialog.Children.Add(Spaced(titleBlock, 0, 0, 0, 14));
        var bottom = new StackPanel();
        var error = Label("", 12, "ruby");
        error.Visibility = Visibility.Collapsed;
        bottom.Children.Add(Spaced(error, 0, 9, 0, 0));
        var buttons = Row();
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = TextButton(primary == null ? "返回" : "取消", CloseSheet);
        cancel.MinWidth = 58;
        buttons.Children.Add(cancel);
        if (commit != null)
        {
            var submit = TextButton(primary, delegate {
                try
                {
                    commit();
                    if (!closing) CloseSheet();
                }
                catch (InvalidOperationException ex)
                {
                    error.Text = ex.Message;
                    error.Visibility = Visibility.Visible;
                }
                catch (Exception)
                {
                    error.Text = "本地记录暂时无法更新，请稍后再试。";
                    error.Visibility = Visibility.Visible;
                }
            }, destructive ? "danger" : "main");
            submit.MinWidth = 82;
            submit.MinHeight = 34;
            buttons.Children.Add(Spaced(submit, 8, 0, 0, 0));
        }
        bottom.Children.Add(Spaced(buttons, 0, 13, 0, 0));
        DockPanel.SetDock(bottom, Dock.Bottom);
        dialog.Children.Add(bottom);
        dialog.Children.Add(Scroller(form));
        var card = PanelBox(dialog, "sheet", 14, new Thickness(18), "outline");
        card.Margin = new Thickness(15);
        card.VerticalAlignment = VerticalAlignment.Center;
        card.MaxWidth = 510;
        overlay.Children.Add(card);
        if (focus == null) cancel.Focus(); else LaterFocus(focus);
    }

    private void Confirm(string title, string details, string action, Action commit)
    {
        var text = Label(details, 14, "muted");
        text.LineHeight = 23;
        Sheet(title, text, action, commit, true, null);
    }

    private static StackPanel FormField(string label, TextBox input, string placeholder,
                                        bool multiline, double height = 0)
    {
        var stack = new StackPanel();
        if (height > 0) input.Height = height;
        var count = Label("", 12, "muted");
        Action refresh = delegate { count.Text = input.Text.Length + " / " + input.MaxLength; };
        input.TextChanged += delegate { refresh(); };
        refresh();
        stack.Children.Add(Spaced(Sides(Label(label, 13, "ink", true), count), 1, 0, 1, 6));
        stack.Children.Add(Input(input, label, placeholder, multiline));
        return stack;
    }

    private static FrameworkElement Segments(string[] names, int selected, Action<int> change)
    {
        var strip = new UniformGrid { Rows = 1, Columns = names.Length };
        Action<int> mark = delegate(int value) {
            for (int j = 0; j < strip.Children.Count; j++)
            {
                var option = (Button)strip.Children[j];
                option.SetResourceReference(BackgroundProperty, j == value ? "active" : "transparent");
                ((TextBlock)option.Content).SetResourceReference(TextBlock.ForegroundProperty, j == value ? "accentInk" : "muted");
                ((TextBlock)option.Content).FontWeight = j == value ? FontWeights.SemiBold : FontWeights.Normal;
            }
        };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var label = Label(names[n], 12, "muted");
            label.TextAlignment = TextAlignment.Center;
            var button = ButtonOf(names[n], label, delegate { mark(n); change(n); });
            double pad = names[i] == "重要的事" ? 0 : 2;
            button.Padding = new Thickness(pad, 4, pad, 4);
            strip.Children.Add(button);
        }
        mark(selected);
        return PanelBox(strip, "subtle", 9, new Thickness(3), "line");
    }

    private static Border Record(string title, string text, Action edit, Action remove)
    {
        var column = new StackPanel();
        var actions = Row();
        actions.Children.Add(Tool("edit", "编辑", edit));
        actions.Children.Add(Tool("delete", "删除", remove, true));
        column.Children.Add(Sides(Label(title, 12.5, "accentInk", true), actions));
        var note = Label(text, 14);
        note.LineHeight = 23;
        if (text.Length > 320)
        {
            note.MaxHeight = 138;
            note.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        column.Children.Add(Spaced(note, 0, 4, 2, 2));
        if (text.Length > 320)
        {
            bool expanded = false;
            Button more = null;
            more = TextButton("展开全文", delegate {
                expanded = !expanded;
                note.MaxHeight = expanded ? double.PositiveInfinity : 138;
                ((TextBlock)more.Content).Text = expanded ? "收起" : "展开全文";
            });
            more.HorizontalAlignment = HorizontalAlignment.Left;
            column.Children.Add(more);
        }
        return Spaced(PanelBox(column, "surface", 12, new Thickness(14, 9, 8, 12), "line"), 0, 0, 0, 10);
    }

    private void Journal()
    {
        var entries = store.Diary;
        var column = new StackPanel { Margin = new Thickness(16, 13, 16, 16) };
        bool hasToday = entries.Count > 0 && entries[0].Date.Date == DateTime.Today;
        var heading = Label("她的日记", 16, "ink", true);
        FrameworkElement top = heading;
        if (!hasToday)
            top = Sides(heading, TextButton("写今天的日记", delegate { EditDiary(DateTime.Today, ""); }, "soft"));
        column.Children.Add(top);
        column.Children.Add(Spaced(Label("日记保存在本机。手动编辑后，当天的内容会以你写的为准。", 12, "muted"), 0, 5, 0, 11));
        for (int i = 0; i < Math.Min(diaryCount, entries.Count); i++)
        {
            DiaryEntry entry = entries[i];
            string date = entry.Date.ToString("yyyy.MM.dd");
            string when = entry.Date.Date == DateTime.Today ? "今天  ·  " :
                entry.Date.Date == DateTime.Today.AddDays(-1) ? "昨天  ·  " : "";
            column.Children.Add(Record(when + date, entry.Text,
                delegate { EditDiary(entry.Date, entry.Text); },
                delegate { Confirm("删除这篇日记？", "将删除 " + date + " 的日记。删除后无法恢复。",
                    "删除日记", delegate { store.DeleteDiary(entry.Date); Navigate("diary"); }); }));
        }
        if (entries.Count == 0)
            column.Children.Add(Spaced(Label("这里还没有日记。", 14, "muted"), 2, 20, 0, 0));
        if (diaryCount < entries.Count)
            column.Children.Add(TextButton("查看更早的日记", delegate { MoreRecords(16, true); }));
        stage.Children.Add(Scroller(column));
    }

    private void MoreRecords(int amount, bool journal)
    {
        var scroller = stage.Children[0] as ScrollViewer;
        double at = scroller == null ? 0 : scroller.VerticalOffset;
        if (journal) diaryCount += amount; else memoryCount += amount;
        Navigate(journal ? "diary" : "memory");
        ((ScrollViewer)stage.Children[0]).ScrollToVerticalOffset(at);
    }

    private void EditDiary(DateTime date, string original)
    {
        var body = new TextBox { Text = original, MaxLength = 4000 };
        Sheet("编辑日记", FormField(date.ToString("yyyy.MM.dd"), body, "记下今天发生的事……", true,
              Math.Min(255, Math.Max(120, ActualHeight - 280))), "保存", delegate {
            store.SaveDiary(date, body.Text);
            Navigate("diary");
        }, false, body);
    }

    private void Profile()
    {
        var column = new StackPanel();
        var nick = new TextBox { Text = store.Nickname, MaxLength = 20 };
        var prefs = new TextBox { Text = store.Preferences, MaxLength = 500 };
        column.Children.Add(FormField("昵称", nick, "可以留空", false));
        column.Children.Add(Spaced(FormField("喜好", prefs, "例如，喜欢安静地看书", true, 91), 0, 13, 0, 0));
        column.Children.Add(SharingTip(true));
        Sheet("称呼和喜好", column, "保存", delegate {
            store.SetProfile(nick.Text, prefs.Text);
            Navigate("memory");
        }, false, nick);
    }

    private void Memory()
    {
        var column = new StackPanel { Margin = new Thickness(16, 13, 16, 16) };
        var card = new StackPanel();
        string name = string.IsNullOrWhiteSpace(store.Nickname) ? "还没设置昵称" : store.Nickname;
        card.Children.Add(Sides(Label(name, 16, "ink", true), TextButton("修改资料", Profile)));
        card.Children.Add(Spaced(Label(store.MetDate.ToString("yyyy.MM.dd") + "  初次见面", 12, "muted"), 0, 0, 0, 6));
        if (!string.IsNullOrWhiteSpace(store.Preferences))
        {
            var prefs = Label(store.Preferences, 13);
            prefs.MaxHeight = 58;
            prefs.TextTrimming = TextTrimming.CharacterEllipsis;
            card.Children.Add(prefs);
        }
        column.Children.Add(PanelBox(card, "surface", 12, new Thickness(13, 10, 8, 12), "line"));
        var notes = store.Memories;
        var add = TextButton("新增记忆", delegate { EditMemory(null, ""); }, "soft");
        column.Children.Add(Spaced(Sides(Label("她记得的事", 15, "ink", true), add), 1, 14, 0, 9));
        if (notes.Count == 0)
        {
            var empty = Label("对她说「记住，我喜欢雨天」，或右键一条聊天消息，选择「存为记忆」。", 13, "muted");
            empty.LineHeight = 21;
            column.Children.Add(PanelBox(empty, "surface", 12, new Thickness(14)));
        }
        for (int i = 0; i < Math.Min(memoryCount, notes.Count); i++)
        {
            var m = notes[i];
            string label = m.Category == "安排" ? (m.Mentioned ? "安排  ·  已提过" : "安排") :
                m.Category + "  ·  " + m.Time.ToString("yyyy.MM.dd");
            column.Children.Add(Record(label, m.Text,
                delegate { EditMemory(m, m.Text); },
                delegate { Confirm("删除这条记忆？", "她将不再使用这条记忆。原聊天记录会保留。",
                    "删除记忆", delegate { store.DeleteMemory(m.Id); Navigate("memory"); }); }));
        }
        if (memoryCount < notes.Count)
            column.Children.Add(TextButton("查看更多记忆", delegate { MoreRecords(20, false); }));
        var reset = TextButton("重置陪伴关系", delegate {
            Confirm("重新认识彼此？",
                "此操作会清除昵称、喜好、好感度、相伴天数、全部聊天记录、日记和记忆，也会移除连接设置和保存的密钥。此操作无法撤销。",
                "确认重置", delegate {
                    store.Reset();
                    draft = "";
                    phraseChoice = null;
                    shown = 40;
                    memoryCount = 20;
                    diaryCount = 16;
                    managing = false;
                    Theme(false);
                    Navigate("intro");
                });
        }, "danger");
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        column.Children.Add(Spaced(reset, 0, 15, 0, 2));
        stage.Children.Add(Scroller(column));
    }

    private void EditMemory(MemoryEntry note, string seed)
    {
        var form = new StackPanel();
        string[] categories = { "喜好", "心情", "安排", "重要的事", "其他" };
        int chosen = Array.IndexOf(categories, note == null ? "其他" : note.Category);
        if (chosen < 0) chosen = categories.Length - 1;
        var text = new TextBox { MaxLength = 400, Text = seed };
        var hint = Label("写上日期，如「明天下午三点面试」。", 12, "muted");
        Action<int> select = delegate(int index) {
            chosen = index;
            bool plan = categories[index] == "安排";
            text.Height = plan ? 78 : 105;
            hint.Visibility = plan ? Visibility.Visible : Visibility.Collapsed;
        };
        select(chosen);
        form.Children.Add(Segments(categories, chosen, select));
        form.Children.Add(Spaced(FormField("内容", text, "想让她记住什么？", true), 0, 14, 0, 0));
        hint.Margin = new Thickness(0, 7, 0, 0);
        form.Children.Add(hint);
        if (seed.Length > 400) form.Children.Add(Spaced(Label("这条消息超过 400 字，请先精简。", 12, "ruby"), 0, 9, 0, 0));
        form.Children.Add(SharingTip(false));
        Sheet(note == null ? "新增记忆" : "编辑记忆", form, "保存", delegate {
            store.SaveMemory(note == null ? null : note.Id, text.Text, categories[chosen]);
            if (page == "memory") Navigate("memory"); else ShowNotice("已经记住了。");
        }, false, text);
    }
}
