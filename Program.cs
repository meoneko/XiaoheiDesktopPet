using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet;

/// <summary>
/// Clean pure-C# WPF entry point (no XAML markup compile dependency issues).
/// Runs smoothly in Visual Studio, VS Code, Rider, and `dotnet run` / `dotnet publish`.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main()
    {
        // Load optional user-defined skins from custom_skins.json next to the .exe
        var customSkins = SkinLoader.LoadCustomSkins();
        if (customSkins.Count > 0 && PetSkin.BuiltInSkins is List<PetSkin> mutableSkins)
        {
            mutableSkins.AddRange(customSkins);
        }

        var app = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        var keyboard = new GlobalKeyboardHook();
        MainWindow? desktopStage = null;
        var coordinator = new RuntimeCoordinator(
            keyboard,
            new WpfFrameClock(),
            SpritePackLoader.Manager,
            action => app.Dispatcher.BeginInvoke(action),
            app.Shutdown,
            runtime => desktopStage = new MainWindow(runtime.World),
            // Not null: the coordinator creates the stage before the tray icon.
            runtime => CreateTrayIcon(runtime, desktopStage!, keyboard));

        coordinator.Start();
        app.Run();
    }

    private static TrayIconService CreateTrayIcon(RuntimeCoordinator runtime, MainWindow desktopStage, IKeyboardInput keyboard)
    {
        return new TrayIconService(
            runtime.World,
            keyboard,
            desktopStage.OpenBubbleMenu,
            () => desktopStage.MenuStyle,
            desktopStage.SetMenuStyle,
            () => desktopStage.SpanAllScreens,
            desktopStage.SetSpanAllScreens,
            desktopStage.SetWalkInsideTaskbar,
            runtime.ToggleStageVisibility,
            runtime.Exit,
            runtime.LaunchPetStudio);
    }
}
