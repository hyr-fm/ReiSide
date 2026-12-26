using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

internal sealed partial class Pet
{
    void DisplayReminders()
    {
        if (!life.ShowReminders || !IsVisible || hidden || fullscreen || leaving || dialog != null)
        {
            if (reminders != null && reminders.IsVisible) reminders.Hide();
            return;
        }
        if (reminders == null)
        {
            reminders = new ReminderWindow(life, DisplayReminders, AcceptReminder) { Owner = this };
            if (testing) reminders.Opacity = 0;
        }
        reminders.Present(actor.Zoom, life.DeferReminders);
    }

    void AcceptReminder(WorkReminder item)
    {
        bool free = elapsed.Elapsed.TotalSeconds >= until && !pressed && (chat == null || !chat.IsVisible);
        life.AcceptReminder(item, free);
    }
}

// Deferred markers pass clicks to the player. Cards and ordinary markers are
// usable even if the pet is click-through, without activating this window.
internal sealed class ReminderWindow : Window
{
    const int CardWidth = 244;
    readonly StackPanel panel = new StackPanel();
    readonly Entry water, rest;
    Rect anchor,previousArea,previousSpeech,previousChat;

    internal ReminderWindow(Life life, Action refresh, Action<WorkReminder> accept)
    {
        Title = "工作提醒";
        ShowInTaskbar = ShowActivated = Focusable = false;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
        FontSize = 13;
        UseLayoutRounding = true;
        Content = panel;
        water = new Entry(panel, life.WaterReminder, true, refresh, accept);
        rest = new Entry(panel, life.RestReminder, false, refresh, accept);
        SourceInitialized += delegate {
            Shell.Init(this);
            Shell.Pass(this, !panel.IsEnabled);
            ((HwndSource)PresentationSource.FromVisual(this)).AddHook(NoActivate);
        };
    }

