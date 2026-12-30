using XiaoheiDesktopPet.SettingsUi;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeSettingsWindow : ISettingsWindow
{
    public int OpenCount { get; private set; }
    public int CloseCount { get; private set; }

    public void Open() => OpenCount++;

    public void Close() => CloseCount++;
}
