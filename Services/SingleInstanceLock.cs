using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace XiaoheiDesktopPet.Services;

// An event rather than a mutex: it doubles as the wake-up signal, and Windows drops it with its last
// handle, so a crashed pet leaves nothing behind.
public sealed class SingleInstanceLock : IDisposable
{
    private readonly EventWaitHandle _secondLaunch;
    private RegisteredWaitHandle? _registration;

    private SingleInstanceLock(EventWaitHandle secondLaunch)
    {
        _secondLaunch = secondLaunch;
    }

    // ponytail: junction, subst and UNC spellings of one folder get different locks; resolve the final path
    // if that is ever seen.
    public static string NameFor(string dataRoot) => $@"Global\{KeyFor(dataRoot)}";

    public static string KeyFor(string dataRoot)
    {
        string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataRoot)).ToUpperInvariant();
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return $"XiaoheiDesktopPet-{Convert.ToHexString(hash)}";
    }

    // Returns null when a pet already runs on this data root, after asking it to come forward.
    public static SingleInstanceLock? TryAcquire(string dataRoot)
    {
        try
        {
            var handle = new EventWaitHandle(false, EventResetMode.AutoReset, NameFor(dataRoot), out bool createdNew);
            if (createdNew)
            {
                return new SingleInstanceLock(handle);
            }

            handle.Set();
            handle.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            // Held by a pet of another user, or one running elevated, which this process may not signal.
            return null;
        }
    }

    public void OnSecondLaunch(Action bringForward)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _secondLaunch, (_, _) => bringForward(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _secondLaunch.Dispose();
    }
}
