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
    private readonly string _name;
    private RegisteredWaitHandle? _registration;
    private volatile bool _isDisposed;

    private SingleInstanceLock(string name, EventWaitHandle secondLaunch)
    {
        _name = name;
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
            string name = NameFor(dataRoot);
            var handle = new EventWaitHandle(false, EventResetMode.AutoReset, name, out bool createdNew);
            if (createdNew)
            {
                return new SingleInstanceLock(name, handle);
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

    // Another pet runs on this data root now that this one has given the lock back.
    public bool IsTakenOver
    {
        get
        {
            if (!_isDisposed)
            {
                return false;
            }

            try
            {
                bool isTaken = EventWaitHandle.TryOpenExisting(_name, out EventWaitHandle? next);
                next?.Dispose();
                return isTaken;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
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
        _isDisposed = true;
    }
}
