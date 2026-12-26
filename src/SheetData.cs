using System;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Store frame rectangles and DPI, then the lossless G, B-G, R-G and A
// planes. No sampling changes, colour quantization or resizing.
internal static class SheetData
{
    internal const int Version = 2;

    // G, B-G, R-G and A are independent 8-bit planes. Use the same
    // edge predictor on each. A table avoids repeating the gradient
    // comparisons for every decoded byte. All differences wrap modulo 256.
    internal const int Groups = 8, Scale = 4096;
    internal const uint Start = 1u << 23;
    static readonly ushort[] gradient = Gradients();
    static ushort[] Gradients()
    {
        var table = new ushort[65536];
        for (int i = 0; i < table.Length; ++i) {
            int dx = (sbyte)i, dy = (sbyte)(i >> 8);
            int x = Math.Abs(dx), y = Math.Abs(dy), d = x + y;
            int group = d == 0 ? 0 : d <= 2 ? 1 : d <= 4 ? 2 : d <= 8 ? 3 :
                        d <= 16 ? 4 : d <= 32 ? 5 : d <= 64 ? 6 : 7;
            int delta = (dx ^ dy) < 0 ? dx + dy : x < y ? dy : dx;
            table[i] = (ushort)((group << 8) | (byte)delta);
        }
        return table;
    }

    internal static int Predict(byte[] data, int i, int start, int width, out int group)
    {
        int corner = i > start + width ? data[i-width-1] : 0;
        int left = i > start ? data[i-1] : 0;
        int above = i >= start + width ? data[i-width] : 0;
        int entry = gradient[(byte)(left - corner) | ((byte)(above - corner) << 8)];
        group = entry >> 8;
        return corner + (byte)entry;
    }

    // Byte-oriented rANS. A lookup holds the symbol (8 bits), frequency
    // minus one (12 bits) and offset in that symbol's interval (12 bits).
    static void ReadPlane(byte[] packed, byte[] data, int start, int width, int count)
    {
        var reader = new BinaryReader(new MemoryStream(packed, false));
        int headerSize = reader.ReadUInt16();
        var table = new byte[Groups * 512];
        using (var deflate = new DeflateStream(new MemoryStream(reader.ReadBytes(headerSize), false), CompressionMode.Decompress)) {
            for (int off = 0, n; off < table.Length; off += n) {
                n = deflate.Read(table, off, table.Length - off);
                if (n <= 0) throw new InvalidDataException("Truncated sheet table");
            }
        }
        int offset = 0;
        var lookup = new uint[Groups * Scale];
        for (int group = 0; group < Groups; ++group) {
            int index = group * Scale, limit = index + Scale;
            for (uint symbol = 0; symbol < 256; ++symbol) {
                uint f = (uint)(table[offset] | (table[offset+1] << 8));
                offset += 2;
                if (index + f > limit) throw new InvalidDataException("Invalid sheet frequencies");
                for (uint n = 0; n < f; ++n)
                    lookup[index++] = symbol | ((f-1) << 8) | (n << 20);
            }
            if (index != limit && index != limit-Scale) throw new InvalidDataException("Incomplete sheet table");
        }
        uint state = reader.ReadUInt32();
        int pos = packed.Length, end = (int)reader.BaseStream.Position;
        for (int i = start; i < start + count; ++i) {
            int group;
            int guess = Predict(data, i, start, width, out group);
            uint word = lookup[group * Scale + (int)(state & (Scale-1))];
            data[i] = (byte)(guess + (byte)word);
            state = (state >> 12) * (1 + ((word >> 8) & (Scale-1))) + (word >> 20);
            while (state < Start) {
                if (pos == end) throw new InvalidDataException("Truncated sheet");
                state = (state << 8) | packed[--pos];
            }
        }
        if (state != Start || pos != end) throw new InvalidDataException("Sheet data length");
    }

