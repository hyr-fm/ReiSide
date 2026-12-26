using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

// The bank stores the original 44-byte PCM headers, then losslessly coded
// sample data. Identical recordings share a single byte array.
internal static class VoiceData
{
    internal const int Version = 1, Slots = 33, Clips = 27, Header = 44;
    internal const string Resource = "voice.bank";

    internal static Dictionary<string,byte[]> Open()
    {
        using (var input = typeof(VoiceData).Assembly.GetManifestResourceStream(Resource)) {
            if (input == null) throw new InvalidDataException("Missing voice bank");
            return Decode(input);
        }
    }

    internal static Dictionary<string,byte[]> Decode(Stream input)
    {
        var result = new Dictionary<string,byte[]>(StringComparer.Ordinal);
        var r = new BinaryReader(input);
        if (r.ReadInt32() != Version) throw new InvalidDataException("Voice bank version");
        var unique = new List<byte[]>();
        for (int i = 0; i < Slots; ++i) {
            string name = r.ReadString();
            int index = r.ReadByte();
            if (index > unique.Count) throw new InvalidDataException("Voice index");
            if (index == unique.Count) unique.Add(ReadWave(r));
            result.Add("voice." + name, unique[index]);
        }
        if (unique.Count != Clips || input.Position != input.Length)
            throw new InvalidDataException("Incomplete voice bank");
        return result;
    }

    static byte[] ReadWave(BinaryReader r)
    {
        int samples = r.ReadInt32(), size = r.ReadInt32();
        if (samples < 1 || samples > 8*48000 || size < 1 || size > 1024*1024)
            throw new InvalidDataException("Voice length");
        byte[] wave = new byte[Header + samples*2];
        if (r.Read(wave, 0, Header) != Header) throw new EndOfStreamException();
        var residual = new byte[samples*2];
        using (var decoder = new DeflateStream(new MemoryStream(r.ReadBytes(size), false), CompressionMode.Decompress)) {
            for (int pos = 0, n; pos < residual.Length; pos += n) {
                n = decoder.Read(residual, pos, residual.Length - pos);
                if (n <= 0) throw new InvalidDataException("Truncated voice");
            }
        }
        // Undo zigzag and integrate the second difference, modulo 2^16.
        int sample = 0, delta = 0;
        for (int i = 0; i < samples; ++i) {
            int value = residual[i] | (residual[i+samples] << 8);
            delta = (short)(delta + ((value >> 1) ^ -(value & 1)));
            sample = (short)(sample + delta);
            wave[Header+i*2] = (byte)sample;
            wave[Header+i*2+1] = (byte)(sample >> 8);
        }
        return wave;
    }
}
