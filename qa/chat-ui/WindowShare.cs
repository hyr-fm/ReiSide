using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Gdi = System.Drawing;

// Two overlapping, non-activating fixture windows in a separate process. Only
// buttons matching this run's random executable name AND exact size are used.
sealed class Fixture : Forms.Form
{
    public bool Changed, Blank;
    public Fixture(int width, string title)
    {
        Text = title;
        ShowInTaskbar = false;
        FormBorderStyle = Forms.FormBorderStyle.None;
        StartPosition = Forms.FormStartPosition.Manual;
        Location = new Gdi.Point(-24000, -24000);
        ClientSize = new Gdi.Size(width, 180);
        AutoScaleMode = Forms.AutoScaleMode.None;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override void OnPaint(Forms.PaintEventArgs e)
    {
        e.Graphics.Clear(Blank ? Gdi.Color.Black : Changed ? Gdi.Color.Green : Gdi.Color.Navy);
        if (!Blank) e.Graphics.FillRectangle(Gdi.Brushes.Gold, 10, 10, 60, 60);
    }
    public static void Run()
    {
        using (var first = new Fixture(320, "FictionTitleA"))
        using (var other = new Fixture(340, "FictionTitleB") { Changed=true })
        {
            first.Show();
            other.Show();
            // Signal only after the UI thread is pumping and both clients have painted.
            other.BeginInvoke(new Action(delegate {
                first.Refresh();
                other.Refresh();
                Console.WriteLine("ready");
            }));
            Task.Run(delegate {
                string cmd;
                while ((cmd = Console.ReadLine()) != null && cmd != "exit")
                {
                    other.Invoke(new Action(delegate {
                        if (cmd == "change") { first.Changed = true; first.Refresh(); }
                        // DWM may discard the backing surface of an unused off-screen window.
                        if (cmd == "cover") {
                            first.RecreateHandle();
                            first.Refresh();
                            other.BringToFront();
                            other.Refresh();
                        }
                        if (cmd == "paint") { other.RecreateHandle(); other.Refresh(); }
                        if (cmd == "hide") first.Hide();
                        if (cmd == "show") first.Show();
                        if (cmd == "large")
                        {
                            first.FormBorderStyle = Forms.FormBorderStyle.Sizable;
                            first.ClientSize = new Gdi.Size(1920, 1080);
                            first.Refresh();
                        }
                        if (cmd == "blank") { first.Blank = true; first.Refresh(); }
                        if (cmd == "reset") { first.Blank = first.Changed = false; first.Refresh(); }
                        if (cmd == "close") first.Close();
                        Console.WriteLine("done");
                    }));
                }
                other.BeginInvoke(new Action(other.Close));
            });
            Forms.Application.Run(other);
        }
    }
}

// Local HTTP receiver with no URL registration, no real credentials and no disk log.
sealed class Receiver : IDisposable
{
    readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
    readonly List<string> bodies = new List<string>();
    public readonly string Url;
    public volatile string Redirect;
    public volatile bool Drop;
    public string[] Requests { get { lock (bodies) return bodies.ToArray(); } }

