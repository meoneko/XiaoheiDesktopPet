using System;
using System.IO;
using System.Text;
using System.Threading;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Process-wide <see cref="TextWriter"/> installed once over <see cref="Console.Out"/> that routes
/// per-script <c>Console.WriteLine</c> output via <see cref="AsyncLocal{T}"/> so concurrent
/// Roslyn Code Mode executions never race on global <see cref="Console.SetOut"/>.
/// </summary>
internal sealed class ScopedConsoleOutRouter : TextWriter
{
    private static readonly object InstallLock = new();
    private static readonly AsyncLocal<TextWriter?> ScopedWriter = new();
    private static ScopedConsoleOutRouter? _installed;

    private readonly TextWriter _fallback;

    private ScopedConsoleOutRouter(TextWriter fallback)
    {
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    }

    public override Encoding Encoding => ActiveWriter.Encoding;

    private TextWriter ActiveWriter => ScopedWriter.Value ?? _fallback;

    public static IDisposable BeginCapture(TextWriter captureTarget)
    {
        ArgumentNullException.ThrowIfNull(captureTarget);
        EnsureInstalled();

        TextWriter? previous = ScopedWriter.Value;
        ScopedWriter.Value = captureTarget;
        return new CaptureScope(previous);
    }

    public override void Write(char value)
    {
        ActiveWriter.Write(value);
    }

    public override void Write(string? value)
    {
        ActiveWriter.Write(value);
    }

    public override void WriteLine(string? value)
    {
        ActiveWriter.WriteLine(value);
    }

    public override void Flush()
    {
        ActiveWriter.Flush();
    }

    private static void EnsureInstalled()
    {
        lock (InstallLock)
        {
            if (_installed is not null && ReferenceEquals(Console.Out, _installed))
            {
                return;
            }

            TextWriter currentOut = Console.Out;
            if (currentOut is ScopedConsoleOutRouter existing)
            {
                _installed = existing;
                return;
            }

            _installed = new ScopedConsoleOutRouter(currentOut);
            Console.SetOut(_installed);
        }
    }

    private sealed class CaptureScope : IDisposable
    {
        private readonly TextWriter? _previous;
        private bool _disposed;

        public CaptureScope(TextWriter? previous)
        {
            _previous = previous;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ScopedWriter.Value = _previous;
        }
    }
}
