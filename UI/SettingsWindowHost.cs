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
        ConnectorViewModel[] connectors = new ToolConnector[]
            {
                ClaudeCodeConnector.ForThisUser(),
                AntigravityConnector.ForThisUser()
            }
            .Select(tool => new ConnectorViewModel(tool, _runtime.Settings, _runtime.Companion, Clipboard.SetText))
            .ToArray();
        var window = new SettingsWindow(model, typing, companion, connectors);
        // Windows can refuse to activate a new window, and a file may be edited while this one stays open.
        // Each row reads on its own, so a slow disk under one tool does not hold up the other.
        void Refresh() => Array.ForEach(connectors, row => _ = row.RefreshAsync());
        Refresh();
        window.Activated += (_, _) => Refresh();
        _runtime.SkinsChanged += model.RefreshSkins;
        window.Closed += (_, _) =>
        {
            _runtime.SkinsChanged -= model.RefreshSkins;
            model.Dispose();
            typing.Dispose();
            companion.Dispose();
            Array.ForEach(connectors, row => row.Dispose());
            _window = null;
        };
        return window;
    }
}
