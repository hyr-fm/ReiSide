using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

internal sealed partial class ChatWindow : Window
{
    private readonly ChatStore store;
    private readonly Action<string> onReply;
    private readonly bool connection;
    public event Action<string> MoodChanged;
    public event Action<string> RepliedTo;

    private readonly Grid root = new Grid(), stage = new Grid(), overlay = new Grid();
    private readonly DockPanel surface = new DockPanel();
    private readonly Grid grips = new Grid();
    private readonly FrameworkElement heading;
    private readonly TextBlock days = Label("", 12, "muted");
    private readonly UniformGrid tabs = new UniformGrid { Rows = 1, Columns = 3 };
    private readonly TextBlock noticeText = Label("", 12);
    private readonly DispatcherTimer collapse = new DispatcherTimer();
    private readonly DispatcherTimer dismiss = new DispatcherTimer();
    private Border nav, banner;
    private Button themeButton;
    private bool dark, closing, busy, hadPosition, resized;
    private int menuDepth;
    private string page = "", draft = "";
    private Action abortEdit;
    private PasswordBox password;
    private TextBox composer;
    private Rect work;

    public ChatWindow(ChatStore store, Action<string> onReply) : this(store, onReply, false) { }

    public static void ShowConnection(Window owner, ChatStore store)
    {
        // This modal has its own visual tree and controls. It never opens or repurposes
        // the companion panel, including when that panel contains an unsent draft.
        var dialog = new ChatWindow(store, null, true);
        if (owner != null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.Topmost = owner.Topmost;
            dialog.work = Shell.Here(owner);
            dialog.LimitSize();
            dialog.Left = owner.Left + (owner.ActualWidth - dialog.Width) / 2;
            dialog.Top = owner.Top + (owner.ActualHeight - dialog.Height) / 2;
            dialog.Clamp();
        }
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try { dialog.ShowDialog(); }
        finally { dialog.StopPanel(); }
    }

