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

        var mainWindow = new MainWindow();
        app.MainWindow = mainWindow;
        mainWindow.Show();
        app.Run();
    }
}
