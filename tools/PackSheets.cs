using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class PackSheets
{
    static Int32Rect[] Layout(string name, BitmapSource image)
    {
        if (name == "desk") return new[]{new Int32Rect(0, 0, image.PixelWidth, image.PixelHeight)};
        if (name == "winter" || name == "duffle") return SheetData.Measure(name, image, 1);
        // Preserve layered side rigs and any new, unfamiliar layouts.
        if (!Regex.IsMatch(name, @"^(poses|pilot|(base|action|aside|dream|tilt|floor)[0-9]+|feel[0-9]+[0-3]|stride[0-9]+[nt]|sit0|night)$"))
            return null;
        var boxes = SheetData.Measure(name, image, name.StartsWith("floor") ? 5 : 4);
        // Only the original six outfits replace their desk drawing from dream,
        // and the two standing coat poses with higher-density portraits.
        if (name.StartsWith("dream")) {
            boxes[0] = boxes[1] = boxes[2] = Int32Rect.Empty;
        } else if (name == "poses" || name == "pilot" || Regex.IsMatch(name, @"^base[0-5]$")) {
            boxes[1] = Int32Rect.Empty;
            if (name == "base4" || name == "base5") boxes[0] = Int32Rect.Empty;
        }
        return boxes;
    }

    static byte[] Crop(BitmapSource image, Int32Rect box)
    {
        byte[] data = new byte[checked(box.Width * box.Height * 4)];
        image.CopyPixels(box, data, box.Width * 4, 0);
        return data;
    }

    static void Encode(Stream output, BitmapSource image, Int32Rect[] boxes)
    {
        var header = new BinaryWriter(output);
        header.Write(SheetData.Version);
        header.Write(boxes.Length);
        header.Write(image.DpiX);
        header.Write(image.DpiY);
        int w = 0, h = 0;
        foreach (var box in boxes) {
            header.Write(box.X); header.Write(box.Y);
            header.Write(box.Width); header.Write(box.Height);
            w += box.Width;
            h = Math.Max(h, box.Height);
        }
        int count = checked(w * h);
        var bands = new byte[checked(count * 4)];
        int left = 0;
        foreach (var box in boxes) {
            if (box.IsEmpty) continue;
            var pixels = Crop(image, box);
            int p = 0;
            for (int y = 0; y < box.Height; y++)
                for (int x = 0, i = left + y*w; x < box.Width; x++, i++, p += 4) {
                    byte green = pixels[p+1];
                    bands[i] = green;
                    bands[count+i] = unchecked((byte)(pixels[p] - green));
                    bands[2*count+i] = unchecked((byte)(pixels[p+2] - green));
                    bands[3*count+i] = pixels[p+3];
                }
            left += box.Width;
        }
        WriteBands(output, bands, w);
    }

    // Encode the prediction errors with byte-oriented rANS. Every symbol
    // that occurs gets at least one slot in its context's 4096-entry table.
    static void WriteBands(Stream output, byte[] data, int width)
    {
        int count = data.Length / 4;
        var writer = new BinaryWriter(output);
        for (int i = 0; i < 4; ++i) {
            using (var buffer = new MemoryStream()) {
                WritePlane(buffer, data, i*count, count, width);
                writer.Write(checked((int)buffer.Length));
                buffer.WriteTo(output);
            }
        }
    }

    static void WritePlane(Stream output, byte[] data, int startPixel, int size, int width)
    {
        var codes = new ushort[size];
        var freq = new int[SheetData.Groups * 256];
        for (int i = 0; i < size; ++i) {
            int context;
            int guess = SheetData.Predict(data, startPixel+i, startPixel, width, out context);
            int code = (context << 8) + unchecked((byte)(data[startPixel+i] - guess));
            codes[i] = (ushort)code;
            freq[code]++;
        }
        var low = new int[freq.Length];
        var writer = new BinaryWriter(output);
        for (int k = 0; k < freq.Length; k += 256) {
            int total = 0, used = 0;
            for (int j = k; j < k + 256; j++) {
                total += freq[j];
                if (freq[j] != 0) used++;
            }
            int seen = 0, start = 0, assigned = 0;
            for (int j = k; j < k + 256; j++) {
                if (freq[j] != 0) {
                    seen += freq[j];
                    int end = ++assigned + (int)((long)seen * (SheetData.Scale - used) / total);
                    low[j] = start;
                    freq[j] = end - start;
                    start = end;
                }
            }
        }
        // Compress the small frequency tables separately from the coded digits.
        using (var header = new MemoryStream()) {
            byte[] table = new byte[freq.Length * 2];
            for (int k = 0; k < freq.Length; k++) {
                table[k*2] = (byte)freq[k];
                table[k*2+1] = (byte)(freq[k] >> 8);
            }
            using (var deflate = new DeflateStream(header, CompressionMode.Compress, true))
                deflate.Write(table, 0, table.Length);
            writer.Write(checked((ushort)header.Length));
            header.WriteTo(output);
        }
        uint state = SheetData.Start;
        using (var digits = new MemoryStream()) {
            for (int i = size - 1; i >= 0; --i) {
                int code = codes[i];
                uint f = (uint)freq[code];
                while (state >= (SheetData.Start / SheetData.Scale) * 256 * f) {
                    digits.WriteByte((byte)state);
                    state >>= 8;
                }
                state = (state / f) * SheetData.Scale + (state % f) + (uint)low[code];
            }
            writer.Write(state);
            // Decoder reads this stack from the end.
            digits.WriteTo(output);
        }
    }

    static void Verify(Stream input, string name, BitmapSource image, Int32Rect[] boxes)
    {
        input.Position = 0;
        var layout = new Int32Rect[boxes.Length];
        var packed = SheetData.Decode(input, layout);
        if (packed.DpiX != image.DpiX || packed.DpiY != image.DpiY)
            throw new InvalidDataException("Sheet DPI: " + name);
        int x = 0;
        for (int i = 0; i < boxes.Length; i++) {
            var box = boxes[i];
            if (layout[i] != box) throw new InvalidDataException("Sheet bounds: " + name);
            if (box.IsEmpty) continue;
            var expected = Crop(image, box);
            var actual = Crop(packed, new Int32Rect(x, 0, box.Width, box.Height));
            for (int j = 0; j < expected.Length; j++)
                if (actual[j] != expected[j]) throw new InvalidDataException("Sheet pixels: " + name + " " + i);
            x += box.Width;
        }
    }

    static void Pack(string file, string folder)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        BitmapSource image;
        using (var input = File.OpenRead(file)) {
            if (name == "desk") image = SheetData.Portrait(input);
            else {
                var frame = BitmapFrame.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                if (frame.ColorContexts != null && frame.ColorContexts.Count > 0) return;
                image = frame;
            }
        }
        if (image.Format != PixelFormats.Bgra32) return;
        var boxes = Layout(name, image);
        if (boxes == null) return;
        using (var buffer = new MemoryStream()) {
            Encode(buffer, image, boxes);
            if (buffer.Length >= new FileInfo(file).Length) return;
            Verify(buffer, name, image, boxes);
            using (var stream = File.Create(Path.Combine(folder, name + ".sheet"))) buffer.WriteTo(stream);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try {
            for (int i = 1; i < args.Length; i++) Pack(args[i], args[0]);
            return 0;
        } catch (Exception e) {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
