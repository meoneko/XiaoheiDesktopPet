using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Connectors;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;

namespace XiaoheiDesktopPet.SettingsUi;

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

    public void OpenWardrobe()
    {
        Open();
        // Open always leaves a window behind.
        WardrobeSectionView.ShowIn(_window!);
    }

    public void Close() => _window?.Close();

    private BitmapSource? ThumbnailOf(string skinId)
    {
        CharacterSpritePack? pack = _runtime.World.SkinRegistry.GetPack(skinId);
        return pack?.MainHead ?? pack?.MainHeadCore ?? pack?.MainIdle;
    }

    private SettingsWindow CreateWindow()
    {
        var model = new SettingsViewModel(
            _runtime.Settings,
            () => _runtime.World.SkinRegistry.Skins,
            () => _runtime.World.CurrentSkin,
            new SystemProcessStarter(),
            () => _runtime.World.Sound.PlayAlert(),
            deskShortcut: _runtime.DeskShortcut,
            skinThumbnailProvider: ThumbnailOf,
            activities: _runtime.Activities);
        var typing = new TypingViewModel(_runtime.Typing, _runtime.Progress.LoadOutcome);
        var companion = new CompanionViewModel(_runtime.Settings, _runtime.Companion);
        string dataRoot = _runtime.Settings.DataRoot;
        int Port() => _runtime.Settings.Current.CompanionPort;
        ConnectorViewModel Row(ToolConnector tool, Action<string> copy)
            => new(tool, _runtime.Settings, _runtime.Companion, copy);
        ConnectorViewModel[] connectors =
        {
            Row(ClaudeCodeConnector.ForThisUser(), Clipboard.SetText),
            Row(ClaudeCodeMcpConnector.ForThisUser(dataRoot, Port), SecretClipboard.SetText),
            Row(AntigravityConnector.ForThisUser(), Clipboard.SetText),
            Row(AntigravityMcpConnector.ForThisUser(dataRoot, Port), SecretClipboard.SetText)
        };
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
