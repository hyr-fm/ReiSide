using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

internal static class PackVoices
{
    static void WriteWave(BinaryWriter w, byte[] wave)
    {
        // Only the reviewed bank uses this fixed layout. The user's optional
        // replacements still support metadata, stereo and other sample rates.
        if (wave.Length <= VoiceData.Header || (wave.Length & 1) != 0 ||
            BitConverter.ToInt32(wave, 0) != 0x46464952 || BitConverter.ToInt32(wave, 4) != wave.Length-8 ||
            BitConverter.ToInt32(wave, 8) != 0x45564157 || BitConverter.ToInt32(wave, 12) != 0x20746d66 ||
            BitConverter.ToInt32(wave, 16) != 16 || BitConverter.ToInt32(wave, 20) != 0x10001 ||
            BitConverter.ToInt32(wave, 24) != 48000 || BitConverter.ToInt32(wave, 28) != 96000 ||
            BitConverter.ToInt16(wave, 32) != 2 || BitConverter.ToInt16(wave, 34) != 16 ||
            BitConverter.ToInt32(wave, 36) != 0x61746164 || BitConverter.ToInt32(wave, 40) != wave.Length-VoiceData.Header)
            throw new InvalidDataException("Expected 48 kHz mono 16-bit PCM with a standard header");

        // Adjacent samples are highly correlated. Separate the low and high
        // bytes of zigzag-coded second differences before applying DEFLATE.
        int samples = (wave.Length - VoiceData.Header) / 2;
        var residual = new byte[2*samples];
        int previous = 0, delta = 0;
        for (int i = 0; i < samples; ++i) {
            int sample = BitConverter.ToInt16(wave, VoiceData.Header + 2*i);
            int diff = (short)(sample - previous), error = (short)(diff - delta);
            int value = (error << 1) ^ (error >> 15);
            residual[i] = (byte)value;
            residual[i+samples] = (byte)(value >> 8);
            previous = sample;
            delta = diff;
        }
        using (var coded = new MemoryStream()) {
            using (var encoder = new DeflateStream(coded, CompressionMode.Compress, true))
                encoder.Write(residual, 0, residual.Length);
            w.Write(samples);
            w.Write(checked((int)coded.Length));
            w.Write(wave, 0, VoiceData.Header);
            coded.WriteTo(w.BaseStream);
        }
    }

    static int Main(string[] args)
    {
        try {
            if (args.Length != VoiceData.Slots + 1) throw new InvalidDataException("Voice file count");
            var unique = new List<byte[]>();
            var files = args.Skip(1).OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal).ToArray();
            using (var bank = File.Create(args[0])) {
                var writer = new BinaryWriter(bank);
                writer.Write(VoiceData.Version);
                foreach (string path in files) {
                    byte[] wave = File.ReadAllBytes(path);
                    int previous = unique.FindIndex(clip => clip.SequenceEqual(wave));
                    writer.Write(Path.GetFileName(path));
                    writer.Write((byte)(previous < 0 ? unique.Count : previous));
                    if (previous >= 0) continue;
                    unique.Add(wave);
                    WriteWave(writer, wave);
                }
                writer.Flush();
                bank.Position = 0;
                var unpacked = VoiceData.Decode(bank);
                foreach (string path in files)
                    if (!File.ReadAllBytes(path).SequenceEqual(unpacked["voice." + Path.GetFileName(path)]))
                        throw new InvalidDataException("Changed voice: " + Path.GetFileName(path));
                Console.WriteLine("{0} voice slots, {1} unique, {2} bytes; all WAV bytes verified.",
                    unpacked.Count, unique.Count, bank.Length);
            }
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
