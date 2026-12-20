using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class ChatWindow
{
    private static StackPanel AiField(string caption, FrameworkElement field)
    {
        var stack = new StackPanel();
        stack.Children.Add(Spaced(Label(caption, 13, "ink", true), 0, 0, 0, 5));
        stack.Children.Add(field);
        return Spaced(stack, 0, 10, 0, 0);
    }

    private const string ScopeText =
        "发送当前消息、这次连接中最近 8 条在线对话，以及角色、时段和亲近程度提示。离线聊天与日记不会发送。";
    private const string MemoryScope =
        "同时提供昵称、喜好、相识天数和最近 8 条记忆。";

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
        CheckBox connected, sharing;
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
        var privacy = Toggle("向模型分享记忆", store.ShareMemories, delegate(bool value) {
            shareDetails.SetResourceReference(TextBlock.ForegroundProperty, value ? "accentInk" : "muted");
        }, out sharing);
        Action updateRoute = delegate {
            route.Text = service == "Local" ? "仅连接本机。请先启动兼容的模型服务。" :
                service == "Custom" ? "使用兼容 Chat Completions 的接口。远程地址需 HTTPS。" :
                "使用 " + service + " 官方地址。第三方服务请选择「自定义」。";
        };
        Action<bool> updateEnabled = delegate(bool value) {
            bool compact = !value && !store.HasKey;
            modelControls.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            offline.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            if (compact)
            {
                key.Clear();
                sharing.IsChecked = false;
            }
            if (IsLoaded && !resized)
            {
                Height = compact ? 410 : 650;
                Clamp();
            }
            explanation.Text = value ? ScopeText : "使用本机对话，不会向模型发送消息。开启后可选择服务，连接失败时自动回到离线回复。";
            if (test != null)
            {
                test.IsEnabled = value && !busy;
                test.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
            privacy.IsEnabled = value;
            privacy.Opacity = value ? 1 : .55;
        };
        core.Children.Add(Toggle("使用 AI 模型", store.Online, updateEnabled, out connected));
        core.Children.Add(Spaced(explanation, 0, 3, 0, 2));
        fields.Children.Add(PanelBox(core, "surface", 12, new Thickness(12, 9, 12, 11), "line"));
        fields.Children.Add(offline);

        modelControls.Children.Add(Spaced(Segments(labels, selected, delegate(int n) {
            if (services[n] == service) return;
            rebuilding = true;
            service = services[n];
            bool original = service == store.Provider;
            key.Clear();
            erase = false;
            endpoint.Text = original ? store.Endpoint : ChatStore.DefaultEndpoint(service);
            model.Text = original ? store.Model : ChatStore.DefaultModel(service);
            sharing.IsChecked = original && store.ShareMemories;
            rebuilding = false;
            updateRoute();
            updateTip();
        }), 0, 11, 0, 7));
        modelControls.Children.Add(route);
        modelControls.Children.Add(AiField("服务地址", Input(endpoint, "服务地址", "https://…/v1")));
        modelControls.Children.Add(AiField("模型名称", Input(model, "模型名称", "填写服务提供的模型 ID")));
        var keyName = Sides(Label("API 密钥", 13, "ink", true), clearKey);
        modelControls.Children.Add(Spaced(keyName, 0, 8, 0, 4));
        modelControls.Children.Add(Input(key, "API 密钥", "输入密钥"));
        modelControls.Children.Add(Spaced(keyTip, 0, 5, 0, 7));
        var shareBlock = new StackPanel();
        shareBlock.Children.Add(privacy);
        shareBlock.Children.Add(Spaced(shareDetails, 0, 4, 0, 0));
        modelControls.Children.Add(PanelBox(shareBlock, "surface", 10, new Thickness(11, 6, 11, 10), "line"));
        modelControls.Children.Add(Spaced(Label("测试仅发送固定短句。第三方接口可能按用量计费。", 12, "muted"), 0, 10, 0, 2));
        fields.Children.Add(modelControls);
        endpoint.TextChanged += delegate {
            if (rebuilding) return;
            // Never carry a newly typed credential into a different service address.
            key.Clear();
            sharing.IsChecked = false;
            updateTip();
        };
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
                    status.Text = "";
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
            Close();
        };
        save = TextButton("保存设置", delegate {
            if (busy) return;
            bool online = connected.IsChecked == true;
            bool optIn = online && (!store.Online || !sameService() || sharing.IsChecked == true && !store.ShareMemories);
            if (optIn)
            {
                string scope = "接收方为 " + Recipient(service, endpoint.Text.Trim()) + "。\n" +
                    ScopeText + (sharing.IsChecked == true ? "\n" + MemoryScope : "") + "\n连接失败时会自动使用离线回复。";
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
