using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// Short built-in clips have one verified format. Send their original PCM
// directly to the default Windows playback device. No temp file, thread
// callbacks or system volume changes. Access is confined to the WPF thread.
internal sealed class VoiceOutput
{
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    struct Format {
        public ushort tag, channels;
        public uint rate, bytesPerSecond;
        public ushort frameBytes, bits, extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public IntPtr data;
        public uint length, recorded;
        public IntPtr user;
        public volatile uint flags;
        public uint loops;
        public IntPtr next, reserved;
    }
    const uint Mapper = 0xffffffff, Done = 1, StillPlaying = 33;
    static readonly uint headerSize = (uint)Marshal.SizeOf(typeof(Header));
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr device, uint id, ref Format format, IntPtr callback, IntPtr user, uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr device, IntPtr header, uint bytes);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr device, IntPtr header, uint bytes);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr device);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr device, IntPtr header, uint bytes);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr device);

    readonly Header[] header = new Header[1];
    readonly DispatcherTimer timer = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(30) };
    GCHandle dataPin, headerPin;
    IntPtr device;
    bool prepared;

    internal VoiceOutput()
    {
        timer.Tick += delegate { Busy(); };
    }

    internal bool Start(byte[] wave)
    {
        if (Busy()) return false;
        var format = new Format { tag=1, channels=1, rate=48000, bytesPerSecond=96000, frameBytes=2, bits=16 };
        IntPtr handle;
        if (waveOutOpen(out handle, Mapper, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0) return false;
        device = handle;
        bool queued = false;
        try {
            // The driver owns both pointers until the header is unprepared.
            dataPin = GCHandle.Alloc(wave, GCHandleType.Pinned);
            header[0] = new Header {
                data=IntPtr.Add(dataPin.AddrOfPinnedObject(), VoiceData.Header),
                length=(uint)(wave.Length - VoiceData.Header)
            };
            headerPin = GCHandle.Alloc(header, GCHandleType.Pinned);
            IntPtr address = headerPin.AddrOfPinnedObject();
            prepared = waveOutPrepareHeader(device, address, headerSize) == 0;
            if (!prepared || waveOutWrite(device, address, headerSize) != 0) return false;
            queued = true;
            timer.Start();
            return true;
        } finally {
            if (!queued) Release();
        }
    }

    internal bool Busy()
    {
        if (device != IntPtr.Zero && (header[0].flags & Done) != 0) Release();
        return device != IntPtr.Zero;
    }

    internal void Stop()
    {
        if (device == IntPtr.Zero) return;
        waveOutReset(device);
        Release();
    }

    void Release()
    {
        if (prepared && waveOutUnprepareHeader(device, headerPin.AddrOfPinnedObject(), headerSize) == StillPlaying) {
            timer.Start();
            return;
        }
        timer.Stop();
        waveOutClose(device);
        device = IntPtr.Zero;
        prepared = false;
        if (headerPin.IsAllocated) headerPin.Free();
        if (dataPin.IsAllocated) dataPin.Free();
        header[0] = new Header();
    }
}
