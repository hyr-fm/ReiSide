using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

// The player is an invisible, non-activating native window. Supply its HWND
// instead of taking focus from the user. No real profile, desktop capture,
// key registration or input injection is used.
internal static partial class Probe
{
    [DllImport("user32.dll", EntryPoint="GetWindowLongW")]
    static extern int Style(IntPtr window, int index);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    static IntPtr Handle(Window w) { return new WindowInteropHelper(w).Handle; }
    static void Place(Window w, Forms.Screen screen, bool full)
    {
        var bounds = screen.Bounds;
        int inset = full ? 0 : 40;
        Check(SetWindowPos(Handle(w), IntPtr.Zero, bounds.Left + inset, bounds.Top + inset,
            bounds.Width - 2 * inset, bounds.Height - 2 * inset, 0x14), "place test window");
    }
    static bool Above(Window upper, Window lower)
    {
        var h = Handle(lower);
        for (int i=0; i<256 && h!=IntPtr.Zero; i++)
        {
            h = GetWindow(h, 3); // GW_HWNDPREV
            if (h == Handle(upper)) return true;
        }
        return false;
    }
    static Forms.ToolStripMenuItem Menu(string name)
    {
        Call(pet, "PopulateTray");
        foreach (Forms.ToolStripItem item in Read<Forms.ContextMenuStrip>(pet, "trayPopup").Items)
            if (item.Text == name) return (Forms.ToolStripMenuItem)item;
        throw new Exception("Missing menu " + name);
    }
    static void Select(int index)
    {
        Menu("显示方式").DropDownItems[index].PerformClick();
        var modes = Menu("显示方式").DropDownItems;
        Check(modes.Count == 3, "expected three choices");
        for (int i=0; i<modes.Count; i++)
            Check(((Forms.ToolStripMenuItem)modes[i]).Checked == (i==index), "menu selection");
    }
    static void CheckSelection(Dictionary<string,string> data, int index, bool pass=false)
    {
        var copy = new Dictionary<string,string>(data);
        var settings = (Window)Make("Options", copy);
        var combo = Read<ComboBox>(settings, "displayMode");
        Check(combo.SelectedIndex == index && combo.Items.Count == 3, "settings selection " + index);
        var toggle = Read<Dictionary<string,CheckBox>>(settings,"toggles")["pass"];
        Check(toggle.IsEnabled && toggle.IsChecked == pass, "settings click-through mismatch");
        Check((bool)Call(settings,"TrySave") && copy["pass"] == (pass?"1":"0"), "save changed click-through");
        toggle.IsChecked = !pass;
        Check((bool)Call(settings,"TrySave") && copy["pass"] == (pass?"0":"1"), "settings toggle not saved");
        settings.Close();
    }
    static void CheckSettings()
    {
        CheckSelection(new Dictionary<string,string>(), 1);
        foreach (var top in new[]{"0","1"}) foreach (var full in new[]{"0","1"})
            CheckSelection(new Dictionary<string,string>{{"top",top},{"full",full}},
                top=="0" ? 0 : full=="1" ? 1 : 2);
        var shell = assembly.GetType("Shell");
        var methods = BindingFlags.NonPublic | BindingFlags.Static;
        var path = Path.Combine(Environment.CurrentDirectory, "display-"+Guid.NewGuid().ToString("N"), "settings.ini");
        Check(!Read<bool>(pet,"PassThrough") && !Menu("鼠标穿透").Checked &&
            (Style(Handle(pet),-20) & 0x20) == 0 && Read<bool>(actor,"CanTouch"), "first launch not interactive");
        for (int i=0; i<3; i++)
        {
            Select(i);
            bool pass = i != 1;
            Menu("鼠标穿透").PerformClick();
            Check(Menu("鼠标穿透").Checked == pass && Read<bool>(actor,"CanTouch") != pass &&
                ((Style(Handle(pet),-20) & 0x20) != 0) == pass, "tray and native style disagree");
            var data = Read<Dictionary<string,string>>(pet, "cfg");
            shell.GetMethod("SaveSettings", methods).Invoke(null, new object[]{path,data});
            var restored = (Dictionary<string,string>)shell.GetMethod("LoadSettings", methods)
                .Invoke(null, new object[]{path});
            Check(File.Exists(path) && restored.Count > 0, "no saved display settings");
            CheckSelection(restored, i, pass);
            var fresh = (Window)Make("Pet", true, restored);
            fresh.Opacity = 0;
            fresh.Show();
            Read<DispatcherTimer>(fresh,"clock").Stop();
            Check(fresh.Topmost == (i != 0), "reopen topmost");
            Check(Read<bool>(fresh,"PassThrough") == pass && ((Style(Handle(fresh),-20) & 0x20) != 0) == pass,
                "reopen lost click-through");
            fresh.Close();
        }
        Console.WriteLine("Fresh interactive window, four legacy combinations, tray and settings on/off, three native restarts OK");
    }
    static void Refresh(Window player)
    {
        Call(pet, "RefreshDisplay", Handle(player));
        pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(()=>{}));
    }
    static void Run()
    {
        Init();
        pet.Opacity = 0;
        pet.Loaded += delegate { Read<DispatcherTimer>(pet,"clock").Stop(); };
        var player = new Window {
            WindowStyle=WindowStyle.None, AllowsTransparency=true, ResizeMode=ResizeMode.NoResize,
            ShowActivated=false, ShowInTaskbar=false, Opacity=0
        };
        try
        {
            pet.Show();
            player.Show();
            Call(pet, "MakeTray");
            CheckSettings();
            foreach (var screen in Forms.Screen.AllScreens)
            {
                var b = screen.Bounds;
                Check(SetWindowPos(Handle(pet), IntPtr.Zero, b.Left + 80, b.Top + 80, 0, 0, 0x15), "place pet");
                for (int i=0; i<3; i++)
                {
                    Select(i);
                    Place(player, screen, false);
                    Refresh(player);
                    Check(pet.IsVisible && pet.Topmost == (i!=0), "windowed mode " + i);
                    Check(MonitorFromWindow(Handle(pet),0)==MonitorFromWindow(Handle(player),0), "wrong monitor");
                    Place(player, screen, true);
                    player.Topmost = true;
                    Refresh(player);
                    Check(pet.IsVisible == (i!=1), "borderless mode " + i);
                    if (i==0) Check(Above(player,pet), "ordinary window forced to top");
                    if (i==2)
                    {
                        Check(Above(pet,player), "pet covered by fullscreen player");
                        player.Topmost = false;
                        player.Topmost = true;
                        Refresh(player);
                        Check(Above(pet,player), "player became topmost after fullscreen transition");
                    }
                    player.Topmost = false;
                    Place(player, screen, false);
                    Refresh(player);
                    Check(pet.IsVisible && pet.Topmost == (i!=0), "fullscreen exit " + i);
                    const int pass = 0x20, noActivate = 0x08000000;
                    Check((Style(Handle(pet),-20) & (pass|noActivate)) == (pass|noActivate), "mouse or activation");
                }
                Select(1);
                foreach (var other in Forms.Screen.AllScreens)
                {
                    Place(player, other, true);
                    Refresh(player);
                    Check(pet.IsVisible == (other.DeviceName != screen.DeviceName), "cross-screen hide");
                }
                Menu("暂时隐藏").PerformClick();
                Place(player, screen, false);
                Refresh(player);
                Select(0);
                Check(!pet.IsVisible, "normal mode cleared manual hide");
                Select(2);
                Place(player, screen, true);
                Refresh(player);
                Check(!pet.IsVisible, "manual hide overridden");
                Menu("原地显示").PerformClick();
                Refresh(player);
                Check(pet.IsVisible && Above(pet,player), "quick show");
                Console.WriteLine("{0} {1} windowed, fullscreen, z-order, restore, manual hide and pass-through styles OK",
                    screen.DeviceName, b);
            }
            Menu("暂时隐藏").PerformClick();
            Call(pet,"SetSize",125);
            Check(!pet.IsVisible, "reposition cleared manual hide");
            Call(pet,"Recall");
            Check(pet.IsVisible && pet.Topmost, "recall after hide");
        }
        finally { player.Close(); pet.Close(); }
    }
}
