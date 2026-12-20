using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

internal static class Shell
{
    private const int GwlStyle = -16, GwlExStyle = -20;
    private const int ToolWindow = 0x80, NoActivate = 0x08000000;
    private const int AppWindow = 0x40000, Transparent = 0x20, Caption = 0x00C00000;
    private const uint Nearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Pixels
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Box
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Box Screen, Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size, Tick;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetLong(IntPtr handle, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetLong(IntPtr handle, int index, int value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Pixels point);
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Pixels point, uint flags);
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref Box bounds, uint flags);
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr handle, StringBuilder name, int length);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentProcessId();
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr handle, out Box bounds);
    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr handle, ref Pixels point);
    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr handle);
    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr handle, IntPtr dc);
    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr dc, int index);

    private static IntPtr Handle(Window w)
    {
        return w == null ? IntPtr.Zero : new WindowInteropHelper(w).Handle;
    }

    private static void Style(Window w, int add, int remove)
    {
        IntPtr h = Handle(w);
        if (h == IntPtr.Zero) return;
        // Window styles are DWORDs even when HWND is 64 bits.
        int old = GetLong(h, GwlExStyle);
        int next = (old | add) & ~remove;
        if (next == old) return;
        SetLong(h, GwlExStyle, next);
        // Refresh the frame without moving, raising or activating the pet.
        SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x01 | 0x02 | 0x04 | 0x10 | 0x20);
    }

    public static void Init(Window w)
    {
        Style(w, ToolWindow | NoActivate, AppWindow);
    }

    public static void Pass(Window w, bool pass)
    {
        Style(w, pass ? Transparent : 0, pass ? 0 : Transparent);
    }

    public static bool Alt()
    {
        return GetAsyncKeyState(0x12) < 0;
    }
    public static bool LeftDown(){return GetAsyncKeyState(System.Windows.Forms.SystemInformation.MouseButtonsSwapped?2:1)<0;}
    public static bool RightDown(){return GetAsyncKeyState(System.Windows.Forms.SystemInformation.MouseButtonsSwapped?1:2)<0;}
    public static void Raise(Window w){
        SetWindowPos(Handle(w),IntPtr.Zero,0,0,0,0,0x01|0x02|0x10);
    }

    public static uint IdleSeconds()
    {
        LastInput input = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
        if (!GetLastInputInfo(ref input)) return 0;
        // Both counters wrap at 2^32 milliseconds.
        uint elapsed = unchecked((uint)Environment.TickCount - input.Tick);
        return elapsed > uint.MaxValue - 5000u ? 0 : elapsed / 1000u;
    }

    private static bool ReadMonitor(IntPtr monitor, out MonitorInfo info)
    {
        info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info);
    }

    public static bool Fullscreen(Window w)
    {
        IntPtr h = Handle(w), fg = GetForegroundWindow();
        if (h == IntPtr.Zero || fg == IntPtr.Zero || fg == h ||
            fg == GetDesktopWindow() || fg == GetShellWindow() || !IsWindowVisible(fg) || IsIconic(fg)) return false;
        uint pid;
        if (GetWindowThreadProcessId(fg, out pid) == 0 || pid == GetCurrentProcessId()) return false;
        // With an auto-hidden taskbar a normal maximized editor can fill the work area.
        if (IsZoomed(fg) && (GetLong(fg, GwlStyle) & Caption) == Caption) return false;
        MonitorInfo info;
        if (!ReadMonitor(MonitorFromWindow(h, Nearest), out info)) return false;
        Box client;
        if (!GetClientRect(fg, out client)) return false;
        Pixels tl = new Pixels { X = client.Left, Y = client.Top };
        Pixels br = new Pixels { X = client.Right, Y = client.Bottom };
        if (!ClientToScreen(fg, ref tl) || !ClientToScreen(fg, ref br)) return false;
        Box screen = info.Screen;
        if (tl.X > screen.Left + 1 || tl.Y > screen.Top + 1 ||
            br.X < screen.Right - 1 || br.Y < screen.Bottom - 1) return false;
        StringBuilder name = new StringBuilder(128);
        if (GetClassName(fg, name, name.Capacity) == 0) return false;
        switch (name.ToString())
        {
            case "Progman":
            case "WorkerW":
            case "Shell_TrayWnd":
            case "Shell_SecondaryTrayWnd":
                return false;
            default:
                return true;
        }
    }

    // Use the target HWND's current transform for all global positions in a single
    // operation, including negative origins. WPF updates this transform on DPI changes.
    private static double Scale(Window w)
    {
        PresentationSource source = w == null ? null : PresentationSource.FromVisual(w);
        if (source != null && source.CompositionTarget != null)
        {
            double scale = source.CompositionTarget.TransformToDevice.M11;
            if (scale > 0) return scale;
        }
        IntPtr dc = GetDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return 1;
        try
        {
            int dpi = GetDeviceCaps(dc, 88); // LOGPIXELSX
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }

    public static Point Cursor(Window w)
    {
        Pixels p;
        if (!GetCursorPos(out p))
        {
            Rect a = WorkArea(MonitorFromWindow(Handle(w), Nearest), Scale(w));
            return new Point(a.Left + a.Width / 2, a.Top + a.Height / 2);
        }
        double scale = Scale(w);
        return new Point(p.X / scale, p.Y / scale);
    }

    private static Rect WorkArea(IntPtr screen, double scale)
    {
        MonitorInfo info;
        if (!ReadMonitor(screen, out info)) return SystemParameters.WorkArea;
        Box b = info.Work;
        return new Rect(b.Left / scale, b.Top / scale, (b.Right - b.Left) / scale, (b.Bottom - b.Top) / scale);
    }

    public static Rect Here(Window w){return WorkArea(MonitorFromWindow(Handle(w),Nearest),Scale(w));}
    public static Rect Area(Window w)
    {
        Pixels p;
        IntPtr screen = GetCursorPos(out p) ? MonitorFromPoint(p, Nearest) : MonitorFromWindow(Handle(w), Nearest);
        return WorkArea(screen, Scale(w));
    }

    private static int Pixel(double value)
    {
        return (int)Math.Round(Math.Max(-10000000.0, Math.Min(10000000.0, value)));
    }

    public static Rect Clamp(Window w, Rect bounds)
    {
        if (bounds.IsEmpty) return bounds;
        double s = Scale(w);
        double width = double.IsNaN(bounds.Width) ? 0 : bounds.Width;
        double height = double.IsNaN(bounds.Height) ? 0 : bounds.Height;
        double x = double.IsNaN(bounds.X) ? 0 : bounds.X;
        double y = double.IsNaN(bounds.Y) ? 0 : bounds.Y;
        Box b = new Box {
            Left = Pixel(x*s), Top = Pixel(y*s),
            Right = Pixel((x+width)*s), Bottom = Pixel((y+height)*s)
        };
        Rect a = WorkArea(MonitorFromRect(ref b, Nearest), s);
        width = Math.Min(width, a.Width);
        height = Math.Min(height, Math.Max(0, a.Height - 10));
        return new Rect(Math.Max(a.Left, Math.Min(x, a.Right-width)),
                        Math.Max(a.Top, Math.Min(y, a.Bottom-10-height)), width, height);
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
#if PLAYTEST
    internal const string AppName = "ReiCompanionPlaytest20";
    internal const string Edition = "凌波丽 · 2.0.1 试玩";
#else
    internal const string AppName = "ReiCompanion";
    internal const string Edition = "凌波丽 · 桌面陪伴 2.0.1";
#endif
    private static string Executable { get { return System.Windows.Forms.Application.ExecutablePath; } }

    public static bool Startup
    {
        get
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    string command = k == null ? null : k.GetValue(AppName) as string;
                    return command != null && string.Equals(command.Trim().Trim('"'), Executable, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }
        set
        {
            // Only a user-requested toggle writes to the current user's Run entry.
            try
            {
                using (RegistryKey k = value ? Registry.CurrentUser.CreateSubKey(RunKey) : Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (value) k.SetValue(AppName, "\"" + Executable + "\"", RegistryValueKind.String);
                    else k.DeleteValue(AppName, false);
                }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
    }

    private static readonly object SettingsLock = new object();
    private static string SettingsFile()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return string.IsNullOrEmpty(root) ? null : Path.Combine(root, AppName, "settings.ini");
    }

    public static void Save(Dictionary<string,string> data)
    {
        if (data == null) return;
        lock (SettingsLock)
        {
            string temp = null;
            try
            {
                string file = SettingsFile();
                if (file == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (StreamWriter output = new StreamWriter(temp, false, new UTF8Encoding(false)))
                {
                    if (data.Count == 0) output.WriteLine("; empty");
                    foreach (KeyValuePair<string,string> p in data)
                        output.WriteLine(Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value ?? ""));
                }
                if (File.Exists(file)) File.Replace(temp, file, file + ".bak", true);
                else File.Move(temp, file);
                temp = null;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (UriFormatException) { }
            finally
            {
                if (temp != null)
                {
                    try { File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                }
            }
        }
    }

    public static Dictionary<string,string> Load()
    {
        lock (SettingsLock)
        {
            var data = new Dictionary<string,string>(StringComparer.Ordinal);
            string path;
            try { path = SettingsFile(); }
            catch (System.Security.SecurityException) { return data; }
            if (path == null) return data;
            foreach (string file in new [] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(file) || new FileInfo(file).Length > 2*1024*1024) continue;
                    string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                    if (lines.Length == 1 && lines[0] == "; empty") return data;
                    foreach (string line in lines)
                    {
                        int i = line.IndexOf('=');
                        if (i < 0) continue;
                        try { data[Uri.UnescapeDataString(line.Substring(0,i))] = Uri.UnescapeDataString(line.Substring(i+1)); }
                        catch (UriFormatException) { }
                    }
                    if (data.Count > 0) return data;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (System.Security.SecurityException) { }
            }
            return data;
        }
    }
}
