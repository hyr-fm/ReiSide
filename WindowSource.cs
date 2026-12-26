using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Created on demand by the window picker. No titles, thumbnails or screen DCs.
internal sealed class WindowSource
{
    readonly IntPtr handle;
    readonly uint process, thread;
    readonly string windowClass;
    public readonly string Label;

    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left, Top, Right, Bottom; }
    delegate bool EnumCallback(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumCallback callback, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Bounds rect);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int key, out int value, int size);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);

    static string ClassName(IntPtr hwnd)
    {
        var name = new StringBuilder(256);
        return GetClassName(hwnd, name, name.Capacity) > 0 ? name.ToString() : "";
    }

    WindowSource(IntPtr hwnd, uint pid, uint tid, string name, string label)
    {
        handle = hwnd;
        process = pid;
        thread = tid;
        windowClass = name;
        Label = label;
    }

    static bool Available(IntPtr hwnd, out Bounds size)
    {
        uint affinity;
        int cloaked;
        const int GwlExStyle = -20, ToolWindow = 0x80, NoActivate = 0x08000000, DwmCloaked = 14;
        return GetClientRect(hwnd, out size) && size.Right > 0 && size.Bottom > 0 &&
            IsWindowVisible(hwnd) && !IsIconic(hwnd) && !IsHungAppWindow(hwnd) &&
            (GetWindowLong(hwnd, GwlExStyle) & (ToolWindow | NoActivate)) == 0 &&
            DwmGetWindowAttribute(hwnd, DwmCloaked, out cloaked, sizeof(int)) == 0 && cloaked == 0 &&
            !(GetWindowDisplayAffinity(hwnd, out affinity) && affinity != 0);
    }

    public static List<WindowSource> Choices()
    {
        var windows = new List<WindowSource>();
        int self;
        using (var current = Process.GetCurrentProcess()) self = current.Id;
        IntPtr shell = GetShellWindow();
        EnumWindows(delegate(IntPtr hwnd, IntPtr data) {
            uint pid;
            uint tid = GetWindowThreadProcessId(hwnd, out pid);
            Bounds size;
            if (tid == 0 || pid == self || hwnd == shell || !Available(hwnd, out size)) return true;
            string name = ClassName(hwnd);
            if (name == "" || name == "Progman" || name == "WorkerW" ||
                name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd") return true;
            string app;
            try { using (var p = Process.GetProcessById((int)pid)) app = p.ProcessName; }
            catch (Exception) { return true; }
            string label = app + "  ·  " + size.Right + " × " + size.Bottom;
            windows.Add(new WindowSource(hwnd, pid, tid, name, label));
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    public void CheckAvailable()
    {
        uint pid;
        Bounds size;
        if (GetWindowThreadProcessId(handle, out pid) != thread || pid != process ||
            ClassName(handle) != windowClass || !Available(handle, out size))
            throw new InvalidOperationException("窗口已失效或不可分享。请重新选择。");
    }

    // PrintWindow may block in another process. Keep the UI cancellable and never
    // accumulate workers if a window stops responding.
    static readonly SemaphoreSlim capturing = new SemaphoreSlim(1, 1);
    public async Task<byte[]> CaptureAsync(CancellationToken cancel)
    {
        if (!capturing.Wait(0)) throw new InvalidOperationException("上个窗口仍在响应，请稍后再试。");
        var capture = Task.Run(delegate {
            try { return Capture(cancel); }
            catch (Exception) { return null; }
            finally { capturing.Release(); }
        });
        if (await Task.WhenAny(capture, Task.Delay(5000, cancel)) != capture || capture.Result == null)
            throw new InvalidOperationException("无法预览。请还原窗口、缩小窗口或换一个再试。");
        CheckAvailable();
        return capture.Result;
    }

    byte[] Capture(CancellationToken cancel)
    {
        CheckAvailable();
        Bounds size;
        if (!GetClientRect(handle, out size) || size.Right > 8192 || size.Bottom > 8192 ||
            (long)size.Right * size.Bottom > 16777216) return null;
        using (var client = new Bitmap(size.Right, size.Bottom, PixelFormat.Format32bppRgb))
        {
            using (var g = Graphics.FromImage(client))
            {
                const uint ClientOnly = 1, RenderFullContent = 2;
                IntPtr dc = g.GetHdc();
                try { if (cancel.IsCancellationRequested || !PrintWindow(handle, dc, ClientOnly | RenderFullContent)) return null; }
                finally { g.ReleaseHdc(dc); }
            }
            Bounds after;
            if (cancel.IsCancellationRequested || !GetClientRect(handle, out after) ||
                after.Right != size.Right || after.Bottom != size.Bottom)
                return null;
            // Limit the transmitted image before preview. Flatten to opaque RGB.
            double scale = Math.Min(1, 1600.0 / Math.Max(client.Width, client.Height));
            using (var image = new Bitmap(Math.Max(1, (int)(client.Width * scale)),
                Math.Max(1, (int)(client.Height * scale)), PixelFormat.Format24bppRgb))
            using (var buffer = new MemoryStream())
            {
                using (var g = Graphics.FromImage(image))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(client, 0, 0, image.Width, image.Height);
                }
                if (Blank(image)) return null;
                image.Save(buffer, ImageFormat.Png);
                return buffer.ToArray();
            }
        }
    }

    static bool Blank(Bitmap image)
    {
        Color first = image.GetPixel(0, 0);
        for (int y = 0; y < image.Height; y += Math.Max(1, image.Height / 100))
            for (int x = 0; x < image.Width; x += Math.Max(1, image.Width / 100))
                if (image.GetPixel(x, y) != first) return false;
        return true;
    }
}
