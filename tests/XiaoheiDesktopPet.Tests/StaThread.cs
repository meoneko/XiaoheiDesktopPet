using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Threading;

namespace XiaoheiDesktopPet.Tests;

internal static class StaThread
{
    // WPF's XAML type caches are not thread-safe (WpfXamlType.Members is an unguarded lazy initialiser), so two
    // first-time XAML parses at once fail with "The given key '...' was not present in the dictionary". xunit
    // runs test classes in parallel; the app has a single UI thread, so the tests take turns too.
    private static readonly Lock OneAtATime = new();

    public static void Run(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        lock (OneAtATime)
        {
            thread.Start();
            thread.Join();
        }

        failure?.Throw();
    }

    public static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
}
