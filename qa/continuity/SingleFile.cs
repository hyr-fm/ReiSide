using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static partial class Probe
{
    static void LogImage(StreamWriter log, string key, BitmapSource image, Rect source)
    {
        var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var pixels = Pixels(bgra);
        int w = bgra.PixelWidth, h = bgra.PixelHeight;
        int left = w, top = h, right = -1, bottom = -1;
        for (int y = 0, p = 3; y < h; y++)
            for (int x = 0; x < w; x++, p += 4) {
                if (pixels[p] == 0) continue;
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
        Check(right >= left && bottom >= top, "Empty frame " + key);
        using (var sha = SHA256.Create())
            log.WriteLine("{0}\t{1}\t{2}\t{3}\t{4},{5},{6},{7}\t{8}", key, source, w, h,
                left, top, right, bottom, BitConverter.ToString(sha.ComputeHash(pixels)).Replace("-", ""));
    }

    static void Frames(StreamWriter log, string key, Array frames)
    {
        for (int i = 0; i < frames.Length; i++) {
            var frame = frames.GetValue(i);
            LogImage(log, key + "/" + i, Read<BitmapSource>(frame, "Image"), Read<Rect>(frame, "Source"));
        }
    }

    static void CheckArt(StreamWriter log)
    {
        var wardrobe = assembly.GetType("Wardrobe");
        var responses = (string[])wardrobe.GetField("Responses").GetValue(null);
        foreach (int id in Appearances()) {
            var art = Make("Wardrobe", id);
            Call(art, "Tilt", .9);
            Call(art, "Aside", .9);
            foreach (string field in new[]{"Still","Action","Sit","Floor","tilt","aside"})
                Frames(log, id + "/" + field, Read<Array>(art, field));
            var reactions = new object[responses.Length];
            for (int i = 0; i < reactions.Length; i++) reactions[i] = Call(art, "React", i);
            Frames(log, id + "/react", reactions);
            if (id == 23) Frames(log, id + "/cozy", Read<Array>(art, "cozy"));
        }
        wardrobe.GetMethod("Pillow").Invoke(null, new object[]{0.0});
        Frames(log, "night", (Array)wardrobe.GetField("night", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null));
    }

    static void CheckChat(StreamWriter log)
    {
        string dir = Path.Combine(Environment.CurrentDirectory, "fiction-" + Guid.NewGuid().ToString("N"));
        var store = Make("ChatStore", dir);
        Check(Read<bool>(store, "FirstRun") && !Read<bool>(store, "Online") && !Read<bool>(store, "HasKey"), "Not a fresh offline profile");
        string reply = null;
        var chat = Make("ChatWindow", store, (Action<string>)(s => reply = s));
        try {
            Call(chat, "Navigate", "chat");
            Call(chat, "Send", "你好");
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Check(!Read<bool>(store, "Online") && !String.IsNullOrWhiteSpace(reply) &&
                  Read<ICollection>(store, "History").Count == 2, "Offline conversation failed");
            var reloaded = Make("ChatStore", dir);
            Check(Read<ICollection>(reloaded, "History").Count == 2 && !Read<bool>(reloaded, "Online"),
                  "Could not reload offline chat: " + Read<string>(store, "LastStatus"));
            var portrait = (BitmapSource)chat.GetType().GetField("portrait", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Check(portrait != null, "Missing chat portrait");
            LogImage(log, "portrait", portrait, Rect.Empty);
            Console.WriteLine("Local chat reply, history reload and portrait OK");
        } finally { Call(chat, "ShutdownPanel"); }
    }

    static void Run()
    {
        string bin = Path.GetDirectoryName(inputPath);
        Check(Directory.GetFileSystemEntries(bin).Length == 1, "Use a new directory with only the EXE");
        Check(assembly.GetType("Trail")==null&&assembly.GetType("Stride")==null,"obsolete walk code in binary");
        foreach(string name in assembly.GetManifestResourceNames())
            Check(!name.StartsWith("stride")&&!name.StartsWith("gait"),"unused walking sheet "+name);
        pet = (Window)Make("Pet", true);
        Check(Read<bool>(pet, "testing") && Read<object>(pet, "store") == null, "Test isolation");
        pet.Opacity = 0;
        pet.Show();
        pet.UpdateLayout();
        Call(pet, "VerifyMenus");
        pet.Close();
        Console.WriteLine("Window, wardrobe, hood, action menus and zoom OK");
        using (var log = new StreamWriter("frames.tsv")) {
            log.WriteLine("frame\tsource\twidth\theight\talpha_bounds_inclusive\tbgra_sha256");
            CheckArt(log);
            CheckChat(log);
        }
        Check(Directory.GetFileSystemEntries(bin).Length == 1, "Unexpected sidecar");
    }
}
