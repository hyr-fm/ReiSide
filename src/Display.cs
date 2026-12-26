using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

internal enum DisplayMode { Normal, HideOnFullscreen, AlwaysOnTop }

internal static class DisplayModes
{
    internal static readonly string[] Labels = { "普通", "桌面置顶，全屏时隐藏", "始终置顶" };

    // Keep the existing file format. Both switches defaulted to on. A user
    // who turned off topmost must not be promoted on upgrade.
    internal static DisplayMode Read(Dictionary<string, string> data)
    {
        string value;
        if (data != null && data.TryGetValue("top", out value) && value == "0")
            return DisplayMode.Normal;
        if (data != null && data.TryGetValue("full", out value) && value == "0")
            return DisplayMode.AlwaysOnTop;
        return DisplayMode.HideOnFullscreen;
    }

    internal static void Write(Dictionary<string, string> data, DisplayMode mode)
    {
        data["top"] = mode == DisplayMode.Normal ? "0" : "1";
        data["full"] = mode == DisplayMode.HideOnFullscreen ? "1" : "0";
    }
}

internal sealed partial class Pet
{
    internal const string HideShortcut = "Ctrl+Shift+F10";
    const int ShortcutId = 0x5207, WmHotkey = 0x0312, WmDestroy = 0x0002;
    const uint CtrlShiftNoRepeat = 0x0002 | 0x0004 | 0x4000;
    bool shortcutActive;

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);

    void InitializeDisplay()
    {
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(DisplayMessage);
        UpdateShortcut();
        // Show() is still creating the HWND. Avoid a flash before the first visibility check.
        fullscreen = DisplayModes.Read(cfg) == DisplayMode.HideOnFullscreen &&
            Shell.CoversScreen(this, Shell.ExternalForeground());
        if (fullscreen) Opacity = 0;
    }

    void UpdateShortcut()
    {
        if (shortcutActive == Flag("hideShortcut")) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (shortcutActive)
        {
            UnregisterHotKey(handle, ShortcutId);
            shortcutActive = false;
        }
        else shortcutActive = RegisterHotKey(handle, ShortcutId, CtrlShiftNoRepeat, (uint)Forms.Keys.F10);
    }

    IntPtr DisplayMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (shortcutActive && msg == WmHotkey && wParam == new IntPtr(ShortcutId))
        {
            handled = true;
            Dispatcher.BeginInvoke(new Action(ToggleHidden));
        }
        if (shortcutActive && msg == WmDestroy) UnregisterHotKey(hwnd, ShortcutId);
        return IntPtr.Zero;
    }

    void AddDisplayMenu(Forms.ToolStripItemCollection items)
    {
        var choices = Item(items, "显示方式", null).DropDownItems;
        var current = DisplayModes.Read(cfg);
        for (int i = 0; i < DisplayModes.Labels.Length; i++)
        {
            var mode = (DisplayMode)i;
            Item(choices, DisplayModes.Labels[i], delegate {
                DisplayModes.Write(cfg, mode);
                VisibilityCheck();
                Save();
            }, current == mode);
        }
    }

    void ToggleHidden()
    {
        if (closed || leaving) return;
        hidden = !hidden;
        VisibilityCheck();
        if (IsVisible) Shell.Raise(this);
    }

    void VisibilityCheck()
    {
        bool watch = !testing && !hidden && DisplayModes.Read(cfg) != DisplayMode.Normal;
        RefreshDisplay(watch ? Shell.ExternalForeground() : IntPtr.Zero);
    }

    void RefreshDisplay(IntPtr foreground)
    {
        if (closed) return;
        var mode = DisplayModes.Read(cfg);
        Topmost = mode != DisplayMode.Normal;
        var player = !hidden && Topmost && Shell.CoversScreen(this, foreground) ? foreground : IntPtr.Zero;
        // 'fullscreen' is the automatic pause, independent of the manual latch.
        fullscreen = mode == DisplayMode.HideOnFullscreen && player != IntPtr.Zero;
        if (hidden || fullscreen)
        {
            if(!leaving)StopVoice();
            if (reminders != null && reminders.IsVisible) reminders.Hide();
            if (IsVisible)
            {
                CancelReaction();
                CancelPress();rightPressed=false;
                Hide();
            }
            if (chat != null && chat.IsVisible) chat.Hide();
            return;
        }
        if (!testing) Opacity = 1;
        if (!IsVisible)
        {
            Show();
            Shell.Init(this);
            ApplyPassThrough();
        }
        if (player != IntPtr.Zero) Shell.KeepAbove(this, player);
    }
}
