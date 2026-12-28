using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

// Exercise the installed WPF controls with a virtual clock. Neither test
// window is visible to the user and no input is sent to the foreground app.
internal static partial class Probe
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)]
    struct NativeBounds { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out NativeBounds bounds);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

    static Window cards;
    static object rest, water;
    static void Enable(bool on)
    {
        life.GetType().GetProperty("Remind", flags).SetValue(life, on, null);
    }
    static void Begin(int r, int w)
    {
        Enable(false);
        Set(life, "RestMinutes", r);
        Set(life, "WaterMinutes", w);
        Call(life, "Act", "desk");
        Enable(true);
        Advance(0);
        Check(cards == null || !cards.IsVisible, "stale presentation");
    }
    static void Advance(double seconds, bool paused = false)
    {
        Call(life, "TickDesktop", seconds, 0u, paused, Read<bool>(pet, "fullscreen"));
        Call(pet, "DisplayReminders");
        cards = Read<Window>(pet, "reminders");
        if (cards != null && cards.IsVisible) cards.UpdateLayout();
    }
    static bool Open(object item) { return Read<bool>(item, "Expanded"); }
    static bool Pending(object item) { return Read<bool>(item, "Pending"); }
    static string Pose() { return Read<string>(life, "Pose"); }
    static Button FindButton(string label)
    {
        Button found = null;
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(cards);
        while (queue.Count > 0)
        {
            var control = queue.Dequeue();
            var button = control as Button;
            if (button != null && button.IsVisible && AutomationProperties.GetName(button) == label)
            {
                Check(found == null && !button.Focusable && button.IsEnabled, "invalid button " + label);
                found = button;
            }
            foreach (object child in LogicalTreeHelper.GetChildren(control))
                if (child is DependencyObject) queue.Enqueue((DependencyObject)child);
        }
        Check(found != null, "missing button " + label);
        return found;
    }
    static void Click(string label)
    {
        var found = FindButton(label);
        found.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        cards.UpdateLayout();
    }
    static void Capture(string name)
    {
        var panel = (FrameworkElement)cards.Content;
        cards.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => {}));
        Check(Math.Abs(cards.ActualWidth - panel.ActualWidth) < 1 && Math.Abs(cards.ActualHeight - panel.ActualHeight) < 1,
            "content clipped during resize " + name);
        Save(Render(panel, panel.ActualWidth, panel.ActualHeight, 2), name + ".png");
    }
    static void CheckWindow(bool passive = false)
    {
        Check(cards.IsVisible && cards.Opacity == 0 && !cards.ShowInTaskbar && !cards.ShowActivated, "window flags");
        var hwnd = new WindowInteropHelper(cards).Handle;
        int style = GetWindowLongW(hwnd, -20);
        Check((style & 0x080000A0) == (passive ? 0x080000A0 : 0x08000080), "activation or click-through style");
        Check(((FrameworkElement)cards.Content).IsEnabled != passive, "marker input state");
        Check(SendMessageW(hwnd, 0x21, hwnd, new IntPtr(0x02010001)).ToInt32() == 3, "mouse activation");
        Check(!cards.IsActive && GetForegroundWindow() != hwnd, "stole keyboard focus");
    }
    static void Markers(bool waterDue, bool restDue)
    {
        CheckWindow(true);
        Check(cards.Width < 120 && cards.Height < 100 && !Open(water) && !Open(rest), "card during video");
        Check(Pending(water) == waterDue && Pending(rest) == restDue, "wrong markers");
        Check(Pose() == "knees" && Read<string>(life, "Bubble") == "", "watch interrupted");
    }
    static void WatchReminders()
    {
        // Create the actual HWND for the first time while watching.
        Begin(12, 6);
        Advance(30);
        Video(life, "Playing", 30);
        Advance(329);
        Check(cards == null || !cards.IsVisible, "watch reset or early reminder");
        IntPtr foreground = GetForegroundWindow();
        Advance(1); Markers(true, false);
        Advance(360); Markers(true, true);
        Capture("watch-markers");
        Video(life, "Playing", 720);
        Video(life, "Missing", 722); Advance(2); Markers(true, true);
        Video(life, "Paused", 723); Advance(1);
        CheckWindow();
        Check(Open(water) && Open(rest) && Pose() == "knees", "pause did not release both cards while seated");
        Capture("watch-pause");
        Set(life, "Talk", 1); Set(life, "answersUntilReply", 1);
        Click("喝水，好的");
        Check(Read<string>(life, "Bubble") == "" && Read<int>(life, "answersUntilReply") == 1, "spoke on pause");
        Set(life, "Talk", 0);
        Click("休息，5 分钟后再叫我");
        Check(!cards.IsVisible && foreground == GetForegroundWindow(), "dismissal or focus on pause");
        Video(life, "Playing", 724); Advance(299);
        Check(!cards.IsVisible, "old card replayed before snooze");
        Advance(1); Markers(false, true);
        Video(life, "Ended", 1024); Advance(0);
        CheckWindow();
        Check(Open(rest) && !Pending(water) && Pose() == "stretch", "snooze on end");
        Click("休息，收起");
        for (int i = 0; i < 3; ++i)
        {
            Video(life, "Playing", 1025 + i*2); Advance(1); Markers(false, true);
            Video(life, "Paused", 1026 + i*2); Advance(1); CheckWindow();
            Check(!Pending(water) && !Open(rest) && Pose() == "knees", "folded reminder repeated");
        }
        Click("休息，展开");
        Click("休息，好的");
        Video(life, "Ended", 1031);
        Advance(53); Check(!cards.IsVisible, "water interval early after snoozing rest");
        Advance(1); Check(Open(water), "water interval lost after snoozing rest");
        Console.WriteLine("Passive markers, buffering, pause, done, snooze on end, folded marker and repeated pause OK");

        Begin(1, 2);
        Call(life, "SetWatching", true);
        Advance(60); Markers(false, true);
        Call(life, "SetSession", true, null, 60.0); Advance(600);
        Check(!cards.IsVisible, "visible while locked");
        Call(life, "SetSession", false, null, 660.0); Advance(59); Markers(false, true);
        Advance(1); Markers(true, true);
        Set(pet, "fullscreen", true);
        Call(life, "SetWatching", false); Advance(120);
        Check(!cards.IsVisible && !Open(water) && !Open(rest), "consumed cards while hidden");
        Set(pet, "fullscreen", false); Advance(0); CheckWindow();
        Check(Open(water) && Open(rest), "lost hidden exit");
        Click("喝水，好的");
        Click("休息，好的");
        Call(life, "SetWatching", true); Advance(9);
        Call(life, "SetWatching", false); Advance(9);
        Check(!cards.IsVisible, "manual exit repeated handled cards");
        Console.WriteLine("Manual watch, lock, hidden exit, both cards on return and no replay OK");

        // Manual fallback cannot infer a pause from an unrelated idle session.
        Begin(1, 2);
        Call(life, "SetWatching", true);
        Video(life, "Paused", 1); Video(life, "Paused", 2);
        Advance(60); Markers(false, true);
        Video(life, "Playing", 60); Video(life, "Paused", 61); Advance(1);
        Check(Open(rest) && !Pending(water) && Read<bool>(life, "Watching"), "manual pause lost");
        Click("休息，收起");
        Video(life, "Playing", 62); Advance(59); Markers(true, true);
        Video(life, "Ended", 121); Advance(1);
        Check(Open(water) && !Open(rest) && Read<bool>(life, "Watching"), "manual end repeated folded rest");
        Click("喝水，好的");
        Call(life, "SetWatching", false); Advance(9);
        Check(!Pending(water) && Pending(rest) && !Open(rest), "manual exit after player end");
        Console.WriteLine("Manual takeover, unrelated pauses, confirmed pause, resume and end OK");

        // Resume before either card times out. Keep the unhandled occurrence
        // available without automatically expanding or gesturing for it again.
        Begin(1, 1);
        Video(life, "Playing", 0); Advance(60); Markers(true, true);
        Video(life, "Paused", 60); Advance(0);
        Click("喝水，好的");
        Video(life, "Playing", 61); Advance(1); Markers(false, true);
        Video(life, "Paused", 62); Advance(1); CheckWindow();
        Check(!Open(rest) && Pending(rest) && !Pending(water) && Pose() == "knees", "replayed on quick resume");
        Video(life, "Playing", 63); Advance(58); Markers(true, true);
        Call(life, "SetWatching", false); Advance(0);
        Check(Open(water) && Pending(rest) && !Open(rest), "manual dismissal of automatic watch");
        Video(life, "Playing", 122); Advance(1);
        Check(Open(water) && !Open(rest), "manual dismissal overridden");
        Video(life, "Ended", 123); Advance(6);
        Console.WriteLine("Quick resume, manual dismissal and mixed old and new occurrences OK");
    }
    static void WatchOptions()
    {
        const string key = "remindWhileWatching";
        var switches = Read<Dictionary<string, CheckBox>>(frozen, "toggles");
        var hint = Read<TextBlock>(frozen, "watchHint");
        string deferred = hint.Text;
        Check(switches[key].IsChecked == false, "old settings must defer by default");
        switches["remind"].IsChecked = false;
        Check(!switches[key].IsEnabled && hint.Visibility == Visibility.Collapsed, "watch option still enabled");
        switches["remind"].IsChecked = true;
        var normal = new Dictionary<string, string>{{key, "1"}, {"talk", "0"}};
        Call(frozen, "Populate", normal);
        Check(switches[key].IsEnabled && switches[key].IsChecked == true &&
            hint.Visibility == Visibility.Visible && hint.Text != deferred, "stored switch or explanation not restored");
        Call(frozen, "Populate", (object)null);
        Check(switches[key].IsChecked == false && hint.Text == deferred, "reset defaults");
        Begin(2, 1);
        Video(life, "Playing", 0); Advance(60); Markers(true, false);
        Call(life, "Configure", normal); Advance(0); CheckWindow();
        Check(Open(water) && Pose() == "knees" && Read<string>(life, "Bubble") == "", "card interrupted watching");
        Set(life, "Talk", 1); Set(life, "answersUntilReply", 1);
        Click("喝水，好的");
        Check(Read<string>(life, "Bubble") == "" && Read<int>(life, "answersUntilReply") == 1, "spoke over video");
        Set(life, "Talk", 0);
        Advance(60); CheckWindow();
        Check(Open(water) && Open(rest) && Pose() == "knees", "two cards interrupted watching");
        Advance(7); Check(Pose() == "knees" && Read<string>(life, "Bubble") == "", "second reminder changed watch pose");
        Advance(13); Check(Pose() == "knees" && !Open(water) && !Open(rest), "normal timeout");
        Click("喝水，展开");
        Click("喝水，5 分钟后再叫我");
        Click("休息，展开");
        Click("休息，好的");
        var saved = new Dictionary<string, string>();
        Call(life, "Save", saved);
        var restarted = Make("Life", saved);
        Call(restarted, "SetWatching", true);
        Call(restarted, "Tick", 60.0, 60u, false);
        Check(Open(Read<object>(restarted, "WaterReminder")) && Read<string>(restarted, "Bubble") == "", "preference lost on restart");
        Call(life, "Configure", new Dictionary<string, string>{{key, "0"}, {"talk", "0"}});
        Advance(120); Markers(false, true);
        Enable(false); Advance(0); Video(life, "Paused", 300); Advance(1);
        Check(!cards.IsVisible && !Pending(water) && !Pending(rest), "disabled while deferred");
        Video(life, "Ended", 301); Enable(true); Advance(59);
        Check(!cards.IsVisible, "stale reminder after re-enabling");
        Console.WriteLine("Quiet normal mode, switching during playback, native card actions, restart and disable OK");
    }
    static void CheckInvitation(string name, string words)
    {
        var fold = FindButton(name + "，收起");
        var header = (Panel)fold.Parent;
        var line = (TextBlock)header.Children[header.Children.Count - 1];
        Check(line.Text == words && line.ActualWidth >= line.DesiredSize.Width &&
            fold.Content is System.Windows.Shapes.Path && (string)fold.ToolTip == "先收起来", "invitation " + name);
        foreach (string answer in new[]{"好的", "5 分钟后再叫我"})
        {
            var button = FindButton(name + "，" + answer);
            var text = new TextBlock {Text = answer, FontFamily = button.FontFamily, FontSize = button.FontSize};
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Check((string)button.Content == answer && button.ActualWidth >= text.DesiredSize.Width + 8,
                "answer text or width " + name);
        }
    }
    static void Replies()
    {
        double bond = Read<double>(life, "Affection");
        int records = 0;
        Set(life, "Record", (Action<string>)(key => records++));
        // Force the next eligible answer to speak. Suppressed answers must
        // still reset their timers and never replace someone's words.
        Set(life, "answersUntilReply", 1);
        Begin(2, 1); Advance(60); Click("喝水，好的");
        Check(!Pending(water) && Read<string>(life, "Bubble") == "", "quiet answer");
        Set(life, "Talk", 1);
        Begin(2, 1); Advance(60); Set(life, "Talking", true); Click("喝水，好的");
        Set(life, "Talking", false);
        Check(!Pending(water) && Read<string>(life, "Bubble") == "", "answer during chat");
        Begin(2, 1); Advance(60); Call(life, "Say", "这句还没说完"); Click("喝水，好的");
        Check(Read<string>(life, "Bubble") == "这句还没说完", "overwrote speech");
        Begin(2, 1); Advance(60); Call(pet, "Notice", "125%"); Click("喝水，好的");
        Set(pet, "until", 0.0);
        Check(Read<string>(life, "Bubble") == "", "answered over status");
        Begin(1, 1); Advance(60); Click("喝水，收起"); Click("休息，5 分钟后再叫我");
        Check((string)FindButton("喝水，展开").ToolTip == "喝点水吧" &&
            Read<string>(life, "Bubble") == "" && Read<int>(life, "answersUntilReply") == 1, "fold or snooze spoke");
        Click("喝水，展开"); Click("喝水，好的");
        string reply = Read<string>(life, "Bubble");
        Check(reply == "嗯" || reply == "嗯，慢慢喝", "water reply");
        Advance(3.5); Check(Read<string>(life, "Bubble") == reply, "short reply cut off");
        Advance(.2); Check(Read<string>(life, "Bubble") == "", "stale reply");

        Begin(1, 1); Advance(60); Set(life, "answersUntilReply", 1);
        Click("休息，好的");
        reply = Read<string>(life, "Bubble");
        Check(reply == "我也歇一会儿" || reply == "嗯，我陪你", "rest reply");
        Advance(4); Click("喝水，好的");
        Check(!cards.IsVisible && Read<string>(life, "Bubble") == "" &&
            Read<int>(life, "answersUntilReply") >= 2, "counted two answers in one exchange");
        int previous = 0;
        for (int i = 1; i <= 24; i++)
        {
            Begin(2, 1); Advance(60); Click("喝水，好的");
            if (Read<string>(life, "Bubble") == "") continue;
            Check(i - previous >= 2 && i - previous <= 4, "reply cadence");
            previous = i;
        }
        Check(previous >= 21 && records == 0 && Read<double>(life, "Affection") == bond,
            "missing reply or unexpected diary/bond change");
        Set(life, "Talk", 0);
        Console.WriteLine("Natural replies, cadence, quiet/chat, status, consecutive answers, timeouts and no recording OK");
    }
    static void Run()
    {
        Init();
        rest = Read<object>(life, "RestReminder");
        water = Read<object>(life, "WaterReminder");
        Set(life, "Talk", 0);
        Set(life, "Clock", (Func<DateTime>)(() => new DateTime(2026, 6, 1, 9, 0, 0)));
        Read<Dictionary<string,string>>(pet, "cfg")["full"] = "0";
        pet.Opacity = 0;
        pet.Loaded += delegate {
            Read<DispatcherTimer>(pet, "clock").Stop();
            Read<Stopwatch>(pet, "elapsed").Reset();
        };
        try
        {
            pet.Show();
            pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => {}));
            Check(!Read<Stopwatch>(pet, "elapsed").IsRunning, "uncontrolled clock");
            WatchReminders();
            WatchOptions();
            Begin(1, 2);
            Advance(59);
            Check(!Pending(rest) && !Pending(water), "early reminder");
            IntPtr foreground = GetForegroundWindow();
            Advance(1);
            Check(Open(rest) && !Pending(water) && Pose() == "stretch", "rest alone");
            CheckWindow();
            Click("休息，好的");
            Check(!cards.IsVisible && !Pending(rest) && GetForegroundWindow() == foreground, "done or focus");
            Advance(60);
            Check(Open(rest) && Open(water) && Pose() == "offer", "simultaneous cards");
            CheckWindow();
            CheckInvitation("喝水", "喝点水吧");
            CheckInvitation("休息", "一起歇一会儿吧");
            Capture("both");
            int generation = Read<int>(life, "Generation");
            Advance(7);
            Check(Pose() == "stretch" && Read<int>(life, "Generation") == generation + 1, "second gesture");
            Advance(7);
            Check(Read<int>(life, "Generation") == generation + 1, "duplicate gesture");
            Click("喝水，5 分钟后再叫我");
            Check(!Pending(water) && Open(rest), "cross-dismissal");
            Advance(6);
            Check(Pending(rest) && !Open(rest) && cards.IsVisible && cards.Width < 120, "small marker");
            Check((string)FindButton("休息，展开").ToolTip == "一起歇一会儿吧", "rest marker");
            Capture("marker");
            Advance(293);
            Check(!Pending(water) && !Open(rest) && Pending(rest), "duplicate interval before snooze");
            Advance(1);
            Check(Open(water) && !Open(rest) && Pending(rest) && Pose() == "offer", "water retrigger");
            Capture("mixed");
            Click("休息，展开");
            Click("休息，好的");
            Click("喝水，收起");
            Click("喝水，展开");
            Click("喝水，好的");
            Check(!cards.IsVisible && !Pending(rest) && !Pending(water), "clear both");
            Console.WriteLine("Rest, simultaneous cards, gestures, snooze, persistent marker, reopen and click OK");

            Begin(2, 1);
            Set(life, "Talking", true);
            Advance(60);
            Check(Open(water) && !Pending(rest) && Pose() == "offer", "water during chat");
            Set(life, "Talking", false);
            Click("喝水，5 分钟后再叫我");
            Advance(60);
            Check(!Pending(water) && Open(rest), "independent rest while snoozing");
            Enable(false);
            Advance(0, true);
            Check(!cards.IsVisible && !Pending(rest) && !Pending(water), "off with both pending and snoozed");
            Advance(3600);
            Enable(true);
            Advance(59);
            Check(!cards.IsVisible, "stale timer after enable");
            Advance(1);
            Click("喝水，收起");
            Set(pet, "fullscreen", true);
            Advance(300, true);
            Check(!cards.IsVisible && Pending(water) && !Pending(rest), "fullscreen");
            Set(pet, "fullscreen", false);
            Advance(0);
            Check(cards.IsVisible && !Open(water), "restore marker");
            Call(life, "Focus", 1);
            Advance(15);
            Check(!cards.IsVisible && Pending(water), "focus guard");
            Advance(45);
            Check(cards.IsVisible && !Open(water) && !Pending(rest), "focus end");
            Console.WriteLine("Water alone, quiet/chat, independent timers, disable, resume, fullscreen and focus OK");

            Begin(1, 1);
            Advance(60);
            Click("喝水，好的");
            Advance(.25);
            Check(Pose() == "stretch" && Open(rest) && !Pending(water), "advance other gesture");
            Click("休息，5 分钟后再叫我");
            Advance(.25);
            Check(!cards.IsVisible && Pose() == "desk", "snooze should release gesture");
            Advance(59.5);
            Check(Open(water) && !Pending(rest), "snooze must not change water cycle");
            Click("喝水，收起");
            Advance(240.25);
            Check(Open(rest) && Pending(water) && !Open(water), "rest retrigger");
            Call(life, "Act", "eat");
            Enable(false);
            Advance(.1);
            Check(Pose() == "eat" && !cards.IsVisible, "must not cancel an unrelated action");
            Begin(1, 1);
            Advance(60);
            Advance(20);
            Check(!Open(rest) && !Open(water) && Pending(rest) && Pending(water), "both marked");
            Advance(3600);
            Check(!Open(rest) && !Open(water), "duplicates after long gap");
            Click("喝水，展开");
            Click("喝水，5 分钟后再叫我");
            Click("休息，展开");
            Click("休息，5 分钟后再叫我");
            Advance(299);
            Check(!cards.IsVisible, "double snooze too early");
            Advance(1);
            Check(Open(water) && Open(rest), "double snooze lost");
            Enable(false);
            Advance(0);
            Check(!cards.IsVisible && Pose() != "offer" && Pose() != "stretch", "disable while playing");
            Console.WriteLine("Independent completion, both snoozes, no catch-up bursts, gesture cancellation OK");

            Begin(2, 1);
            Advance(59.98);
            Call(life, "Act", "eat");
            Advance(.04);
            Check(Open(water) && Pose() == "eat", "water displaced the rice ball before its first frame");
            Advance(7);
            Check(Open(water) && Pose() == "offer", "water did not follow the meal");
            Click("喝水，好的");
            Begin(1, 2);
            Advance(59.98);
            Call(life, "ReactToMessage", "牵手");
            Advance(.04);
            Check(Open(rest) && Pose() == "hand", "rest displaced a hand hold");
            Click("休息，好的");
            Advance(7);
            Check(!Pending(rest) && Pose()=="desk", "answered reminder replayed after the hold");
            Console.WriteLine("Cards on time, gestures after interactions, no replay after dismissal OK");
            Replies();

            Begin(1, 1);
            Advance(60);
            int placements = 0;
            foreach (var screen in System.Windows.Forms.Screen.AllScreens)
            {
                var work = screen.WorkingArea;
                double dpi = System.Windows.Media.VisualTreeHelper.GetDpi(pet).DpiScaleX;
                var area = new Rect(work.Left/dpi, work.Top/dpi, work.Width/dpi, work.Height/dpi);
                foreach (int pct in new[]{40, 100, 250})
                {
                    Call(pet, "Apply", pct);
                    foreach (double x in new[]{area.Left, area.Right - pet.Width})
                    foreach (double y in new[]{area.Top, Math.Max(area.Top, area.Bottom - pet.Height)})
                    {
                        pet.Left = x; pet.Top = y;
                        Advance(0);
                        // Compare actual screen pixels. Adding a fractional WPF origin and
                        // height can round a flush edge just beyond the work area at 125%.
                        NativeBounds box;
                        Check(GetWindowRect(new WindowInteropHelper(cards).Handle, out box), "missing reminder HWND");
                        var actual = System.Drawing.Rectangle.FromLTRB(box.Left, box.Top, box.Right, box.Bottom);
                        Check(work.Contains(actual), "clipped " + pct + " at " + x + "," + y + " " + actual + " in " + work);
                        Check(cards.Width >= 240 && cards.Height >= 185 && actual.Width > 0 && actual.Height > 0, "truncated cards");
                        placements++;
                    }
                }
            }
            CheckWindow();
            Console.WriteLine("Native no-activation styles, mouse activation, focus and {0} edge placements OK", placements);
        }
        finally { pet.Close(); }
        Check(!cards.IsVisible, "orphaned window");
    }
}
