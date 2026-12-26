using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class ChatWindow
{
    internal bool PassThrough {get;set;}
    private int shown = 40;
    private bool managing;
    private StackPanel thread;
    private ScrollViewer threadScroll;
    private Button sendButton, manageButton, lookButton;
    private TextBlock count;
    private Button phraseToggle;
    private Border phrases;
    private bool emptyThread;
    private bool? phraseChoice;
    private List<ChatLine> pendingThread;

    private static string ClockName(DateTime date)
    {
        var day = date.Date;
        return (day == DateTime.Today ? "今天" : day == DateTime.Today.AddDays(-1) ?
            "昨天" : date.ToString("yyyy.MM.dd")) + "  " + date.ToString("HH:mm");
    }

    private void Intro()
    {
        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        center.Children.Add(Spaced(Portrait(86), 0, 10, 0, 16));
        var words = Label("你好。我是" + CompanionName.Display + "。\n该怎么称呼你？", 17, "ink", true);
        words.TextAlignment = TextAlignment.Center;
        words.LineHeight = 29;
        center.Children.Add(words);
        var nick = new TextBox { MaxLength = 20, Text = store.Nickname };
        Action<bool> finish = skip => {
            if (!skip && string.IsNullOrWhiteSpace(nick.Text))
            {
                ShowNotice("可以填个昵称，或者选「以后再说吧」");
                nick.Focus();
                return;
            }
            try
            {
                store.SetProfile(skip ? "" : nick.Text.Trim(), store.Preferences);
                Navigate("chat");
                if (onReply != null) onReply(skip ? "嗯，不着急" : "……" + store.Nickname + "，我记住了");
            }
            catch (InvalidOperationException ex) { ShowNotice(ex.Message, true); }
        };
        nick.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.Key == Key.Return) { e.Handled = true; finish(false); }
        };
        center.Children.Add(Spaced(Input(nick, "昵称", "你的昵称"), 0, 22, 0, 8));
        var ok = TextButton("就这样叫我", delegate { finish(false); }, "main");
        ok.MinHeight = 38;
        center.Children.Add(ok);
        center.Children.Add(Spaced(TextButton("以后再说吧", delegate { finish(true); }), 0, 4, 0, 12));
        var note = Label("以后可以在「记忆」里修改称呼。", 12, "muted");
        note.TextAlignment = TextAlignment.Center;
        center.Children.Add(note);
        var tip = Label((PassThrough ? "按住 Alt 再操作。 " : "")+"轻点她会回应，双击只打开快捷聊天，连点从第三下起换台词。", 12, "muted");
        tip.TextAlignment = TextAlignment.Center;
        center.Children.Add(Spaced(tip, 0, 5, 0, 0));
        center.Margin = new Thickness(24, 12, 24, 20);
        center.MaxWidth = 356;
        center.HorizontalAlignment = HorizontalAlignment.Stretch;
        stage.Children.Add(Scroller(center));
        LaterFocus(nick);
    }

    private void LaterFocus(TextBox box)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate {
            if (!closing && IsVisible && IsActive && box.IsVisible && box.IsEnabled)
            {
                box.Focus();
                box.CaretIndex = box.Text.Length;
            }
        }));
    }

    private void Conversation()
    {
        var panel = new DockPanel { Margin = new Thickness(14, 5, 14, 12) };
        var footer = new StackPanel();
        phrases = ShortPhrases();
        composer = new TextBox { Text = draft, MaxLength = 2000 };
        var textArea = Input(composer, "聊天输入框", "和我说说吧……", true);
        composer.TextChanged += delegate { draft = composer.Text; ComposerState(); };
        composer.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
            // Leave composition keys to the input method, and Shift+Enter to the text editor.
            if (e.Key == Key.Return && (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Alt)) == 0)
            {
                e.Handled = true;
                if (!e.IsRepeat) Send(draft);
            }
        };
        var sendContent = Row();
        sendContent.Children.Add(Spaced(Symbol("send", 14, "white"), 0, 0, 6, 0));
        sendContent.Children.Add(Label("发送", 13, "white", true));
        sendButton = ButtonOf("发送", sendContent, delegate { Send(draft); }, "accent", "accentHover");
        sendButton.Padding = new Thickness(12, 6, 12, 6);
        sendButton.MinHeight = 34;
        sendButton.Margin = new Thickness(8, 0, 0, 0);
        sendButton.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(Spaced(Sides(textArea, sendButton), 0, 6, 0, 0));
        manageButton = TextButton(managing ? "完成" : "管理记录", delegate {
            if (busy) return;
            managing = !managing;
            Navigate("chat");
        });
        manageButton.Padding = new Thickness(5, 3, 5, 3);
        count = Label("", 11.5, "muted");
        count.TextWrapping = TextWrapping.NoWrap;
        count.TextTrimming = TextTrimming.CharacterEllipsis;
        count.SizeChanged += delegate { UpdateComposerHint(); };
        var controls = Row();
        var phraseIcon = Row();
        phraseIcon.Children.Add(Spaced(Symbol("chat", 14, "accentInk"), 0, 0, 4, 0));
        phraseIcon.Children.Add(Label("短句", 13, "accentInk"));
        phraseToggle = ButtonOf("常用短句", phraseIcon, delegate { TogglePhrases(); });
        phraseToggle.ToolTip = "选一句填入输入框，确认后再发送";
        phraseToggle.Padding = new Thickness(5, 3, 5, 3);
        controls.Children.Add(Spaced(phraseToggle, 0, 0, 4, 0));
        lookButton = TextButton("帮我看看", ChooseWindow);
        lookButton.ToolTip = "选择一个窗口，预览并确认后只分享这一张画面";
        lookButton.Padding = new Thickness(5, 3, 5, 3);
        controls.Children.Add(Spaced(lookButton, 0, 0, 4, 0));
        if (managing)
        {
            controls.Children.Add(Spaced(TextButton("清空", delegate {
                Confirm("清空聊天记录？", "这会删除本机所有对话。日记和记忆会保留。", "清空记录", delegate {
                    store.ClearHistory(); managing = false; shown = 40; Navigate("chat");
                });
            }, "danger"),0,0,6,0));
        }
        controls.Children.Add(manageButton);
        chatTools = Spaced(Sides(count, controls), 2, 3, 0, 0);
        footer.Children.Add(chatTools);
        DockPanel.SetDock(footer, Dock.Bottom);
        panel.Children.Add(footer);
        thread = new StackPanel { Margin = new Thickness(1, 7, 5, 0) };
        threadScroll = Scroller(thread);
        threadScroll.SizeChanged += delegate(object sender, SizeChangedEventArgs e) {
            if (!closing && page == "chat" && sender == threadScroll && emptyThread && phraseChoice == null)
                ComposerState();
        };
        panel.Children.Add(threadScroll);
        stage.Children.Add(panel);
        LayoutConversation();
        if (!managing) LaterFocus(composer);
    }

    private Border ShortPhrases()
    {
        var group = new StackPanel();
        var fold = TextButton("收起", delegate { TogglePhrases(); });
        fold.MinHeight = 24;
        fold.Padding = new Thickness(6, 2, 6, 2);
        group.Children.Add(Sides(Label("点选填入，确认后再发", 12, "muted"), fold));
        var quick = new WrapPanel();
        int hour = DateTime.Now.Hour;
        string hello = hour < 5 ? "还没睡吗" : hour < 11 ? "早安" : hour < 18 ? "下午好" : "晚上好";
        foreach (string phrase in new[] { hello, "陪我工作", "牵牵手", "给我画只猫",
                                          "歪歪头", "坐下来吧", "有点累了", "今天很开心" })
        {
            string text = phrase;
            var chip = TextButton(text, delegate { FillPhrase(text); }, "soft");
            chip.MinHeight = 28;
            chip.Padding = new Thickness(9, 4, 9, 4);
            chip.ToolTip = "填入「" + text + "」";
            quick.Children.Add(Spaced(chip, 0, 5, 6, 0));
        }
        group.Children.Add(quick);
        return Spaced(PanelBox(group, "subtle", 12, new Thickness(10, 6, 4, 11), "line"), 0, 4, 0, 6);
    }

    private void FillPhrase(string text)
    {
        // Chips are draft starters only. Never replace a draft or send from a chip.
        if (closing || busy || managing || page != "chat" || composer == null ||
            composer.Text.Length > 0 || draft.Length > 0) return;
        phraseChoice = false;
        composer.Text = text;
        composer.CaretIndex = composer.Text.Length;
        composer.Focus();
    }

    private void TogglePhrases()
    {
        if (busy || managing || page != "chat" || draft.Length != 0) return;
        bool keyboard = phraseToggle.IsKeyboardFocused && !phraseToggle.IsMouseOver;
        phraseChoice = phrases.Visibility != Visibility.Visible;
        ComposerState();
        if (phraseChoice == true)
        {
            threadScroll.UpdateLayout();
            threadScroll.ScrollToEnd();
            if (keyboard) phrases.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
        else composer.Focus();
    }

    private bool DismissPhrases()
    {
        if (page != "chat" || phraseChoice != true || phrases == null ||
            phrases.Visibility != Visibility.Visible) return false;
        TogglePhrases();
        return true;
    }

    private void ComposerState()
    {
        if (composer == null || sendButton == null) return;
        sendButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(draft);
        manageButton.IsEnabled = !busy;
        lookButton.Visibility = managing ? Visibility.Collapsed : Visibility.Visible;
        lookButton.IsEnabled = !busy;
        QuickStatus();
        bool available = !quick && draft.Length == 0 && !managing && !busy;
        // The automatic card should fit below the greeting. A short viewport only
        // shows the footer trigger and lets the user open the list on demand.
        bool room = threadScroll.ActualHeight >= (threadScroll.ActualWidth >= 370 ? 240 : 272);
        bool opened = available && (phraseChoice ?? (emptyThread && room));
        phrases.Visibility = opened ? Visibility.Visible : Visibility.Collapsed;
        phraseToggle.Visibility = available && !opened ? Visibility.Visible : Visibility.Collapsed;
        UpdateComposerHint();
        ScheduleCollapse();
    }

    private void UpdateComposerHint()
    {
        const string hint = "Enter 发送 · Shift+Enter 换行";
        bool compact = count.ActualWidth < 164 && !busy && !managing && draft.Length < 1750;
        count.Text = busy ? "她正在想……" : managing ? "选择消息进行管理" :
            draft.Length >= 1750 ? draft.Length + " / 2000" : compact ? "Enter 发送" : hint;
        count.ToolTip = compact ? hint : null;
    }

    private void RefreshThread(bool earlier)
    {
        // A compact turn needs only the editor and the pet's speech bubble.
        if (closing || page != "chat" || quick) return;
        var scroll = threadScroll;
        double oldHeight = scroll.ExtentHeight, oldPos = scroll.VerticalOffset;
        var items = pendingThread ?? store.History;
        emptyThread = items.Count == 0;
        thread.Children.Clear();
        var start = Math.Max(0, items.Count - shown);
        if (start > 0)
        {
            var more = TextButton("查看更早的对话", delegate { if (!busy) { shown += 40; RefreshThread(true); } });
            more.HorizontalAlignment = HorizontalAlignment.Center;
            thread.Children.Add(more);
        }
        if (items.Count == 0 && !busy)
        {
            TimeMarker(DateTime.Now);
            string name = store.FamiliarName;
            string greeting = name.Length == 0 ? "嗯，我在" : name + "，今天过得怎么样？";
            AddMessage(greeting, false, -1);
        }
        DateTime previous = DateTime.MinValue;
        for (int i = start; i < items.Count; i++)
        {
            ChatLine line = items[i];
            if (line.Time.Date != previous.Date || (line.Time - previous).TotalMinutes >= 15) TimeMarker(line.Time);
            previous = line.Time;
            AddMessage(line.Text, line.IsUser, i);
        }
        thread.Children.Add(phrases);
        ComposerState();
        scroll.UpdateLayout();
        if (earlier) scroll.ScrollToVerticalOffset(oldPos + scroll.ExtentHeight - oldHeight);
        else if (emptyThread && phraseChoice == null) scroll.ScrollToTop();
        else scroll.ScrollToEnd();
    }

    private void TimeMarker(DateTime time)
    {
        var label = Label(ClockName(time), 11.5, "muted");
        label.HorizontalAlignment = HorizontalAlignment.Center;
        thread.Children.Add(Spaced(label, 0, 5, 0, 10));
    }

    private void AddMessage(string value, bool mine, int index)
    {
        var line = new DockPanel { Margin = new Thickness(mine ? 40 : 0, 1, mine ? 0 : 23, 10) };
        if (!mine)
        {
            var pic = Portrait(29);
            pic.VerticalAlignment = VerticalAlignment.Top;
            line.Children.Add(Spaced(pic, 0, 1, 7, 0));
        }
        var column = new StackPanel {
            HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        var message = Label(value, 14, mine ? "white" : "ink");
        message.LineHeight = 22;
        var box = PanelBox(message, mine ? "accent" : "surface", 12, new Thickness(12, 8, 12, 9));
        box.CornerRadius = mine ? new CornerRadius(13, 4, 13, 13) : new CornerRadius(4, 13, 13, 13);
        box.HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        column.Children.Add(box);
        if (index >= 0)
        {
            Action copy = delegate {
                try { Clipboard.SetText(value); ShowNotice("已复制。"); }
                catch (ExternalException) { ShowNotice("剪贴板正忙，请稍后再试。", true); }
            };
            Action remember = delegate { if (!busy) EditMemory(null, value); };
            Action remove = delegate {
                if (busy) return;
                Confirm("删除这条消息？", "删除后无法恢复。已经保存的记忆会保留。", "删除", delegate {
                    store.DeleteLine(index); RefreshThread(false);
                });
            };
            if (managing)
            {
                var tools = Row();
                tools.HorizontalAlignment = box.HorizontalAlignment;
                tools.Children.Add(Tool("copy", "复制消息", copy));
                tools.Children.Add(Tool("memory", "存为记忆", remember));
                tools.Children.Add(Tool("delete", "删除消息", remove, true));
                column.Children.Add(tools);
            }
            else
            {
                box.ToolTip = "右键管理这条消息";
                box.MouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                    if (busy) return;
                    e.Handled = true;
                    var buttons = new StackPanel();
                    buttons.Children.Add(TextButton("复制", delegate { CloseSheet(); copy(); }));
                    buttons.Children.Add(TextButton("存为记忆", delegate { CloseSheet(); remember(); }));
                    buttons.Children.Add(TextButton("删除", delegate { CloseSheet(); remove(); }, "danger"));
                    Sheet("这条消息", buttons, null, null, false, null);
                };
            }
        }
        line.Children.Add(column);
        thread.Children.Add(line);
    }

    private static string Mood(string text)
    {
        // Use the same reading of negation and self-reported feelings as the diary.
        switch (ChatStore.Mood(text))
        {
            case "难过": case "紧张": case "烦": case "孤单": return "concern";
            case "好些了": return "relax";
            case "累": return "tired";
            case "开心": return "happy";
        }
        string[] words = {
            "难过|焦虑|怕|压力|伤心|生气|不开心|不舒服|难受|痛苦|糟|失败",
            "困|有点累|累了|没睡|加班|晚安|疲惫",
            "喜欢你|可爱|抱抱|摸摸|真好看|想你",
            "休息|喝水|放松|下班|散步|歇一会",
            "开心|完成|成功|谢谢|太好了|早安|早上好|下午好|晚上好|你好|高兴",
            "？|?|为什么|什么|怎么|在哪|可以吗"
        };
        string[] moods = { "concern", "tired", "shy", "relax", "happy", "curious" };
        for (int i = 0; i < words.Length; i++)
            foreach (string phrase in words[i].Split('|')) if (text.Contains(phrase)) return moods[i];
        return "calm";
    }

    private async void Send(string raw)
    {
        if (busy || closing || page != "chat" || string.IsNullOrWhiteSpace(raw)) return;
        if (managing) { managing = false; Navigate("chat"); }
        string text = raw.Trim();
        busy = true;
        phraseChoice = false;
        tabs.IsEnabled = false;
        composer.Clear();
        draft = "";
        ComposerState();
        ClearNotice();
        // Freeze the view before dispatch. If the user expands just as the
        // store commits on a worker thread, this pair still appears only once.
        pendingThread = store.History;
        var question = new ChatLine { Time = DateTime.Now, IsUser = true, Text = text };
        var waiting = new ChatLine { Time = question.Time, Text = "……" };
        pendingThread.Add(question);
        pendingThread.Add(waiting);
        if (!quick)
        {
            if (emptyThread) thread.Children.Clear();
            AddMessage(question.Text, true, -1);
            AddMessage(waiting.Text, false, -1);
            threadScroll.ScrollToEnd();
        }
        string reply = null;
        try
        {
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
            if (closing) return;
            reply = await store.ReplyAsync(text);
        }
        catch (Exception)
        {
            if (!closing) ShowNotice("这条消息没能发送，请稍后再试。", true);
        }
        finally
        {
            pendingThread = null;
            busy = false;
            if (!closing)
            {
                tabs.IsEnabled = true;
                if (reply == null && draft.Length == 0) composer.Text = raw;
                RefreshThread(false);
                ComposerState();
                if (IsActive) LaterFocus(composer);
            }
        }
        if (closing || reply == null) return;
        HeaderState();
        if (store.LastStatus.Contains("无法写入本机")) ShowNotice("这段对话没能存好，请检查本机存储空间。", true);
        if (MoodChanged != null) MoodChanged(Mood(text));
        if (RepliedTo != null) RepliedTo(text);
        if (onReply != null) onReply(reply);
        ScheduleCollapse();
    }
}
