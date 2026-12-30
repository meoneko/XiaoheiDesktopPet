using System.Threading;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// The deadline of the running script. Static, so that static functions and classes of a script reach it too.
/// </summary>
public static class CodeModeDeadline
{
    private static readonly AsyncLocal<CancellationToken> Current = new();

    internal static void Set(CancellationToken deadline) => Current.Value = deadline;

    public static void ThrowIfPassed() => Current.Value.ThrowIfCancellationRequested();
}
