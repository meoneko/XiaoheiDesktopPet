using System;
using System.IO;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DataRootTests : IDisposable
{
    private readonly TemporaryDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void A_writable_app_folder_keeps_data_beside_the_executable()
    {
        string appFolder = _temp.File("app");
        Directory.CreateDirectory(appFolder);

        string root = DataRoot.Resolve(appFolder, _temp.File("local"));

        Assert.Equal(Path.Combine(appFolder, "Data"), root);
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    public void A_read_only_app_folder_sends_data_to_local_app_data()
    {
        string appFolder = _temp.File("app");
        Directory.CreateDirectory(appFolder);
        // A file named Data refuses writes beneath it, as a read-only folder would, without changing permissions.
        File.WriteAllText(Path.Combine(appFolder, "Data"), string.Empty);

        string root = DataRoot.Resolve(appFolder, _temp.File("local"));

        Assert.Equal(Path.Combine(_temp.File("local"), "XiaoheiDesktopPet"), root);

        using var scheduler = new ManualDebounceScheduler();
        var store = new SettingsStore(root, scheduler);
        store.Update(settings => settings with { MiniCount = 11 });
        scheduler.Flush();

        Assert.Equal(11, new SettingsStore(root, scheduler).Current.MiniCount);
    }
}
