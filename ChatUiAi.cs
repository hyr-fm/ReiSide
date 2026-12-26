using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class ChatWindow
{
    private static StackPanel AiField(string caption, FrameworkElement field)
    {
        var stack = new StackPanel();
        stack.Children.Add(Spaced(Label(caption, 13, "ink", true), 0, 0, 0, 3));
        stack.Children.Add(field);
        return Spaced(stack, 0, 7, 0, 0);
    }

    private const string ScopeText =
        "文字聊天发送当前消息、这次连接中最近 8 条在线文字对话，以及角色、时段和亲近程度提示。离线聊天与日记不会发送。";
    private const string MemoryScope =
        "聊天按话题最多附两条记忆。称呼和相识天数仅在问到时提供。";

    private static string CareScope(bool share)
    {
        return "安排到期时才调用。" +
            (share ? "只附这次安排的名称，不附聊天记录。" : "只发通用提示，不附记忆或聊天记录。");
    }

    private static DockPanel CareLimitRow(int used, int limit, Action<int> changed)
    {
        var count = Label("", 13, "ink", true);
        count.Width = 52;
        count.TextAlignment = TextAlignment.Center;
        Action<int> set = null;
        var minus = ButtonOf("减少每日上限", Label("−", 16, "accentInk"), () => set(limit - 1), "tag");
        var plus = ButtonOf("增加每日上限", Label("＋", 16, "accentInk"), () => set(limit + 1), "tag");
        set = delegate(int n) {
            limit = Math.Max(0, Math.Min(ChatStore.MaxDailyLimit, n));
            minus.IsEnabled = limit > 0;
            plus.IsEnabled = limit < ChatStore.MaxDailyLimit;
            count.Text = limit + " 次";
            changed(limit);
        };
        set(limit);
        var controls = Row();
        controls.Children.Add(minus);
        controls.Children.Add(count);
        controls.Children.Add(plus);
        return Sides(Label("今日已用 " + used + " 次 · 每日上限", 12.5), controls);
    }

    private static string Recipient(string service, string address)
    {
        string label = service == "Local" ? "本机模型" : service == "Custom" ? "自定义服务" : service;
        Uri uri;
        if (!Uri.TryCreate(address, UriKind.Absolute, out uri) || string.IsNullOrEmpty(uri.Host)) return label;
        return label + "（" + uri.DnsSafeHost + (uri.IsDefaultPort ? "" : ":" + uri.Port) + "）";
    }

    private void ProviderPage()
    {
        var host = new DockPanel { Margin = new Thickness(15, 9, 15, 15) };
        var fields = new StackPanel { Margin = new Thickness(0, 0, 3, 6) };
        var core = new StackPanel();
        string[] services = { "DeepSeek", "OpenAI", "Local", "Custom" };
        string[] labels = { "DeepSeek", "OpenAI", "本机", "自定义" };
        int selected = Array.IndexOf(services, store.Provider);
        if (selected < 0) selected = 0;
        string service = services[selected];
        bool erase = false, rebuilding = false;
        var endpoint = new TextBox { Text = store.Endpoint, MaxLength = 1024 };
        var model = new TextBox { Text = store.Model, MaxLength = 160 };
        var key = new PasswordBox { MaxLength = 4096, PasswordChar = '●' };
        password = key;
        var status = Label("", 12, "muted");
        const string testTip = "测试仅发固定短句。服务可能收费。";
        var route = Label("", 12, "muted");
        var keyTip = Label("", 12, "muted");
        var clearKey = TextButton("移除密钥", delegate { }, "danger");
        var modelControls = new StackPanel();
        var offline = new StackPanel { Margin = new Thickness(3, 18, 3, 0) };
        offline.Children.Add(Label("离线也可以聊天", 14, "ink", true));
        var tips = Label("可以和她打招呼、说说心情，或让她记住你的喜好。离线回复来自内置对话。", 13, "muted");
        tips.LineHeight = 21;
        offline.Children.Add(Spaced(tips, 0, 5, 0, 16));
        offline.Children.Add(Label("可选模型服务", 14, "ink", true));
        var guidance = Label("支持 DeepSeek、OpenAI、本机模型和兼容接口。选择服务后，可以先测试连接，再保存设置。", 13, "muted");
        guidance.LineHeight = 21;
        offline.Children.Add(Spaced(guidance, 0, 5, 0, 0));
        var shareDetails = Label(MemoryScope, 12, "muted");
        var explanation = Label("", 12.5, "muted");
        explanation.LineHeight = 20;
        CheckBox connected, sharing, proactive;
        Button test = null, save = null;
        Func<bool> sameService = delegate {
            return service == store.Provider &&
                string.Equals(endpoint.Text.Trim().TrimEnd('/'), store.Endpoint.TrimEnd('/'), StringComparison.Ordinal);
        };
        Action updateTip = delegate {
            bool saved = store.HasKey && sameService() && !erase;
            if (erase) keyTip.Text = "保存后将移除原密钥。";
            else if (saved) keyTip.Text = "已在 Windows 当前账户加密保存。留空可沿用。";
            else if (store.HasKey && !sameService()) keyTip.Text = "服务或地址已变更。保存后会移除原密钥。";
            else keyTip.Text = service == "Local" || service == "Custom" ?
                "接口允许时可留空。密钥由当前 Windows 账户加密保存。" :
                "密钥由当前 Windows 账户加密保存。";
            clearKey.Visibility = store.HasKey && sameService() ? Visibility.Visible : Visibility.Collapsed;
            ((TextBlock)clearKey.Content).Text = erase ? "撤销移除" : "移除密钥";
        };
        clearKey.Click += delegate {
            erase = !erase;
            rebuilding = true;
            key.Clear();
            rebuilding = false;
            updateTip();
        };
        Func<string> readKey = delegate {
            using (var secure = key.SecurePassword)
                if (secure.Length == 0) return erase || !sameService() ? "" : null;
            return key.Password;
        };
        int limit = store.DailyLimit;
        var limitRow = CareLimitRow(store.UsedToday, limit, n => limit = n);
        var careDetails = Label(CareScope(store.ShareMemories), 12, "muted");
        var privacy = Toggle("向模型分享记忆", store.ShareMemories, delegate(bool value) {
            shareDetails.SetResourceReference(TextBlock.ForegroundProperty, value ? "accentInk" : "muted");
            careDetails.Text = CareScope(value);
        }, out sharing);
        var careBlock = new StackPanel();
        var budget = new StackPanel();
        budget.Children.Add(Spaced(limitRow, 0, 8, 0, 4));
        budget.Children.Add(Label("按本机日期计数，失败也计次。设为 0 或达限后由本机回应。", 12, "muted"));
        budget.Visibility = store.ProactiveEnabled ? Visibility.Visible : Visibility.Collapsed;
        careBlock.Children.Add(Toggle("允许 AI 主动关心", store.ProactiveEnabled, delegate(bool value) {
            budget.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            if (value) budget.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
                new Action(() => careBlock.BringIntoView()));
        }, out proactive));
        careBlock.Children.Add(Spaced(careDetails, 0, 2, 0, 0));
        careBlock.Children.Add(budget);
        Action updateRoute = delegate {
            route.Text = service == "Local" ? "仅连接本机。请先启动兼容的模型服务。" :
                service == "Custom" ? "使用兼容 Chat Completions 的接口。远程地址需 HTTPS。" :
                "使用 " + service + " 官方地址。第三方服务请选择「自定义」。";
        };
        Action<bool> updateEnabled = delegate(bool value) {
            bool compact = !value && !store.HasKey;
            modelControls.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            offline.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            if (!value)
            {
                if (compact) key.Clear();
                sharing.IsChecked = false;
                proactive.IsChecked = false;
            }
            if (IsLoaded && !resized)
            {
                Height = compact ? 410 : 650;
                Clamp();
            }
            explanation.Text = value ? ScopeText : "使用本机对话，不会向模型发送消息。开启后可选择服务，连接失败时自动回到离线回复。";
            status.Text = value ? testTip : "";
            if (test != null)
            {
                test.IsEnabled = value && !busy;
                test.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
            privacy.IsEnabled = careBlock.IsEnabled = value;
            privacy.Opacity = careBlock.Opacity = value ? 1 : .55;
        };
        core.Children.Add(Toggle("使用 AI 模型", store.Online, updateEnabled, out connected));
        core.Children.Add(Spaced(explanation, 0, 3, 0, 2));
        fields.Children.Add(PanelBox(core, "surface", 12, new Thickness(12, 6, 12, 8), "line"));
        fields.Children.Add(offline);

        var vision = Label("", 12, "muted");
        Action updateVision = delegate {
            string id = model.Text.Trim();
            if (id.Length == 0) id = ChatStore.DefaultModel(service);
            vision.Text = ChatStore.SupportsWindow(service, id)
                ? "可用「帮我看看」。每次只在你预览并确认后发送一张窗口画面。"
                : "当前仅支持文字聊天。看图可选 OpenAI 的 gpt-6-luna 或本机的 qwen2.5vl。";
        };
        model.TextChanged += delegate { if (!rebuilding) updateVision(); };
        updateVision();
        modelControls.Children.Add(Spaced(Segments(labels, selected, delegate(int n) {
            if (services[n] == service) return;
            rebuilding = true;
            service = services[n];
            bool original = service == store.Provider;
            key.Clear();
            erase = false;
            endpoint.Text = original ? store.Endpoint : ChatStore.DefaultEndpoint(service);
            model.Text = original ? store.Model : ChatStore.DefaultModel(service);
            sharing.IsChecked = original && connected.IsChecked == true && store.ShareMemories;
            proactive.IsChecked = original && connected.IsChecked == true && store.ProactiveEnabled;
            rebuilding = false;
            updateRoute();
            updateVision();
            updateTip();
        }), 0, 8, 0, 5));
        modelControls.Children.Add(route);
        modelControls.Children.Add(AiField("服务地址", Input(endpoint, "服务地址", "https://…/v1")));
        modelControls.Children.Add(AiField("模型名称", Input(model, "模型名称", "填写服务提供的模型 ID")));
        modelControls.Children.Add(Spaced(vision, 0, 5, 0, 0));
        var keyName = Sides(Label("API 密钥", 13, "ink", true), clearKey);
        modelControls.Children.Add(Spaced(keyName, 0, 7, 0, 3));
        modelControls.Children.Add(Input(key, "API 密钥", "输入密钥"));
        modelControls.Children.Add(Spaced(keyTip, 0, 5, 0, 7));
        var shareBlock = new StackPanel();
        shareBlock.Children.Add(privacy);
        shareBlock.Children.Add(Spaced(shareDetails, 0, 2, 0, 0));
        shareBlock.Children.Add(Spaced(careBlock, 0, 8, 0, 0));
        modelControls.Children.Add(PanelBox(shareBlock, "surface", 10, new Thickness(11, 6, 11, 10), "line"));
        fields.Children.Add(modelControls);
        endpoint.TextChanged += delegate {
            if (rebuilding) return;
            // Never carry a newly typed credential into a different service address.
            key.Clear();
            sharing.IsChecked = false;
            proactive.IsChecked = false;
            updateTip();
        };
        model.TextChanged += delegate { if (!rebuilding) proactive.IsChecked = false; };
        key.PasswordChanged += delegate {
            if (rebuilding) return;
            erase = false;
            updateTip();
        };
        var actions = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
        var buttons = Row();
        test = TextButton("测试连接", async delegate {
            if (busy || connected.IsChecked != true) return;
            busy = true;
            fields.IsEnabled = save.IsEnabled = test.IsEnabled = false;
            status.Text = "正在连接……";
            try
            {
                string result = await store.TestAsync(service, endpoint.Text, model.Text, readKey());
                if (!closing) ShowNotice(result);
            }
            catch (InvalidOperationException ex) { if (!closing) ShowNotice(ex.Message, true); }
            catch (Exception) { if (!closing) ShowNotice("测试失败，请检查服务配置。", true); }
            finally
            {
                busy = false;
                if (!closing)
                {
                    fields.IsEnabled = save.IsEnabled = true;
                    test.IsEnabled = connected.IsChecked == true;
                    status.Text = testTip;
                }
            }
        }, "soft");
        Action apply = delegate {
            bool online = connected.IsChecked == true;
            // Hidden fields are never saved. An unchanged dialog should not interrupt a reply.
            if (!online && !store.HasKey)
            {
                if (store.Online) store.Configure(false, store.Provider, store.Endpoint, store.Model, null);
            }
            else
            {
                string submitted = readKey();
                if (online != store.Online || !sameService() || model.Text.Trim() != store.Model || submitted != null)
                    store.Configure(online, service, endpoint.Text, model.Text, submitted);
            }
            store.ShareMemories = online && sharing.IsChecked == true;
            store.ConfigureProactive(online && proactive.IsChecked == true, online ? limit : store.DailyLimit);
            Close();
        };
        save = TextButton("保存设置", delegate {
            if (busy) return;
            bool online = connected.IsChecked == true;
            bool allowCare = proactive.IsChecked == true;
            bool optIn = online && (!store.Online || !sameService() || sharing.IsChecked == true && !store.ShareMemories ||
                allowCare && (!store.ProactiveEnabled || model.Text.Trim() != store.Model || limit > store.DailyLimit));
            if (optIn)
            {
                string scope = "接收方为 " + Recipient(service, endpoint.Text.Trim()) + "。\n" +
                    ScopeText + (sharing.IsChecked == true ? "\n" + MemoryScope : "") +
                    (allowCare ? "\n" + CareScope(sharing.IsChecked == true) + "每日最多 " + limit + " 次，失败也计次，可能产生费用。" : "") +
                    "\n连接失败时会自动使用离线回复。";
                var info = Label(scope, 13, "muted");
                info.LineHeight = 22;
                Sheet("启用所选模型？", info, "确认启用", apply, false, null);
            }
            else
            {
                try { apply(); }
                catch (InvalidOperationException ex) { ShowNotice(ex.Message, true); }
                catch (Exception) { ShowNotice("保存失败，请检查本机存储和服务设置。", true); }
            }
        }, "main");
        test.MinHeight = save.MinHeight = 34;
        buttons.Children.Add(test);
        buttons.Children.Add(Spaced(TextButton("取消", RequestHide), 7, 0, 0, 0));
        buttons.Children.Add(Spaced(save, 7, 0, 0, 0));
        DockPanel.SetDock(buttons, Dock.Right);
        actions.Children.Add(buttons);
        actions.Children.Add(status);
        DockPanel.SetDock(actions, Dock.Bottom);
        host.Children.Add(actions);
        host.Children.Add(Scroller(fields));
        updateEnabled(store.Online);
        updateRoute();
        updateTip();
        stage.Children.Add(host);
        string last = store.LastStatus;
        if (last.Contains("本次由离线") || last.Contains("重新确认")) ShowNotice(last, true);
    }
}