    static byte[] ReadBands(BinaryReader reader, int width, int count)
    {
        var data = new byte[checked(count * 4)];
        var packed = new byte[4][];
        for (int i = 0; i < 4; ++i) {
            int size = reader.ReadInt32();
            if (size < 6 || size > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("Sheet plane size");
            packed[i] = reader.ReadBytes(size);
        }
        System.Threading.Tasks.Parallel.For(0, 4, i => ReadPlane(packed[i], data, i*count, width, count));
        return data;
    }

    // Keep the chat window's original decode size and crop. Only the finished
    // avatar is needed at runtime, at every UI scale.
    internal static BitmapSource Portrait(Stream input)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 384;
        image.StreamSource = input;
        image.EndInit();
        int width = image.PixelWidth, side = (int)(width * .434);
        var face = new CroppedBitmap(image, new Int32Rect((int)(width * .236), (int)(width * .012), side, side));
        var copy = new WriteableBitmap(face);
        copy.Freeze();
        return copy;
    }

    internal static BitmapSource Decode(Stream input, Int32Rect[] boxes)
    {
        var reader = new BinaryReader(input);
        if (reader.ReadInt32() != Version || reader.ReadInt32() != boxes.Length)
            throw new InvalidDataException("Sheet version or frame count");
        double dpiX = reader.ReadDouble(), dpiY = reader.ReadDouble();
        int w = 0, h = 0;
        for (int i = 0; i < boxes.Length; i++) {
            boxes[i] = new Int32Rect(reader.ReadInt32(), reader.ReadInt32(),
                                     reader.ReadInt32(), reader.ReadInt32());
            w = checked(w + boxes[i].Width);
            h = Math.Max(h, boxes[i].Height);
        }

        int count = checked(w * h);
        var data = ReadBands(reader, w, count);
        var pixels = new byte[data.Length];
        unchecked {
            for (int i = 0, p = 0; i < count; i++, p += 4) {
                int green = data[i];
                pixels[p] = (byte)(data[count+i] + green);
                pixels[p+1] = (byte)green;
                pixels[p+2] = (byte)(data[2*count+i] + green);
                pixels[p+3] = data[3*count+i];
            }
        }
        var bitmap = BitmapSource.Create(w, h, dpiX, dpiY, PixelFormats.Bgra32, null, pixels, w*4);
        bitmap.Freeze();
        return bitmap;
    }

    // Both the packer and original-PNG builds use the same gutter detection.
    internal static Int32Rect[] Measure(string name, BitmapSource bitmap, int cells)
    {
        // Hand-calibrated standing portraits use fixed crops instead of gutters.
        if (name == "winter") return new[]{new Int32Rect(200,6,480,1745)};
        if (name == "duffle") return new[]{new Int32Rect(180,27,524,1710)};
        var boxes=new Int32Rect[cells];
        int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
        var f=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        byte[] p=new byte[w*h*4]; f.CopyPixels(p,w*4,0);
        int[] count=new int[w], top=new int[w], bottom=new int[w];
        for(int x=0;x<w;x++)top[x]=h;
        for(int y=0,k=3;y<h;y++)for(int x=0;x<w;x++,k+=4)if(p[k]>72){
            count[x]++;top[x]=Math.Min(top[x],y);bottom[x]=y;
        }
        int[] cuts=new int[cells+1];cuts[cells]=w;
        for(int i=1;i<cells;i++){
            int target=w*i/cells,best=target;
            double score=double.MaxValue;
            for(int x=target-w/(2*cells);x<target+w/(2*cells);x++){
                double cost=Math.Abs(target-x)*.01;
                for(int j=-3;j<=3;j++)cost+=count[x+j];
                if(cost<score){score=cost;best=x;}
            }
            cuts[i]=best;
        }
        for(int i=0;i<cells;i++){
            int l=w,r=0,t=h,b=0;
            for(int x=cuts[i];x<cuts[i+1];x++) if(count[x]>=3){
                l=Math.Min(l,x);r=x;t=Math.Min(t,top[x]);b=Math.Max(b,bottom[x]);
            }
            if(b<=t || r<=l)throw new InvalidDataException(name+" "+i);
            boxes[i]=new Int32Rect(l,t,r-l+1,b-t+1);
        }
        return boxes;
    }
}
