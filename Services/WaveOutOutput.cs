using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace XiaoheiDesktopPet.Services;

public sealed class WaveOutOutput : IAudioOutput
{
    private const uint DefaultDevice = uint.MaxValue;
    private const ushort PcmFormat = 1;
    private const int StillPlaying = 33;
    private const uint SignalEvent = 0x00050000;
    private const uint BlockDone = 0x00000001;
    private const int Succeeded = 0;
    private const int BlockBytes = AudioPlayer.BlockSamples * sizeof(short);

    private static readonly int HeaderBytes = Marshal.SizeOf<WaveHeader>();

    // Memory a broken driver never handed back; it must outlive the stream that used it.
    private static readonly List<object> Withheld = new();

    // Pinned: Windows reads and writes them while a stream is open.
    private WaveHeader[] _headers = NewHeaders();
    private short[][] _buffers = NewBuffers();
    private IntPtr _device;

    public int QueuedBlocks
    {
        get
        {
            int queued = 0;
            for (int index = 0; index < _headers.Length; index++)
            {
                if (IsQueued(index))
                {
                    queued++;
                }
            }

            return queued;
        }
    }

    public bool TryOpen(EventWaitHandle blockFinished)
    {
        var format = new WaveFormat
        {
            FormatTag = PcmFormat,
            Channels = 1,
            SamplesPerSecond = SoundWaves.SampleRate,
            BytesPerSecond = SoundWaves.SampleRate * sizeof(short),
            BlockAlign = sizeof(short),
            BitsPerSample = 8 * sizeof(short)
        };
        if (waveOutOpen(out _device, DefaultDevice, ref format, blockFinished.SafeWaitHandle, IntPtr.Zero, SignalEvent)
            != Succeeded)
        {
            _device = IntPtr.Zero;
            return false;
        }

        for (int index = 0; index < _headers.Length; index++)
        {
            _headers[index] = new WaveHeader
            {
                Data = Marshal.UnsafeAddrOfPinnedArrayElement(_buffers[index], 0),
                BufferLength = BlockBytes
            };
            if (waveOutPrepareHeader(_device, Header(index), HeaderBytes) != Succeeded)
            {
                Close();
                return false;
            }
        }

        return true;
    }

    public bool TryWrite(short[] block)
    {
        for (int index = 0; index < _headers.Length; index++)
        {
            if (!IsQueued(index))
            {
                block.CopyTo(_buffers[index], 0);
                _headers[index].Flags &= ~BlockDone;
                _headers[index].User = 1;
                return waveOutWrite(_device, Header(index), HeaderBytes) == Succeeded;
            }
        }

        return false;
    }

    public void Close()
    {
        if (_device == IntPtr.Zero)
        {
            return;
        }

        // Reset hands every queued block back, so the headers can be unprepared.
        waveOutReset(_device);
        bool isWithheld = false;
        for (int index = 0; index < _headers.Length; index++)
        {
            isWithheld |= waveOutUnprepareHeader(_device, Header(index), HeaderBytes) == StillPlaying;
        }

        waveOutClose(_device);
        _device = IntPtr.Zero;
        if (isWithheld)
        {
            Withheld.Add(_headers);
            Withheld.Add(_buffers);
            _headers = NewHeaders();
            _buffers = NewBuffers();
        }
        else
        {
            Array.Clear(_headers);
        }
    }

    private static WaveHeader[] NewHeaders()
        => GC.AllocateArray<WaveHeader>(AudioPlayer.MaxQueuedBlocks, pinned: true);

    private static short[][] NewBuffers() => Enumerable.Range(0, AudioPlayer.MaxQueuedBlocks)
        .Select(_ => GC.AllocateArray<short>(AudioPlayer.BlockSamples, pinned: true))
        .ToArray();

    // User marks a header that has been written; Windows sets the done flag when it is finished with it.
    private bool IsQueued(int index)
        => (_headers[index].User != 0) && ((Volatile.Read(ref _headers[index].Flags) & BlockDone) == 0);

    private IntPtr Header(int index) => Marshal.UnsafeAddrOfPinnedArrayElement(_headers, index);

    [DllImport("winmm.dll")]
    private static extern int waveOutOpen(
        out IntPtr device, uint deviceId, ref WaveFormat format, SafeWaitHandle callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int headerBytes);

    [DllImport("winmm.dll")]
    private static extern int waveOutWrite(IntPtr device, IntPtr header, int headerBytes);

    [DllImport("winmm.dll")]
    private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int headerBytes);

    [DllImport("winmm.dll")]
    private static extern int waveOutReset(IntPtr device);

    [DllImport("winmm.dll")]
    private static extern int waveOutClose(IntPtr device);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WaveFormat
    {
        public ushort FormatTag;
        public ushort Channels;
        public int SamplesPerSecond;
        public int BytesPerSecond;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort ExtraBytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public int BufferLength;
        public int BytesRecorded;
        public IntPtr User;
        public uint Flags;
        public uint Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }
}
