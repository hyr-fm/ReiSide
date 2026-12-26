using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Render the actual compiled playtest in-process. Do not run its Main, open
// a desktop window, access user settings or read loose assets from art/.
internal static class ReplayMaker
{
    const int Width = 120, Height = 190, DpiScale = 2, TickMs = 32;
    const int PixelWidth = Width * DpiScale, PixelHeight = Height * DpiScale;
    const string Marker = "@@REPLAY@@";

    static T Read<T>(object owner, string property)
    {
        return (T)owner.GetType().GetProperty(property).GetValue(owner, null);
    }

    static void Set(object actor, string field, object value)
    {
        actor.GetType().GetField(field).SetValue(actor, value);
    }

    static object MakeTrail(Type trailType, int pace, int seed)
    {
        return Activator.CreateInstance(trailType, new object[] {
            0.0, 0.0, 300.0, pace, 16.0, 1.0, new Random(seed)
        });
    }

    static int SelectSeed(Type trailType, int pace)
    {
        // Pick a complete short one-way trip. Keep a natural pause in-frame
        // and enough travel on both sides to see an entire gait cycle.
        var step = trailType.GetMethod("Step");
        for (int seed = 1; seed <= 500; seed++)
        {
            object trial = MakeTrail(trailType, pace, seed);
            double length = Read<double>(trial, "Destination");
            if (length < 165 || length > 220) continue;
            int pauses = 0;
            bool resting = false;
            double stop = 0;
            for (int tick = 0; tick < 600 && !Read<bool>(trial, "Complete"); tick++)
            {
                step.Invoke(trial, new object[] { TickMs / 1000.0 });
                bool now = Read<string>(trial, "Rest") == "pause";
                if (now && !resting) { pauses++; stop = Read<double>(trial, "X"); }
                resting = now;
            }
            if (pauses == 1 && stop >= 64 && length - stop >= 64) return seed;
        }
        throw new InvalidOperationException("Unable to find a complete one-way route with one pause.");
    }

    sealed class Capture
    {
        public int[] frames;
        public string[] images;
    }