    public Receiver()
    {
        listener.Start();
        Url = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/v1";
        Task.Run((Action)Serve);
    }
    static void Write(Stream stream, string s)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(s);
        stream.Write(bytes, 0, bytes.Length);
    }
    void Serve()
    {
        while (true)
        {
            TcpClient client;
            try { client = listener.AcceptTcpClient(); }
            catch (SocketException) { return; }
            using (client)
            using (var stream = client.GetStream())
            {
                stream.ReadTimeout = 6000;
                var header = new StringBuilder();
                while (header.Length < 16384)
                {
                    int b = stream.ReadByte();
                    if (b == -1) break;
                    header.Append((char)b);
                    if (b == 10 && header.ToString().EndsWith("\r\n\r\n")) break;
                }
                string raw = header.ToString();
                if (raw.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                    Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
                int length = 0;
                foreach (string line in raw.Split('\n'))
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        length = int.Parse(line.Substring(15).Trim());
                if (length < 0 || length > 16000000) throw new IOException("Unexpected payload size");
                byte[] body = new BinaryReader(stream).ReadBytes(length);
                lock (bodies) bodies.Add(raw.StartsWith("POST /v1/chat/completions HTTP/") ?
                    Encoding.UTF8.GetString(body) : "invalid request");
                if (Drop) continue;
                if (Redirect != null)
                {
                    Write(stream, "HTTP/1.1 307 Temporary Redirect\r\nLocation: " + Redirect +
                        "/chat/completions\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    continue;
                }
                string reply = Encoding.UTF8.GetString(body).Contains("image_url") ? "FixtureVisionReply" : "FixtureTextReply";
                string json = "{\"choices\":[{\"message\":{\"content\":\"" + reply + "\"}}]}";
                Write(stream, "HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: " +
                    Encoding.UTF8.GetByteCount(json) + "\r\n\r\n" + json);
            }
        }
    }
    public void Dispose() { listener.Stop(); }
}

static class WindowShareTest
{
    static Process fixture;
    static Window chat;
    static object store;
    static Receiver service;
    static readonly string fixtureName = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
    const string Model = "qwen2.5vl:7b";
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine("OK " + message);
    }
    static void Command(string cmd)
    {
        fixture.StandardInput.WriteLine(cmd);
        Task<string> response = fixture.StandardOutput.ReadLineAsync();
        if (!response.Wait(5000) || response.Result != "done") throw new Exception("Fixture unavailable");
    }
    static object Call(object obj, string method, params object[] args)
    {
        return obj.GetType().InvokeMember(method, BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.InvokeMethod, null, obj, args);
    }
    static void Configure(string url, string model = Model, bool online = true)
    {
        Call(store, "Configure", online, "Local", url, model, "");
    }
    static void Pump()
    {
        var frame = new DispatcherFrame();
        chat.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { frame.Continue = false; }));
        Dispatcher.PushFrame(frame);
    }
    static void Wait(Func<bool> until, string message)
    {
        var timer = Stopwatch.StartNew();
        do
        {
            Pump();
            if (until()) return;
            Thread.Sleep(10);
        } while (timer.ElapsedMilliseconds < 8000);
        throw new Exception("Timeout: " + message);
    }
    static IEnumerable<T> Visible<T>(DependencyObject parent) where T : FrameworkElement
    {
        var element = parent as T;
        if (element != null && element.IsVisible) yield return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); ++i)
            foreach (var item in Visible<T>(VisualTreeHelper.GetChild(parent, i))) yield return item;
    }
    static Button Button(string label)
    {
        return Visible<Button>(chat).FirstOrDefault(b => AutomationProperties.GetName(b) == label);
    }
    static void Click(Button b)
    {
        if (b == null || !b.IsEnabled || !b.IsVisible) throw new Exception("Missing or disabled button");
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent, b));
        Pump();
    }
    static void Click(string label) { Click(Button(label)); }
    static bool InChat(string text) { return Visible<TextBlock>(chat).Any(t => t.Text == text); }
    static Image Preview()
    {
        return Visible<Image>(chat).SingleOrDefault(i => AutomationProperties.GetName(i) == "窗口画面预览");
    }
    static Button Source(int width)
    {
        string size = width + " × " + (width == 1920 ? 1080 : 180);
        return Visible<Button>(chat).Single(b => AutomationProperties.GetName(b)
            .EndsWith("   " + fixtureName + "  ·  " + size, StringComparison.Ordinal));
    }
    static BitmapSource ShowPreview(int width = 320)
    {
        Click("帮我看看");
        if (Preview() != null || Button("仅发送这张") != null) throw new Exception("Reused selection");
        Click(Source(width));
        Wait(() => (Preview() != null && Button("仅发送这张").IsEnabled) || Button("帮我看看").IsEnabled,
            "preview " + width);
        if (Preview() == null)
            throw new Exception("Capture refused for " + width + " " + string.Join(" ", Visible<TextBlock>(chat)
                .Select(t => t.Text).Where(t => t.StartsWith("无法") || t.StartsWith("上个") || t.StartsWith("窗口已"))));
        return (BitmapSource)Preview().Source;
    }
    static byte[] Pixels(BitmapSource image)
    {
        var rgb = new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0);
        byte[] pixels = new byte[rgb.PixelWidth * rgb.PixelHeight * 3];
        rgb.CopyPixels(pixels, rgb.PixelWidth * 3, 0);
        return pixels;
    }
    static void CheckRequest(string body, BitmapSource preview)
    {
        var data = (IDictionary)new JavaScriptSerializer { MaxJsonLength = 16000000 }.DeserializeObject(body);
        var messages = (IList)data["messages"];
        var content = (IList)((IDictionary)messages[0])["content"];
        Check((string)data["model"] == Model && messages.Count == 1 && content.Count == 2 &&
            (string)((IDictionary)content[0])["type"] == "text" &&
            (string)((IDictionary)content[1])["type"] == "image_url" &&
            !body.Contains("Fixture") && !body.Contains("Fiction") && !body.Contains(fixtureName),
            "chosen model, only fixed hint and one image, no draft, title, session, profile, diary or memory");
        var url = (string)((IDictionary)((IDictionary)content[1])["image_url"])["url"];
        const string prefix = "data:image/png;base64,";
        using (var stream = new MemoryStream(Convert.FromBase64String(url.Substring(prefix.Length))))
        {
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Check(url.StartsWith(prefix) && image.PixelWidth == preview.PixelWidth && image.PixelHeight == preview.PixelHeight &&
                Pixels(image).SequenceEqual(Pixels(preview)), "all received pixels match the static preview");
        }
    }

    static void SaveView(string name)
    {
        var image = new RenderTargetBitmap((int)chat.ActualWidth, (int)chat.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render((Visual)chat.Content);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var file = File.Create(name + ".png")) png.Save(file);
    }
    static void Verify(Receiver other)
    {
        var draft = Visible<TextBox>(chat).Single(t => AutomationProperties.GetName(t) == "聊天输入框");
        draft.Text = "FixtureDraft";
        Click("帮我看看");
        Check(Button("取消") == null && service.Requests.Length == 0, "offline by default");
        foreach (string unsupported in new[] { "qwen3:4b", "qwen2.5vl:text-only", "unknown-vision" })
        {
            Configure(service.Url, unsupported);
            Click("帮我看看");
            Check(Button("取消") == null && service.Requests.Length == 0, "blocked " + unsupported);
        }
        Configure(service.Url);
        Click("帮我看看");
        Click("取消");
        Check(service.Requests.Length == 0, "cancel in picker");
        Click("帮我看看");
        Configure(service.Url, "qwen3:4b");
        Click(Source(320));
        Wait(() => Button("帮我看看").IsEnabled || Preview() != null, "model changed while selecting");
        Check(Preview() == null && service.Requests.Length == 0, "text-only configuration invalidates picker");
        Configure(service.Url);
        Click("帮我看看");
        var pick = Source(320);
        pick.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent, pick));
        chat.UpdateLayout();
        Click("取消");
        Thread.Sleep(150);
        Pump();
        Check(Preview() == null && Button("取消") == null && service.Requests.Length == 0, "cancel during capture");
        Command("cover");
        chat.Width = 348;
        chat.Height = 410;
        var preview = ShowPreview();
        SaveView("small");
        byte[] pixels = Pixels(preview);
        int i = 3 * (100 * 320 + 100);
        Check(preview.PixelWidth == 320 && preview.PixelHeight == 180 && pixels[i] == 128 &&
            pixels[i+1] == 0 && pixels[i+2] == 0 && pixels[3*(20*320+20)+2] == 255,
            "only the selected client area under the covering window");
        Click("看原图");
        SaveView("zoom");
        Click("看全图");
        Click("取消");
        SaveView("footer");
        Check(Preview() == null && service.Requests.Length == 0, "cancelled preview, zero posts");
        ShowPreview();
        Click("重选");
        Check(Preview() == null && Button("仅发送这张") == null, "reselect discards old preview");
        Click("取消");
        ShowPreview();
        var escape = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(chat), Environment.TickCount, System.Windows.Input.Key.Escape) {
                RoutedEvent = UIElement.PreviewKeyDownEvent
            };
        chat.RaiseEvent(escape);
        Pump();
        Check(escape.Handled && chat.IsVisible && Preview() == null && service.Requests.Length == 0,
            "Escape discards preview without closing chat");
        ShowPreview();
        chat.Hide();
        chat.Show();
        Pump();
        Check(Preview() == null && Button("取消") == null && service.Requests.Length == 0, "hide cancels");
        Command("blank");
        Click("帮我看看");
        Click(Source(320));
        Wait(() => Button("帮我看看").IsEnabled || Preview() != null, "blank capture");
        Check(Preview() == null && service.Requests.Length == 0, "blank frame refused");
        Command("reset");
        ShowPreview();
        Configure(other.Url);
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "route invalidated");
        Check(service.Requests.Length == 0 && other.Requests.Length == 0, "service change invalidates preview");
        Configure(service.Url);
        ShowPreview();
        Configure(service.Url, Model, false);
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "disabled");
        Check(service.Requests.Length == 0 && other.Requests.Length == 0, "offline change invalidates preview");

        Configure(service.Url);
        store.GetType().GetProperty("ShareMemories").SetValue(store, true, null);
        ((Task<string>)Call(store, "ReplyAsync", "FixtureHistory")).GetAwaiter().GetResult();
        Check(service.Requests.Length == 1 && service.Requests[0].Contains("FixtureHistory") &&
            service.Requests[0].Contains("FixtureMemory"), "control chat includes synthetic session and shared memory");
        chat.Width = 428;
        chat.Height = 570;
        Click("切换深色");
        preview = ShowPreview();
        SaveView("dark");
        Command("change");
        Thread.Sleep(1100);
        Pump();
        Check(Pixels((BitmapSource)Preview().Source).SequenceEqual(pixels) && service.Requests.Length == 1,
            "static preview after source changed, no pre-confirmation post");
        var confirm = Button("仅发送这张");
        Click(confirm);
        confirm.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent, confirm));
        Wait(() => Button("帮我看看").IsEnabled, "vision response");
        Check(service.Requests.Length == 2 && other.Requests.Length == 0,
            "one post to the chosen service, no repeat on double confirm");
        CheckRequest(service.Requests[1], preview);
        Check(InChat("FixtureVisionReply"), "vision reply shown in chat");
        Check(draft.Text == "FixtureDraft", "draft preserved after window share");
        Check(Preview() == null, "preview closed after confirmation");
        SaveView("chat");
        Click("帮我看看");
        Check(Button("仅发送这张") == null && Preview() == null && service.Requests.Length == 2, "fresh picker next time");
        Click(Source(320));
        Wait(() => Preview() != null, "new preview after change");
        Check(Pixels((BitmapSource)Preview().Source)[i+1] == 128, "only the next selection shows the new green window");
        Click("取消");
        ((Task<string>)Call(store, "ReplyAsync", "FixtureFollowing")).GetAwaiter().GetResult();
        string next = service.Requests[2];
        Check(!next.Contains("image_url") && !next.Contains("FixtureVisionReply") && !next.Contains("iVBOR"),
            "no image or vision result in later online context");
        foreach (string path in Directory.GetFiles("fiction"))
        {
            string saved = File.ReadAllText(path);
            Check(saved.Contains("FixtureVisionReply") && !saved.Contains("iVBOR") && !saved.Contains("FictionTitle") &&
                !saved.Contains("FixtureDraft"), "only text persisted in " + Path.GetFileName(path));
        }
        service.Redirect = other.Url;
        Command("paint");
        ShowPreview(340);
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "redirect");
        Check(service.Requests.Length == 4 && other.Requests.Length == 0, "no redirect or retry");
        service.Redirect = null;
        service.Drop = true;
        ShowPreview();
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "disconnect");
        Check(service.Requests.Length == 5 && other.Requests.Length == 0, "no retry on disconnect");
        service.Drop = false;
        ShowPreview();
        Command("hide");
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "hidden window");
        Check(service.Requests.Length == 5 && other.Requests.Length == 0, "hidden window, no post");
        Command("show");
        Command("large");
        Call(store, "Configure", true, "Custom", other.Url, Model, "");
        var large = ShowPreview(1920);
        Check(large.PixelWidth == 1600 && large.PixelHeight == 900, "large framed client resized before preview");
        byte[] scaled = Pixels(large);
        Check(scaled[3*(16*1600+16)+2] == 255 && scaled[3*(5*1600+100)+1] == 128 &&
            scaled[3*(890*1600+1590)+1] == 128, "framed window starts and ends inside the client; no title bar");
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "custom model");
        Check(service.Requests.Length == 5 && other.Requests.Length == 1, "new choice goes only to new service");
        CheckRequest(other.Requests[0], large);
        ShowPreview(1920);
        Command("close");
        Click("仅发送这张");
        Wait(() => Button("帮我看看").IsEnabled, "closed window");
        Check(service.Requests.Length == 5 && other.Requests.Length == 1 && Preview() == null,
            "source closed after preview, no post");
    }

    [STAThread] static int Main(string[] args)
    {
        if (args[0] == "--fixture") { Fixture.Run(); return 0; }
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            var assembly = Assembly.Load(File.ReadAllBytes(args[0]));
            store = Activator.CreateInstance(assembly.GetType("ChatStore"), "fiction");
            Call(store, "SetProfile", "FixtureNick", "FixturePrefs");
            Call(store, "SaveMemory", null, "FixtureHistory 的内容是 FixtureMemory");
            Call(store, "SaveDiary", DateTime.Today, "FixtureDiary");
            chat = (Window)Activator.CreateInstance(assembly.GetType("ChatWindow"), store, null);
            chat.ShowActivated = false;
            chat.Opacity = 0;
            chat.Left = -20000;
            chat.Show();
            Call(chat, "Navigate", "chat");
            Pump();
            var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--fixture") {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true
            };
            using (fixture = Process.Start(start))
            using (service = new Receiver())
            using (var other = new Receiver())
            {
                try
                {
                    var ready = fixture.StandardOutput.ReadLineAsync();
                    Check(ready.Wait(5000) && ready.Result == "ready", "isolated synthetic windows ready");
                    Verify(other);
                }
                finally
                {
                    fixture.StandardInput.Close();
                    if (!fixture.WaitForExit(5000)) throw new Exception("Fixture failed to exit");
                }
            }
            Call(chat, "ShutdownPanel");
            app.Shutdown();
            return 0;
        }
        catch (Exception e)
        {
            for (; e != null; e = e.InnerException)
                Console.Error.WriteLine(e.GetType().FullName + " " + e.Message + Environment.NewLine + e.StackTrace);
            return 1;
        }
    }
}
