using System.Windows;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio;

/// <summary>
/// WPF application entry point for XiaoheiPetStudio.
/// Parses optional startup CLI arguments (e.g. <c>--character-dir &lt;path&gt;</c>) and loads the pack on launch.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        StudioStartupOptions options = StudioStartupArgumentParser.Parse(e.Args);
        var mainWindow = new MainWindow();
        if (!string.IsNullOrWhiteSpace(options.ProjectDirectory))
        {
            mainWindow.LoadStartupStudioProject(options.ProjectDirectory);
        }
        else if (!string.IsNullOrWhiteSpace(options.CharacterDirectory))
        {
            mainWindow.LoadStartupCharacterPack(options.CharacterDirectory);
        }

        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