    static IntPtr NoActivate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x21) return IntPtr.Zero; // WM_MOUSEACTIVATE
        handled = true;
        return new IntPtr(3); // MA_NOACTIVATE, still deliver the mouse click
    }

    internal void Present(double zoom, bool passive)
    {
        // The same small marker can become actionable on pause without a resize.
        bool interactive = !passive;
        if (panel.IsEnabled != interactive)
        {
            panel.IsEnabled = interactive;
            Shell.Pass(this, passive);
        }
        var pet = (Pet)Owner;
        Rect bounds = pet.Figure, speech = pet.SpeechBounds, chat = pet.QuickBounds;
        Rect area = Shell.Here(Owner);
        if (IsVisible && anchor == bounds && previousArea == area && previousSpeech == speech &&
            previousChat == chat && Topmost == Owner.Topmost && water.Current && rest.Current) return;
        anchor = bounds; previousArea = area; previousSpeech = speech; previousChat = chat;
        double right = bounds.Right;
        // Pick the same side for a small marker as for the expanded card.
        bool left = bounds.Left - area.Left >= CardWidth + 8 || bounds.Left - area.Left > area.Right - right;
        panel.HorizontalAlignment = left ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        water.Update(panel.HorizontalAlignment);
        rest.Update(panel.HorizontalAlignment);
        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        // Changing Width can synchronously remeasure against the old height.
        // Snapshot both dimensions before resizing a marker back into a card.
        Size desired = panel.DesiredSize;
        Width = desired.Width;
        Height = desired.Height;
        double x = left ? bounds.Left - Width - 6 : right + 6;
        double y = bounds.Bottom - Math.Min(120 * zoom,bounds.Height*.6) - Height / 2;
        Rect target=PanelPlacement.Fit(area,new Rect(Math.Round(x),Math.Round(y),Width,Height),bounds,chat,speech);
        Left=target.Left; Top=target.Top;
        Topmost = Owner.Topmost;
        if (!IsVisible) Show();
    }

    sealed class Entry
    {
        readonly WorkReminder reminder;
        readonly Border card;
        readonly Button marker;
        readonly string title;
        readonly Action refresh;

        public Entry(Panel panel, WorkReminder timer, bool drink, Action redraw, Action<WorkReminder> accept)
        {
            reminder = timer;
            refresh = redraw;
            title = drink ? "喝水" : "休息";
            string invitation = drink ? "喝点水吧" : "一起歇一会儿吧";
            Brush accent = Options.Paint(drink ? 0x21638C : 0x834F35);
            Brush tint = Options.Paint(drink ? 0xDBF0FF : 0xFFEBD9);
            var body = new StackPanel();
            card = new Border {
                Width = CardWidth, Margin = new Thickness(0, 3, 0, 3), Padding = new Thickness(12, 10, 12, 12),
                CornerRadius = new CornerRadius(14), Background = Brushes.White,
                BorderBrush = Options.Paint(drink ? 0x7CAED0 : 0xD5A37F), BorderThickness = new Thickness(1),
                Child = body
            };
            card.MouseEnter += delegate { timer.Hovered = true; };
            card.MouseLeave += delegate { timer.Hovered = false; };
            var header = new DockPanel();
            var fold = Command("收起", false, 32, timer.Collapse);
            fold.ToolTip = "先收起来";
            fold.Content = new Path {
                Width = 16, Height = 16, Stroke = accent, StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, Data = Geometry.Parse("M3,10 L8,5 L13,10")
            };
            DockPanel.SetDock(fold, Dock.Right);
            header.Children.Add(fold);
            header.Children.Add(new Border {
                Width = 32, Height = 32, Background = tint, CornerRadius = new CornerRadius(16),
                Child = Icon(drink, accent)
            });
            header.Children.Add(new TextBlock {
                Text = invitation, Foreground = accent, FontSize = 16,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0)
            });
            body.Children.Add(header);
            var actions = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var yes = Command("好的", true, 76, delegate { accept(timer); });
            yes.Background = accent;
            actions.Children.Add(yes);
            var later = Command(WorkReminder.SnoozeMinutes + " 分钟后再叫我", false, 134, timer.Snooze);
            later.Margin = new Thickness(8, 0, 0, 0);
            later.Foreground = accent;
            later.Background = tint;
            actions.Children.Add(later);
            body.Children.Add(actions);
            panel.Children.Add(card);

            marker = Command("展开", true, 80, timer.Expand);
            marker.Background = accent;
            marker.Margin = card.Margin;
            marker.ToolTip = invitation;
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(Icon(drink, Brushes.White));
            label.Children.Add(new TextBlock { Text = title, Margin = new Thickness(6, 0, 0, 0) });
            marker.Content = label;
            panel.Children.Add(marker);
        }

        Button Command(string caption, bool primary, int width, Action click)
        {
            var button = Options.ActionButton(caption, primary);
            button.Focusable = false;
            button.Cursor = Cursors.Hand;
            button.Width = button.MinWidth = width;
            AutomationProperties.SetName(button, title + "，" + caption);
            button.Click += delegate { click(); refresh(); };
            return button;
        }

        static Path Icon(bool drink, Brush stroke)
        {
            return new Path {
                Stroke = stroke, StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse(drink
                    ? "M10,1.5 C8,5 3.5,8.5 3.5,12 A6.5,6.5 0 0 0 16.5,12 C16.5,8.5 12,5 10,1.5 Z M7,12 Q7,14 9,15"
                    : "M1.5,10 Q10,-2 18.5,10 Q10,22 1.5,10 Z M13,10 A3,3 0 1 1 7,10 A3,3 0 1 1 13,10")
            };
        }

        public void Update(HorizontalAlignment side)
        {
            marker.HorizontalAlignment = side;
            card.Visibility = reminder.Expanded ? Visibility.Visible : Visibility.Collapsed;
            marker.Visibility = reminder.Pending && !reminder.Expanded ? Visibility.Visible : Visibility.Collapsed;
        }

        public bool Current
        {
            get { return card.IsVisible == reminder.Expanded && marker.IsVisible == (reminder.Pending && !reminder.Expanded); }
        }
    }
}
