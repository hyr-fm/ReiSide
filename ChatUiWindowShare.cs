using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class ChatWindow
{
    ChatStore.WindowShare windowShare;

    void ChooseWindow()
    {
        if (closing || busy || managing || page != "chat" || windowShare != null) return;
        ClearNotice();
        try
        {
            var share = windowShare = store.BeginWindowShare();
            var list = new StackPanel();
            var choices = WindowSource.Choices();
            list.Children.Add(Spaced(Label(choices.Count == 0 ?
                "没有可选窗口。请先打开或还原要分享的应用。" :
                "窗口按前后顺序排列。点选后在本机预览一次，不会自动发送。", 13, "muted"), 0, 0, 0, 8));
            int i = 0;
            foreach (var choice in choices)
            {
                string caption = (++i) + "   " + choice.Label;
                var text = Label(caption, 13, "accentInk");
                var pick = ButtonOf(caption, text, delegate { PreviewWindow(share, choice); }, "surface");
                pick.MinHeight = 38;
                list.Children.Add(Spaced(pick, 0, 4, 0, 0));
            }
            Sheet("选择一个窗口", list, "取消", null, false, null);
        }
        catch (InvalidOperationException ex) { CloseSheet(); ShowNotice(ex.Message, true); }
        catch (Exception) { CloseSheet(); ShowNotice("暂时无法列出窗口，请稍后重试。", true); }
    }

    async void PreviewWindow(ChatStore.WindowShare share, WindowSource choice)
    {
        if (windowShare != share || closing) return;
        Sheet("正在获取单张画面", Label("仅在本机预览。", 13, "muted"), "取消", null, false, null);
        try
        {
            var bitmap = new BitmapImage();
            using (Stream png = await share.PreviewAsync(choice))
            {
                if (windowShare != share || closing) return;
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = png;
                bitmap.EndInit();
                bitmap.Freeze();
            }
            ShowWindowPreview(share, bitmap);
        }
        catch (Exception ex)
        {
            if (windowShare != share || closing) return;
            CloseSheet();
            ShowNotice(ex is InvalidOperationException ? ex.Message : "无法预览，请换一个窗口再试。", true);
        }
    }

    void ShowWindowPreview(ChatStore.WindowShare share, BitmapSource bitmap)
    {
        OpenSheet();
        var panel = new DockPanel();
        var image = new Image { Source=bitmap, Stretch=Stretch.Uniform };
        AutomationProperties.SetName(image, "窗口画面预览");
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var viewer = new ScrollViewer {
            Content=image, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled
        };
        bool zoomed = false;
        var zoom = TextButton("看原图", delegate { });
        zoom.Click += delegate {
            zoomed = !zoomed;
            image.Stretch = zoomed ? Stretch.None : Stretch.Uniform;
            viewer.HorizontalScrollBarVisibility = viewer.VerticalScrollBarVisibility =
                zoomed ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            string name = zoomed ? "看全图" : "看原图";
            ((TextBlock)zoom.Content).Text = name;
            AutomationProperties.SetName(zoom, name);
        };
        var header = new StackPanel();
        header.Children.Add(Sides(Label("确认窗口画面", 17, "ink", true), zoom));
        string route = Recipient(share.Provider, share.Endpoint) + " · " + share.Model;
        var destination = Label("发给 " + route, 13, "accentInk");
        destination.ToolTip = share.Endpoint;
        header.Children.Add(Spaced(destination, 0, 5, 0, 10));
        DockPanel.SetDock(header, Dock.Top);
        panel.Children.Add(header);
        var bottom = new StackPanel();
        bottom.Children.Add(Spaced(Label("只发送这张图和固定看图提示，可能计费。请先检查隐私信息。", 12, "muted"), 0, 10, 0, 10));
        var buttons = Row();
        var cancel = TextButton("取消", CloseSheet);
        var confirm = TextButton("仅发送这张", delegate { ConfirmWindow(share); }, "main");
        confirm.MinHeight = 34;
        confirm.IsEnabled = false;
        // A double click on a choice must not also confirm its preview.
        confirm.PreviewMouseLeftButtonDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e) {
            if (e.ClickCount > 1) e.Handled = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(Spaced(confirm, 6, 0, 0, 0));
        bottom.Children.Add(Sides(TextButton("重选", delegate { CloseSheet(); ChooseWindow(); }), buttons));
        DockPanel.SetDock(bottom, Dock.Bottom);
        panel.Children.Add(bottom);
        panel.Children.Add(PanelBox(viewer, "subtle", 8, new Thickness(4), "line"));
        var card = PanelBox(panel, "sheet", 14, new Thickness(15), "outline");
        overlay.Children.Add(Spaced(card, 12, 12, 12, 12));
        cancel.Focus();
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate {
            if (windowShare == share && image.IsVisible && image.ActualHeight > 0 && image.ActualWidth > 0)
                confirm.IsEnabled = true;
        }));
    }

    async void ConfirmWindow(ChatStore.WindowShare share)
    {
        if (windowShare != share || busy || closing || !IsVisible) return;
        busy = true;
        tabs.IsEnabled = false;
        ComposerState();
        try
        {
            var sending = share.ConfirmAsync();
            CloseSheet();
            await sending;
            if (!closing && store.LastStatus.Contains("无法写入本机"))
                ShowNotice("这段对话没能存好，请检查本机存储空间。", true);
        }
        catch (InvalidOperationException ex) { if (!closing) ShowNotice(ex.Message, true); }
        catch (Exception) { if (!closing) ShowNotice("没有收到看图回复，未重试。", true); }
        finally
        {
            busy = false;
            if (!closing)
            {
                tabs.IsEnabled = true;
                RefreshThread(false);
                if (IsActive) LaterFocus(composer);
            }
        }
    }
}
