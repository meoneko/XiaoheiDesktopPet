using System.Threading;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Feeds the mixed sounds to the device from its own thread, so no caller ever waits for Windows.
public sealed class AudioPlayer : IDisposable
{
    public const int BlockSamples = SoundWaves.SampleRate / 100;
    // Windows finishes blocks about 30 ms at a time, so three of them can run out before the next arrives.
    public const int MaxQueuedBlocks = 4;
    // Silence ahead of the first sound, so a device that is still waking up does not clip its start.
    private const int LeadInBlocks = 2;

    private static readonly TimeSpan IdleBeforeClose = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan StalledAfter = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SlowOpening = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ShutdownWait = TimeSpan.FromMilliseconds(200);

    private readonly IAudioOutput _output;
    private readonly TimeProvider _time;
    private readonly SoundMixer _mixer = new();
    private readonly object _gate = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly short[] _block = new short[BlockSamples];
    private Thread? _thread;
    private bool _isOpen;
    private int _queuedAfterLastPump;
    private long _lastProgress;
    private long _idleSince;
    private volatile bool _isDisposed;

    public AudioPlayer(IAudioOutput output, TimeProvider time)
    {
        _output = output;
        _time = time;
    }

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Audio", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Play(short[] samples, SoundChannel channel)
    {
        lock (_gate)
        {
            if (!_isDisposed)
            {
                _mixer.Start(samples, channel);
                _wake.Set();
            }
        }
    }

    public void SetGain(SoundChannel channel, float gain)
    {
        lock (_gate)
        {
            _mixer.SetGain(channel, gain);
        }
    }

    // One turn of the audio thread. Returns how long it may sleep unless a sound or the device wakes it.
    public TimeSpan Pump()
    {
        if (_isDisposed || (!_isOpen && !TryOpenForWaitingSound()))
        {
            return Timeout.InfiniteTimeSpan;
        }

        int queued = _output.QueuedBlocks;
        if ((queued == 0) || (queued < _queuedAfterLastPump))
        {
            _lastProgress = _time.GetTimestamp();
        }
        else if (_time.GetElapsedTime(_lastProgress) >= StalledAfter)
        {
            // An unplugged device can keep its blocks for ever.
            Abandon();
            return Timeout.InfiniteTimeSpan;
        }

        while ((_output.QueuedBlocks < MaxQueuedBlocks) && TryMixBlock())
        {
            if (!_output.TryWrite(_block))
            {
                Abandon();
                return Timeout.InfiniteTimeSpan;
            }
        }

        _queuedAfterLastPump = _output.QueuedBlocks;
        if (_queuedAfterLastPump > 0)
        {
            _idleSince = _time.GetTimestamp();
            return StalledAfter;
        }

        TimeSpan left = IdleBeforeClose - _time.GetElapsedTime(_idleSince);
        if (left > TimeSpan.Zero)
        {
            return left;
        }

        // An open stream costs battery and can keep the PC from sleeping.
        Close();
        return Timeout.InfiniteTimeSpan;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _wake.Set();
        }

        if (_thread == null)
        {
            Close();
        }
        else
        {
            // A hung device must not hold up exit; the thread is a background one and closes the device itself.
            _thread.Join(ShutdownWait);
        }
    }

    private void Run()
    {
        while (!_isDisposed)
        {
            TimeSpan wait;
            try
            {
                wait = Pump();
            }
            catch (Exception)
            {
                // An exception on this thread would end the whole app, for the sake of a sound.
                Abandon();
                wait = Timeout.InfiniteTimeSpan;
            }

            _wake.WaitOne(wait);
        }

        Close();
    }

    private bool TryOpenForWaitingSound()
    {
        lock (_gate)
        {
            if (!_mixer.IsPlaying)
            {
                return false;
            }
        }

        long opening = _time.GetTimestamp();
        if (!_output.TryOpen(_wake))
        {
            // Dropped, so a device that appears later does not play stale sounds.
            Abandon();
            return false;
        }

        if (_time.GetElapsedTime(opening) >= SlowOpening)
        {
            // Key taps that waited this long would all come out at once, and too late to mean anything.
            lock (_gate)
            {
                _mixer.ClearAllButAlerts();
            }
        }

        _isOpen = true;
        _queuedAfterLastPump = 0;
        _lastProgress = _idleSince = _time.GetTimestamp();
        Array.Clear(_block);
        for (int block = 0; block < LeadInBlocks; block++)
        {
            if (!_output.TryWrite(_block))
            {
                Abandon();
                return false;
            }
        }

        return true;
    }

    private bool TryMixBlock()
    {
        lock (_gate)
        {
            if (!_mixer.IsPlaying)
            {
                return false;
            }

            _mixer.Mix(_block);
            return true;
        }
    }

    private void Abandon()
    {
        lock (_gate)
        {
            _mixer.Clear();
        }

        Close();
    }

    private void Close()
    {
        if (_isOpen)
        {
            _isOpen = false;
            _output.Close();
        }
    }
}
