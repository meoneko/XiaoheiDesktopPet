using System;
using System.IO;
using System.Text.Json;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class HostKeepsProjectOnDiskTests : IDisposable
{
    private const double PivotFromStudio = 0.41;

    private readonly string _folder = Directory.CreateTempSubdirectory("xiaohei-host-disk-").FullName;
    private readonly StudioHostDispatcher _dispatcher = new();
    private readonly string _project;

    public HostKeepsProjectOnDiskTests()
    {
        _project = Path.Combine(_folder, "cat");
        Assert.True(RunProject("create").Success);
    }

    public void Dispose()
    {
        _dispatcher.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("open")]
    public void A_project_saved_by_the_studio_is_read_again(string action)
    {
        SaveFromStudio();

        Assert.True(RunProject(action).Success);
        Assert.True(RunProject("save").Success);

        JsonElement manifest = ReadManifest();
        Assert.Equal(PivotFromStudio, PivotOf(manifest), precision: 4);
        Assert.Equal("Tên từ Studio", manifest.GetProperty("displayName").GetString());
    }

    [Fact]
    public void A_handle_still_names_the_project_after_it_was_read_again()
    {
        string handle = RunCode($"return Studio.Open(@\"{_project}\");").GetString()!;
        SaveFromStudio();

        double pivot = RunCode($"return Studio.GetWorkspace(\"{handle}\").RigConfig.NeckPivotX;").GetDouble();

        Assert.Equal(PivotFromStudio, pivot, precision: 4);
    }

    [Fact]
    public void Unsaved_work_of_a_script_is_not_dropped_without_a_word()
    {
        string handle = RunCode($"return Studio.Open(@\"{_project}\");").GetString()!;
        RunCode($"Studio.GetWorkspace(\"{handle}\").ScleraColorHex = \"#112233\"; return 1;");
        SaveFromStudio();

        HostCommandResponse save = Run("execute_code", new { code = $"Studio.Save(\"{handle}\"); return 1;" });

        Assert.False(save.Success);
        Assert.Contains("reload", save.Error);
        Assert.Equal(PivotFromStudio, PivotOf(ReadManifest()), precision: 4);
        Assert.True(Run("project", new { action = "open", projectPath = _project, reload = true }).Success);
        Assert.True(RunProject("save").Success);
        Assert.Equal(PivotFromStudio, PivotOf(ReadManifest()), precision: 4);
    }

    [Fact]
    public void Creating_a_project_over_another_is_refused()
    {
        SaveFromStudio();

        HostCommandResponse again = RunProject("create");

        Assert.False(again.Success);
        Assert.Equal(PivotFromStudio, PivotOf(ReadManifest()), precision: 4);
    }

    private void SaveFromStudio()
    {
        var cleanup = new ImageCleanupService();
        var projects = new StudioProjectService();
        using var workspace = new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
        projects.OpenProject(_project, workspace);
        workspace.RigConfig = new CharacterRigConfig { NeckPivotX = PivotFromStudio };
        projects.SaveProject(_project, workspace, "cat", "Tên từ Studio");
    }

    private HostCommandResponse RunProject(string action) => Run("project", new { action, projectPath = _project });

    private JsonElement RunCode(string code)
    {
        HostCommandResponse response = Run("execute_code", new { code });
        Assert.True(response.Success, response.Error);
        return response.Payload!.Value.GetProperty("returnValue");
    }

    private HostCommandResponse Run(string command, object arguments) => _dispatcher.Execute(new HostCommandRequest
    {
        Command = command,
        Arguments = JsonSerializer.SerializeToElement(arguments, StudioHostDispatcher.JsonOptions)
    });

    private JsonElement ReadManifest()
        => JsonDocument.Parse(File.ReadAllText(Path.Combine(_project, StudioProjectManifest.ManifestFileName))).RootElement;

    private static double PivotOf(JsonElement manifest)
        => manifest.GetProperty("rigConfig").GetProperty("neckPivotX").GetDouble();
}
