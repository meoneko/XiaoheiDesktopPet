using System;
using System.Diagnostics;
using System.IO;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Headless tests for <see cref="PetStudioLauncher"/> executable resolution and CLI argument forwarding.
/// </summary>
public sealed class PetStudioLauncherTests : IDisposable
{
    private readonly string _tempRoot;

    public PetStudioLauncherTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-launcher-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup errors.
        }
    }

    [Fact]
    public void Launcher_resolves_studio_exe_and_passes_active_character_directory_argument()
    {
        string fakeStudioExe = Path.Combine(_tempRoot, "XiaoheiPetStudio.exe");
        File.WriteAllBytes(fakeStudioExe, Array.Empty<byte>());

        string activePackDir = Path.Combine(_tempRoot, "Assets", "Characters", "xiaohei");
        var fakeStarter = new RecordingProcessStarter();
        var launcher = new PetStudioLauncher(fakeStarter, _tempRoot);

        StudioLaunchResult result = launcher.Launch(activePackDir);

        Assert.True(result.Succeeded);
        Assert.Equal(fakeStudioExe, result.ExecutablePath);
        Assert.NotNull(fakeStarter.LastStartInfo);
        Assert.Equal(fakeStudioExe, fakeStarter.LastStartInfo.FileName);
        Assert.Contains("--character-dir", fakeStarter.LastStartInfo.Arguments, StringComparison.Ordinal);
        Assert.Contains(activePackDir, fakeStarter.LastStartInfo.Arguments, StringComparison.Ordinal);
        Assert.False(fakeStarter.LastStartInfo.UseShellExecute);
    }

    [Fact]
    public void Launcher_returns_failure_without_throwing_when_studio_executable_is_missing()
    {
        var fakeStarter = new RecordingProcessStarter();
        var launcher = new PetStudioLauncher(fakeStarter, _tempRoot);

        StudioLaunchResult result = launcher.Launch(Path.Combine(_tempRoot, "Assets", "Characters", "xiaohei"));

        Assert.False(result.Succeeded);
        Assert.Null(fakeStarter.LastStartInfo);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Theory]
    [InlineData("Debug")]
    [InlineData("Release")]
    public void Launcher_resolves_the_sibling_studio_build_from_a_dev_build_of_the_pet(string configuration)
    {
        string petBinDir = Path.Combine(_tempRoot, "bin", configuration, "net10.0-windows");
        string studioBinDir = Path.Combine(_tempRoot, "XiaoheiPetStudio", "bin", configuration, "net10.0-windows");
        Directory.CreateDirectory(petBinDir);
        Directory.CreateDirectory(studioBinDir);
        string studioExe = Path.Combine(studioBinDir, "XiaoheiPetStudio.exe");
        File.WriteAllBytes(studioExe, Array.Empty<byte>());

        var launcher = new PetStudioLauncher(new RecordingProcessStarter(), petBinDir);

        Assert.Equal(studioExe, launcher.ResolveStudioExecutablePath());
    }

    private sealed class RecordingProcessStarter : IProcessStarter
    {
        public ProcessStartInfo? LastStartInfo { get; private set; }

        public bool Start(ProcessStartInfo startInfo)
        {
            LastStartInfo = startInfo;
            return true;
        }
    }
}
