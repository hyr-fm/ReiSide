using System;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class ChatWindow
{
    private bool quick;
    internal bool IsQuick { get { return quick; } }
    private Button quickButton;
    private FrameworkElement quickBar, chatTools;
    private TextBlock quickStatus;

    private FrameworkElement QuickHeader()
    {
        var title = Row();
        title.Children.Add(Spaced(Portrait(26), 0, 0, 8, 0));
        title.Children.Add(Label("快捷聊天", 14, "ink", true));
        quickStatus = Label("", 12, "muted");
        title.Children.Add(Spaced(quickStatus, 9, 0, 0, 0));

        var actions = Row();
        var expand = Row();
        expand.Children.Add(Spaced(Symbol("expand", 13, "accentInk"), 0, 0, 5, 0));
        expand.Children.Add(Label("展开", 13, "accentInk"));
        var button = ButtonOf("展开完整聊天", expand, delegate { OpenPage("chat"); });
        button.ToolTip = "展开完整聊天，查看全部回复";
        actions.Children.Add(button);
        actions.Children.Add(Tool("close", "收起窗口（Esc）", RequestHide, true));
        return Spaced(Sides(title, actions), 14, 8, 10, 0);
    }

    private void QuickStatus()
    {
        if (!quick) return;
        quickStatus.Text = busy ? "她正在想……" : store.Online ? "模型已启用" : "本机对话";
    }

    private void SetQuick(bool compact)
    {
        if (compact)
        {
            Remember();
            hadPosition = false;
        }
        quick = compact;
        quickBar.Visibility = quick ? Visibility.Visible : Visibility.Collapsed;
        heading.Visibility = grips.Visibility = nav.Visibility = quick ? Visibility.Collapsed : Visibility.Visible;
        if (quick)
        {
            MinWidth = MinHeight = 0;
            SizeToContent = SizeToContent.Height;
            QuickStatus();
        }
        else
        {
            SizeToContent = SizeToContent.Manual;
            Topmost = false;
            LimitSize();
            Width = ReadSize("chatWidth", 428);
            Height = ReadSize("chatHeight", 570);
        }
    }

    private void LayoutConversation()
    {
        threadScroll.Visibility = chatTools.Visibility = quick ? Visibility.Collapsed : Visibility.Visible;
        composer.MinHeight = quick ? 20 : 35;
        composer.MaxHeight = quick ? 64 : 104;
        if (quick) ComposerState();
        else RefreshThread(false);
    }

    internal void FollowPet(Window pet)
    {
        if (!quick || closing) return;
        bool beside = pet != null && pet.IsVisible;
        Rect area = beside ? Shell.Here(pet) : SystemParameters.WorkArea;
        Topmost = beside && pet.Topmost;
        MaxWidth = area.Width;
        MaxHeight = area.Height;
        Width = Math.Min(364, area.Width);
        double height = Math.Min(area.Height, ActualHeight > 0 ? ActualHeight : 116);
        var anchor = beside ? new Rect(pet.Left, pet.Top, pet.Width, pet.Height)
            : new Rect(area.Right - 16, area.Bottom - 16, 0, 0);
        // The pet can move across monitors. Stay inside its work area even when
        // the cursor (for example, a click on the tray icon) is on another one.
        double left = anchor.Left - area.Left, right = area.Right - anchor.Right;
        double x = left >= right ? anchor.Left - Width : anchor.Right;
        double y = anchor.Bottom - height;
        if (Math.Max(left, right) < Width)
        {
            x = anchor.Left + (anchor.Width - Width) / 2;
            if (anchor.Top - area.Top >= height) y = anchor.Top - height;
            else if (area.Bottom - anchor.Bottom >= height) y = anchor.Bottom;
        }
        Left = Math.Max(area.Left, Math.Min(x, area.Right - Width));
        Top = Math.Max(area.Top, Math.Min(y, area.Bottom - height));
    }
}
