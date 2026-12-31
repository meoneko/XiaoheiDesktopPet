using System.IO;
using Microsoft.Win32;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.SettingsUi;
using XiaoheiDesktopPet.Tray;

namespace XiaoheiDesktopPet.Runtime;

/// <summary>
/// Clean pure-C# WPF entry point (no XAML markup compile dependency issues).
/// Runs smoothly in Visual Studio, VS Code, Rider, and `dotnet run` / `dotnet publish`.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // First, so that an agent's hook loads no WPF, takes no lock and writes nothing.
        if (args.Contains(HookRelay.Switch))
        {
            HookRelay.Run(args);
            return;
        }

        RunPet();
    }

    private static void RunPet()
    {
        string dataRoot = DataRoot.Resolve(
            AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        // Before any window, hook or tray icon, so a second copy never shows anything.
        using SingleInstanceLock? instance = SingleInstanceLock.TryAcquire(dataRoot);
        if (instance == null)
        {
            return;
        }

        // Load optional user-defined skins from custom_skins.json next to the .exe
        var customSkins = SkinLoader.LoadCustomSkins();
        if (customSkins.Count > 0 && PetSkin.BuiltInSkins is List<PetSkin> mutableSkins)
        {
            mutableSkins.AddRange(customSkins);
        }

        // After the custom skins, which it lists too.
        var skins = new CharacterSkinRegistry(new CharacterPackManager(
            CharactersFolder.Resolve(AppContext.BaseDirectory, Environment.CurrentDirectory)));

        var app = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        var keyboard = new GlobalKeyboardHook();
        var audio = new AudioPlayer(new WaveOutOutput(), TimeProvider.System);
        audio.Start();
        MainWindow? desktopStage = null;
        CompanionOverlayWindow? overlay = null;
        var settings = new SettingsStore(dataRoot, new TimerDebounceScheduler());
        SettingsWindowHost? settingsHost = null;
        var arbiter = new ActivityArbiter(settings);
        var deskMenu = new DeskMenu(
            settings,
            () => skins.Skins,
            action => app.Dispatcher.BeginInvoke(action),
            () => settingsHost?.OpenWardrobe(),
            arbiter);
        var coordinator = new RuntimeCoordinator(
            keyboard,
            new Win32ForegroundApp(),
            new Win32FocusSource(),
            new WpfFrameClock(),
            skins.Packs,
            skins,
            settings,
            new ProgressStore(dataRoot, new TimerDebounceScheduler()),
            TimeProvider.System,
            new SoundSynthesizer(audio),
            action => app.Dispatcher.BeginInvoke(action),
            app.Shutdown,
            runtime => desktopStage = new MainWindow(
                runtime.World, runtime.Settings, runtime.OpenSettings, runtime.Companion),
            // The window is missing after a launch in Anti-Cheat Safe Mode, where the tray disables what needs it.
            runtime => CreateTrayIcon(runtime, () => desktopStage?.OpenBubbleMenu()),
            runtime => settingsHost = new SettingsWindowHost(runtime),
            // Called only in a Desk mode, so Desktop Only loads nothing of WebView2.
            () => new DeskStageWindow(
                Path.Combine(dataRoot, DeskPage.UserDataFolderName),
                Path.Combine(AppContext.BaseDirectory, DeskPage.FolderName),
                window => Win32Interop.KeepDeskStageOnTop(
                    window, overlay is { IsVisible: true } ? overlay : desktopStage),
                deskMenu.Build,
                () => instance.IsTakenOver),
            new RawMouseInput(),
            runtime => overlay = new CompanionOverlayWindow(
                runtime.Companion, window => Win32Interop.KeepDeskStageOnTop(window, desktopStage)),
            arbiter: arbiter);

        coordinator.Start();
        instance.OnSecondLaunch(coordinator.BringForward);
        // Windows logging off ends the app without the tray's Exit item.
        app.SessionEnding += (_, _) => coordinator.Stop();
        // .NET keeps the time zone it first read, so days would turn at the old midnight after a zone change.
        SystemEvents.TimeChanged += (_, _) => TimeZoneInfo.ClearCachedData();
        SystemEvents.SessionSwitch += (_, _) => coordinator.ResetInput();
        app.Run();
    }

    private static TrayIconService CreateTrayIcon(RuntimeCoordinator runtime, Action openBubbleMenu)
    {
        return new TrayIconService(
            runtime.World,
            runtime.Settings,
            openBubbleMenu,
            runtime.OpenSettings,
            runtime.ToggleStageVisibility,
            runtime.Exit,
            runtime.LaunchPetStudio,
            () => runtime.IsStageVisible,
            runtime.Arbiter);
    }
}