    private ChatWindow(ChatStore store, Action<string> onReply, bool connection)
    {
        if (store == null) throw new ArgumentNullException("store");
        this.store = store;
        this.onReply = onReply;
        this.connection = connection;
        Title = connection ? CompanionName.Product + " · AI 连接" : CompanionName.Display + " · 陪伴";
        FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        FontSize = 14;
        WindowStyle = WindowStyle.None;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStartupLocation = WindowStartupLocation.Manual;
        work = SystemParameters.WorkArea;
        LimitSize();
        Width = connection ? 456 : ReadSize("chatWidth", 428);
        Height = connection ? (store.Online || store.HasKey ? 650 : 410) : ReadSize("chatHeight", 570);
        Theme(store.ReadUi("chatDark", "0") == "1");
        Resources[typeof(ScrollBar)] = ScrollStyle();

        var shadow = PanelBox(null, "panel", 17, new Thickness(0));
        shadow.Effect = new DropShadowEffect {
            Color = Color.FromRgb(29, 52, 82), BlurRadius = 12, ShadowDepth = 2, Opacity = .24
        };
        shadow.Margin = new Thickness(7);
        shadow.Opacity = .22;
        shadow.IsHitTestVisible = false;
        root.Children.Add(shadow);
        var main = PanelBox(surface, "panel", 17, new Thickness(0), "outline");
        main.Margin = new Thickness(7);
        root.Children.Add(main);
        // Only the top band starts a move. The composer and journal remain selectable.
        heading = connection ? ConnectionTitle() : Header();
        DockPanel.SetDock(heading, Dock.Top);
        surface.Children.Add(heading);
        if (!connection)
        {
            quickBar = QuickHeader();
            quickBar.Visibility = Visibility.Collapsed;
            DockPanel.SetDock(quickBar, Dock.Top);
            surface.Children.Add(quickBar);
            SizeChanged += delegate { if (quick) FollowPet(Companion); };
        }
        nav = PanelBox(tabs, "subtle", 11, new Thickness(3), "line");
        nav.Margin = new Thickness(14, 0, 14, 0);
        DockPanel.SetDock(nav, Dock.Top);
        if (!connection) surface.Children.Add(nav);
        banner = PanelBox(noticeText, "tag", 9, new Thickness(10, 7, 10, 7));
        banner.Visibility = Visibility.Collapsed;
        banner.Margin = new Thickness(16, 9, 16, 0);
        banner.IsHitTestVisible = false;
        DockPanel.SetDock(banner, Dock.Top);
        surface.Children.Add(banner);
        surface.Children.Add(stage);
        overlay.Visibility = Visibility.Collapsed;
        overlay.Margin = new Thickness(8);
        KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
        root.Children.Add(overlay);
        Grip();
        Content = root;

        collapse.Interval = TimeSpan.FromMilliseconds(900);
        collapse.Tick += delegate {
            collapse.Stop();
            if (!IsActive && CanCollapse()) HidePanel();
        };
        dismiss.Interval = TimeSpan.FromSeconds(4);
        dismiss.Tick += delegate { ClearNotice(); };
        Activated += delegate { collapse.Stop(); RefreshSharingTip(); QuickStatus(); };
        Deactivated += delegate { ScheduleCollapse(); };
        ContextMenuOpening += delegate { menuDepth++; collapse.Stop(); };
        ContextMenuClosing += delegate { menuDepth = Math.Max(0, menuDepth - 1); ScheduleCollapse(); };
        Closing += InterceptClose;
        IsVisibleChanged += delegate {
            if (!IsVisible && windowShare != null) CloseSheet();
        };
        PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (abortEdit != null) abortEdit();
            else if (!DismissPhrases()) RequestHide();
        };
        Closed += delegate { StopPanel(); };
        if (connection)
        {
            page = "connection";
            ProviderPage();
        }
    }

    private void LimitSize()
    {
        MinWidth = Math.Min(348, work.Width);
        MinHeight = Math.Min(410, work.Height);
        MaxWidth = Math.Min(860, work.Width);
        MaxHeight = Math.Min(1120, work.Height);
    }

    private double ReadSize(string key, double fallback)
    {
        double n;
        return double.TryParse(store.ReadUi(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out n)
          && n > 0 && n < 4096 ? n : fallback;
    }

    private void Remember()
    {
        if (connection || quick || !hadPosition) return;
        store.SaveUi("chatWidth", Width.ToString("R", CultureInfo.InvariantCulture));
        store.SaveUi("chatHeight", Height.ToString("R", CultureInfo.InvariantCulture));
        store.SaveUi("chatX", Left.ToString("R", CultureInfo.InvariantCulture));
        store.SaveUi("chatY", Top.ToString("R", CultureInfo.InvariantCulture));
        store.Flush();
    }

    private Window Companion
    {
        get
        {
            var pet = Application.Current == null ? null : Application.Current.MainWindow;
            return pet == this ? null : pet;
        }
    }

    private void Place()
    {
        var pet = Companion;
        work = Shell.Area(pet);
        LimitSize();
        if (!hadPosition)
        {
            double x = 0, y = 0;
            bool saved = double.TryParse(store.ReadUi("chatX",""), NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && double.TryParse(store.ReadUi("chatY",""), NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                && Math.Abs(x) < 100000 && Math.Abs(y) < 100000;
            if (!saved && pet != null && pet.IsVisible)
            {
                x = pet.Left - Width + 8;
                if (x < work.Left) x = pet.Left + pet.Width - 8;
                y = pet.Top + pet.Height - Height;
            }
            else if (!saved)
            {
                x = work.Right - Width - 38;
                y = work.Bottom - Height - 20;
            }
            Left = x; Top = y;
            hadPosition = true;
        }
        Clamp();
    }

    private void Clamp()
    {
        Rect r = Shell.Clamp(this, new Rect(Left, Top, Width, Height));
        Left = r.Left;
        Top = r.Top;
    }

    private FrameworkElement ConnectionTitle()
    {
        var bar = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(14, 13, 13, 3) };
        var close = Tool("close", "关闭连接设置", RequestHide, true);
        DockPanel.SetDock(close, Dock.Right);
        bar.Children.Add(close);
        bar.Children.Add(Spaced(Tool("back", "返回设置", RequestHide), 0, 0, 6, 0));
        bar.Children.Add(Label(Title, 17, "ink", true));
        MakeDraggable(bar);
        return bar;
    }

    private FrameworkElement Header()
    {
        var bar = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(18, 13, 12, 12) };
        var buttons = Row();
        quickButton = TextButton("快捷聊天", delegate { OpenPage("quick"); });
        quickButton.ToolTip = "回到她身旁继续聊";
        buttons.Children.Add(quickButton);
        themeButton = Tool(dark ? "sun" : "moon", dark ? "切换浅色" : "切换深色", delegate {
            Theme(!dark);
            store.SaveUi("chatDark", dark ? "1" : "0");
            store.Flush();
        });
        buttons.Children.Add(themeButton);
        buttons.Children.Add(Tool("close", "收起窗口（Esc）", RequestHide, true));
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(buttons);
        bar.Children.Add(Spaced(Portrait(44), 0, 0, 11, 0));
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(Label(CompanionName.Display, 17, "ink", true));
        var subline = Row();
        var serial = Label("00", 11.5, "accentInk", true);
        serial.FontFamily = new FontFamily("Consolas");
        subline.Children.Add(serial);
        var slashes = new System.Windows.Shapes.Path {
            Data = Geometry.Parse("M0,8 L3,0 H5 L2,8 Z M4,8 L7,0 H9 L6,8 Z"),
            VerticalAlignment = VerticalAlignment.Center
        };
        slashes.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "ruby");
        subline.Children.Add(Spaced(slashes, 5, 0, 6, 0));
        subline.Children.Add(days);
        names.Children.Add(Spaced(subline, 0, 2, 0, 0));
        bar.Children.Add(names);
        MakeDraggable(bar);
        return bar;
    }

    private void MakeDraggable(DockPanel bar)
    {
        bar.ToolTip = "拖动顶部可移动窗口";
        bar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
            if (e.Handled || e.LeftButton != MouseButtonState.Pressed) return;
            e.Handled = true;
            try { DragMove(); } catch (InvalidOperationException) { }
            if (!closing) { work = Shell.Area(this); LimitSize(); Clamp(); Remember(); }
        };
    }

    private void Grip()
    {
        root.Children.Add(grips);
        var lines = new System.Windows.Shapes.Path {
            Data = Geometry.Parse("M1,8 L8,1 M6,8 L8,6"), StrokeThickness = 1.4,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0,0,16,15), IsHitTestVisible = false
        };
        lines.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "faint");
        grips.Children.Add(lines);
        // Transparent hit targets along all edges, with a larger corner grip.
        for (int h = -1; h <= 1; h++) for (int v = -1; v <= 1; v++)
        {
            if (h == 0 && v == 0) continue;
            int x = h, y = v;
            bool corner = x != 0 && y != 0;
            var handle = new FrameworkElementFactory(typeof(Border));
            handle.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var thumb = new Thumb {
                Cursor = x == 0 ? Cursors.SizeNS : y == 0 ? Cursors.SizeWE :
                    x == y ? Cursors.SizeNWSE : Cursors.SizeNESW,
                HorizontalAlignment = x == 0 ? HorizontalAlignment.Stretch :
                    x < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                VerticalAlignment = y == 0 ? VerticalAlignment.Stretch :
                    y < 0 ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                Margin = new Thickness(4), Focusable = false,
                Template = new ControlTemplate(typeof(Thumb)) { VisualTree = handle },
                ToolTip = "拖动调整大小"
            };
            int size = (x == 1 && y == 1) ? 21 : corner ? 12 : 8;
            if (x != 0) thumb.Width = size;
            if (y != 0) thumb.Height = size;
            double left = 0, top = 0, width = 0, height = 0;
            Point pointer = new Point();
            thumb.DragStarted += delegate {
                pointer = Shell.Cursor(this);
                left = Left; top = Top; width = Width; height = Height;
            };
            thumb.DragDelta += delegate {
                var delta = Shell.Cursor(this) - pointer;
                if (x != 0)
                {
                    double space = x < 0 ? left + width - work.Left : work.Right - left;
                    Width = Math.Max(MinWidth, Math.Min(Math.Min(MaxWidth, space), width + x * delta.X));
                    if (x < 0) Left = left + width - Width;
                }
                if (y != 0)
                {
                    double space = y < 0 ? top + height - work.Top : work.Bottom - top;
                    Height = Math.Max(MinHeight, Math.Min(Math.Min(MaxHeight, space), height + y * delta.Y));
                    if (y < 0) Top = top + height - Height;
                }
            };
            thumb.DragCompleted += delegate { resized = true; Clamp(); Remember(); };
            grips.Children.Add(thumb);
        }
    }

    private void HeaderState()
    {
        days.Text = "相伴第 " + store.Days + " 天";
    }

    private void Tabs()
    {
        tabs.Children.Clear();
        nav.Visibility = quick || page == "intro" ? Visibility.Collapsed : Visibility.Visible;
        quickButton.Visibility = page == "chat" ? Visibility.Visible : Visibility.Collapsed;
        string[] ids = { "chat", "diary", "memory" };
        string[] captions = { "聊天", "日记", "记忆" };
        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i], caption = captions[i];
            bool selected = id == page;
            string color = selected ? "accentInk" : "muted";
            var label = Row();
            label.Children.Add(Spaced(Symbol(id, 15, color), 0, 0, 5, 0));
            label.Children.Add(Label(caption, 13, color, selected));
            var tab = ButtonOf(caption, label, delegate { RequestPage(id); }, selected ? "active" : "transparent", "tag", 8);
            tab.MinHeight = 32;
            tab.Padding = new Thickness(2, 4, 2, 4);
            tabs.Children.Add(tab);
        }
    }

    public void OpenPage(string target)
    {
        if (closing || connection || target == "ai" || target == "connection") return;
        // Switching layouts must also work while a reply is in flight. Keep the
        // live composer, pending message and callbacks attached to this window.
        bool compact = target == "quick";
        if (compact) target = "chat";
        if (overlay.Visibility != Visibility.Visible && (!busy || target == "chat"))
        {
            if (!compact && target == "chat" && store.FirstRun && page != "chat") target = "intro";
            bool switching = quick != compact;
            if (switching) SetQuick(compact);
            if (target != "chat" || page != "chat" || managing)
            {
                if (compact) managing = false;
                RequestPage(target);
            }
            else if (switching) LayoutConversation();
        }
        if (quick) FollowPet(Companion);
        else if (!IsVisible || !hadPosition) Place();
        WindowState = WindowState.Normal;
        if (!IsVisible) Show();
        Activate();
        if (overlay.Visibility != Visibility.Visible && page == "chat" && composer != null)
        {
            HeaderState();
            composer.Focus();
            if (!quick) threadScroll.ScrollToEnd();
        }
    }

    private void RequestPage(string target)
    {
        if (busy || connection || target == page && IsActive && page == "intro") return;
        Navigate(target);
    }

    private void Navigate(string target)
    {
        ClearNotice();
        if (connection) return;
        stage.Children.Clear();
        composer = null;
        page = target;
        if (page != "intro" && page != "memory" && page != "diary") page = "chat";
        HeaderState();
        Tabs();
        switch (page)
        {
            case "intro": Intro(); break;
            case "diary": Journal(); break;
            case "memory": Memory(); break;
            default: Conversation(); break;
        }
        ScheduleCollapse();
    }

    private void ShowNotice(string text, bool error = false)
    {
        noticeText.Text = text;
        noticeText.SetResourceReference(TextBlock.ForegroundProperty, error ? "ruby" : "accentInk");
        banner.SetResourceReference(Border.BackgroundProperty, error ? "blush" : "tag");
        banner.Visibility = Visibility.Visible;
        dismiss.Stop();
        dismiss.Start();
    }

    private void ClearNotice() { dismiss.Stop(); banner.Visibility = Visibility.Collapsed; }

    private bool CanCollapse()
    {
        return !closing && IsVisible && page == "chat" && !busy && !managing && string.IsNullOrEmpty(draft)
            && overlay.Visibility != Visibility.Visible && menuDepth == 0;
    }

    private void ScheduleCollapse()
    {
        collapse.Stop();
        if (!IsActive && CanCollapse()) collapse.Start();
    }

    private void RequestHide()
    {
        if (abortEdit != null) { abortEdit(); return; }
        if (connection) { Close(); return; }
        HidePanel();
    }

    private void HidePanel()
    {
        if (closing) return;
        collapse.Stop();
        menuDepth = 0;
        ClearNotice();
        Remember();
        Hide();
    }

    private void InterceptClose(object sender, CancelEventArgs e)
    {
        if (connection || closing || Dispatcher.HasShutdownStarted) return;
        e.Cancel = true;
        RequestHide();
    }

    private void StopPanel()
    {
        if (closing) return;
        closing = true;
        if (windowShare != null) CloseSheet();
        collapse.Stop();
        dismiss.Stop();
        if (password != null) password.Clear();
        Remember();
        if (!connection) store.Flush();
    }

    public void ShutdownPanel()
    {
        if (closing) return;
        StopPanel();
        Close();
    }
}