    static Capture Record(Assembly app, int id, int pace, int seed, List<double[]> route)
    {
        var trail = MakeTrail(app.GetType("Trail", true), pace, seed);
        var step = trail.GetType().GetMethod("Step");
        var art = Activator.CreateInstance(app.GetType("Wardrobe", true), new object[] { id });
        var actor = (FrameworkElement)Activator.CreateInstance(app.GetType("Actor", true));
        Set(actor, "Art", art);
        Set(actor, "Pose", "walk");
        Set(actor, "Zoom", 1.0);
        Set(actor, "Leftward", Read<bool>(trail, "Leftward"));
        var index = new Dictionary<string, int>();
        var frames = new List<int>();
        var images = new List<string>();
        var pixels = new byte[PixelWidth * PixelHeight * 4];
        var view = new Rect(0, 0, Width, Height);
        int duringPause = -1;
        using (var hash = SHA256.Create())
        {
            for (int tick = 0; tick < 600; tick++)
            {
                if (tick != 0) step.Invoke(trail, new object[] { TickMs / 1000.0 });
                double x = Read<double>(trail, "X"), turn = Read<double>(trail, "Turn");
                string rest = Read<string>(trail, "Rest");
                int state = rest == "pause" ? 2 : turn < 0 ? 1 : x < .01 ? 0 : 3;
                if (id == 0)
                {
                    if (tick > 0 && x < route[tick - 1][0] - .0001) throw new Exception("Unexpected return trip");
                    route.Add(new [] { Math.Round(x, 4), (double)state });
                }
                else if (route[tick][1] != state || Math.Abs(route[tick][0] - x) > .0001)
                    throw new Exception("Outfits did not follow the same path");

                // Same inputs as Pet.FollowTrail and Pet.Tick at the nominal 32 ms timer interval.
                Set(actor, "Time", tick * TickMs / 1000.0);
                Set(actor, "Age", tick * TickMs / 1000.0);
                Set(actor, "Turn", turn);
                Set(actor, "Rest", rest);
                Set(actor, "RestAge", Read<double>(trail, "RestAge"));
                Set(actor, "StepsTaken", Read<double>(trail, "PhaseDistance"));
                actor.InvalidateVisual();
                actor.Measure(view.Size);
                actor.Arrange(view);
                actor.UpdateLayout();
                var output = new RenderTargetBitmap(PixelWidth, PixelHeight, 96 * DpiScale, 96 * DpiScale, PixelFormats.Pbgra32);
                output.Render(actor);
                var box = (Rect)actor.GetType().GetField("Target").GetValue(actor);
                if (!view.Contains(box) || box.Height < 175) throw new Exception("Unexpected actor bounds " + box);
                output.CopyPixels(pixels, PixelWidth * 4, 0);
                // Store only distinct rendered pixels. Keep the source position
                // and frame index for every sample, including repeated poses.
                string key = Convert.ToBase64String(hash.ComputeHash(pixels));
                int number;
                if (!index.TryGetValue(key, out number))
                {
                    number = images.Count;
                    index.Add(key, number);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(output));
                    using (var buffer = new MemoryStream())
                    {
                        png.Save(buffer);
                        images.Add("data:image/png;base64," + Convert.ToBase64String(buffer.ToArray()));
                    }
                }
                if (state == 2)
                {
                    if (duringPause >= 0 && number != duringPause) throw new Exception("Pose changed while resting");
                    duringPause = number;
                }
                frames.Add(number);
                if (Read<bool>(trail, "Complete")) break;
            }
        }
        if (duringPause < 0 || frames.Count != route.Count || !Read<bool>(trail, "Complete") || images.Count < 20)
            throw new Exception("Incomplete recording, outfit " + id + ", frames " + frames.Count + ", images " + images.Count);
        Console.WriteLine("Outfit {0}: {1} samples, {2} distinct PNGs", id, frames.Count, images.Count);
        return new Capture { frames = frames.ToArray(), images = images.ToArray() };
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            string dist = Path.GetFullPath(Path.Combine(root, @"..\..\dist"));
            string exe = args.Length==0 ? Path.Combine(dist, "绫波丽桌宠.exe") : Path.GetFullPath(args[0]);
            if (args.Length==0 && !File.Exists(exe)) exe = Path.Combine(dist, "凌波丽桌宠.exe");
            string output = Path.Combine(root, "绫波丽散步回放.html");
            string template = File.ReadAllText(Path.Combine(root, "ReplayPage.html.in"), Encoding.UTF8);
            if (!template.Contains(Marker)) throw new Exception("Missing data slot");
            var stamp = File.GetLastWriteTimeUtc(exe);
            var compiled = File.ReadAllBytes(exe);
            string digest;
            using (var sha=SHA256.Create())
                digest=BitConverter.ToString(sha.ComputeHash(compiled)).Replace("-","").ToLowerInvariant();
            var app = Assembly.Load(compiled);
            var trail = app.GetType("Trail", true);
            int pace = (int)trail.GetField("DefaultPace").GetRawConstantValue();
            int seed = SelectSeed(trail, pace);
            var route = new List<double[]>();
            var names = (string[])app.GetType("Wardrobe", true).GetField("Names").GetValue(null);
            if (names.Length != 6) throw new Exception("Expected six outfits");
            var sets = new Capture[names.Length];
            for (int i = 0; i < sets.Length; i++)
            {
                sets[i] = Record(app, i, pace, seed, route);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            if (File.GetLastWriteTimeUtc(exe) != stamp) throw new IOException("The build changed while recording. Run again.");
            var serializer = new JavaScriptSerializer { MaxJsonLength = 100000000 };
            var json = serializer.Serialize(new {
                names, sets, route, seed, pace, tick = TickMs, width = Width, height = Height, dpi = DpiScale,
                source = Path.GetFileName(exe), sha256 = digest
            });
            File.WriteAllText(output, template.Replace(Marker, json.Replace("</", "<\\/")), new UTF8Encoding(false));
            Console.WriteLine("Seed {0}, {1:F2} seconds, {2} px, {3:F2} MiB", seed, (route.Count-1)*TickMs/1000.0, route[route.Count-1][0], new FileInfo(output).Length/1048576.0);
            Console.WriteLine(output);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
