using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.UI;

public sealed class SettingsWindowHost : ISettingsWindow
{
    private readonly RuntimeCoordinator _runtime;
    private SettingsWindow? _window;

    public SettingsWindowHost(RuntimeCoordinator runtime)
    {
        _runtime = runtime;
    }

    public void Open()
    {
        if (_window == null)
        {
            _window = CreateWindow();
            _window.Show();
        }
        else if (_window.WindowState == WindowState.Minimized)
        {
            SystemCommands.RestoreWindow(_window);
        }

        _window.Activate();
    }

    public void Close() => _window?.Close();

    private SettingsWindow CreateWindow()
    {
        var model = new SettingsViewModel(
            _runtime.Settings,
            () => SpritePackLoader.Skins,
            () => _runtime.World.CurrentSkin,
            new SystemProcessStarter(),
            () => _runtime.World.Sound.PlayAlert());
        var typing = new TypingViewModel(_runtime.Typing, _runtime.Progress.LoadOutcome);
        var companion = new CompanionViewModel(_runtime.Settings, _runtime.Companion);
        var claudeCode = new ConnectorViewModel(
            ClaudeCodeConnector.ForThisUser(), _runtime.Settings, _runtime.Companion, Clipboard.SetText);
        var window = new SettingsWindow(model, typing, companion, claudeCode);
        // Windows can refuse to activate a new window, and the file may be edited while this one stays open.
        _ = claudeCode.RefreshAsync();
        window.Activated += (_, _) => _ = claudeCode.RefreshAsync();
        _runtime.SkinsChanged += model.RefreshSkins;
        window.Closed += (_, _) =>
        {
            _runtime.SkinsChanged -= model.RefreshSkins;
            model.Dispose();
            typing.Dispose();
            companion.Dispose();
            claudeCode.Dispose();
            _window = null;
        };
        return window;
    }
}
