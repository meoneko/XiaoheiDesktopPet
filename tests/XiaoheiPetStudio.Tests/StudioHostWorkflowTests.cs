using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using SkiaSharp;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless integration and regression tests for Studio Host hot-reload, cleanup_split/rig workflows,
/// exported-run retention protection, CLI argument safety, and GUI rigging preservation.
/// </summary>
public sealed class StudioHostWorkflowTests : IDisposable
{
    private readonly string _tempRoot;

    public StudioHostWorkflowTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-host-wf-" + Guid.NewGuid().ToString("N"));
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
            // Ignore transient cleanup locks.
        }
    }

    [Fact]
    public void Host_export_triggers_hot_reload_detection_and_protects_latest_run_from_pruning()
    {
        string rawV1 = Path.Combine(_tempRoot, "raw_v1.png");
        WriteSampleCharacterPng(rawV1);

        string projectDir = Path.Combine(_tempRoot, "studio_proj_reload");
        string charsRoot = Path.Combine(_tempRoot, "ReloadCharacters");
        Directory.CreateDirectory(charsRoot);

        using var dispatcher = new StudioHostDispatcher();
        Assert.True(dispatcher.Execute(new HostCommandRequest
        {
            Command = "project",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                action = "create",
                projectPath = projectDir,
                characterId = "reloadcat",
                displayName = "Reload Cat V1",
                rawImagePath = rawV1
            }, StudioHostDispatcher.JsonOptions)
        }).Success);

        HostCommandResponse previewBeforeExport = dispatcher.Execute(new HostCommandRequest
        {
            Command = "preview",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                projectPath = projectDir,
                state = "Idle",
                frames = 2,
                width = 96,
                height = 96
            }, StudioHostDispatcher.JsonOptions)
        });
        Assert.True(previewBeforeExport.Success);
        Assert.True(previewBeforeExport.Payload.HasValue);
        string? exportedRunId = previewBeforeExport.Payload.Value.GetProperty("runId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(exportedRunId));

        HostCommandResponse exportV1 = dispatcher.Execute(new HostCommandRequest
        {
            Command = "export",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                projectPath = projectDir,
                outputRoot = charsRoot
            }, StudioHostDispatcher.JsonOptions)
        });
        Assert.True(exportV1.Success);
        Assert.True(exportV1.Payload.HasValue);
        Assert.Equal(exportedRunId, exportV1.Payload.Value.GetProperty("exportedRunId").GetString());

        // Pruning with maxUnpinnedRuns=0 must keep the exported milestone run intact.
        var projectService = new StudioProjectService();
        projectService.PruneRuns(projectDir, maxUnpinnedRuns: 0);
        IReadOnlyList<RunArtifactManifest> remainingRuns = projectService.ListRuns(projectDir);
        Assert.Contains(remainingRuns, r => (r.RunId == exportedRunId) && r.IsExported);

        using var scheduler = new TestDebounceScheduler();
        using var packManager = new CharacterPackManager(
            charsRoot,
            debounceDelay: TimeSpan.FromMilliseconds(50),
            debounceScheduler: scheduler);

        CharacterSpritePack? loadedV1 = packManager.GetPack("reloadcat");
        Assert.NotNull(loadedV1);
        Assert.Equal("Reload Cat V1", loadedV1.Animation?.DisplayName);

        int reloadCount = 0;
        CharacterPackReloadedEventArgs? lastReloadArgs = null;
        packManager.ActivePackReloaded += (_, args) =>
        {
            reloadCount++;
            lastReloadArgs = args;
        };
        packManager.StartWatching();

        Assert.True(dispatcher.Execute(new HostCommandRequest
        {
            Command = "project",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                action = "save",
                projectPath = projectDir,
                characterId = "reloadcat",
                displayName = "Reload Cat V2"
            }, StudioHostDispatcher.JsonOptions)
        }).Success);

        Assert.True(dispatcher.Execute(new HostCommandRequest
        {
            Command = "export",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                projectPath = projectDir,
                outputRoot = charsRoot
            }, StudioHostDispatcher.JsonOptions)
        }).Success);

        Assert.True(scheduler.WaitForSchedule(TimeSpan.FromSeconds(5)));
        scheduler.Flush();

        Assert.True(reloadCount >= 1, "Expected CharacterPackManager to detect atomic export hot-reload.");
        Assert.NotNull(lastReloadArgs);
        Assert.Equal("reloadcat", lastReloadArgs.CharacterId);
        Assert.Equal("Reload Cat V2", lastReloadArgs.Pack?.Animation?.DisplayName);
    }

    [Fact]
    public async Task Cli_and_mcp_cleanup_split_and_rig_workflows_report_diagnostics_and_update_pack()
    {
        string rawImagePath = Path.Combine(_tempRoot, "raw_calib.png");
        WriteSampleCharacterPng(rawImagePath);

        string projectDir = Path.Combine(_tempRoot, "studio_proj_calib");
        string charsRoot = Path.Combine(_tempRoot, "chars_calib");

        (int createCode, string createOut) = await RunHostCliAsync(
            "project", "create",
            "--no-daemon",
            "--project", projectDir,
            "--character-id", "calibcat",
            "--display-name", "Calib Cat",
            "--raw-image", rawImagePath);
        Assert.Equal(0, createCode);

        using (JsonDocument createDoc = JsonDocument.Parse(createOut))
        {
            string? gridPath = createDoc.RootElement.GetProperty("calibrationGridPath").GetString();
            Assert.False(string.IsNullOrWhiteSpace(gridPath));
            Assert.True(File.Exists(gridPath));
            Assert.True(createDoc.RootElement.TryGetProperty("initialGuesses", out _));
        }

        (int splitCode, string splitOut) = await RunHostCliAsync(
            "cleanup_split",
            "--no-daemon",
            "--project", projectDir,
            "--overlap", "0.06",
            "--feather", "0.03",
            "--head-bottom-y", "0.55",
            "--ear-bottom-y", "0.26",
            "--skip-bg-removal");
        Assert.Equal(0, splitCode);

        using (JsonDocument splitDoc = JsonDocument.Parse(splitOut))
        {
            Assert.True(splitDoc.RootElement.TryGetProperty("seamGap", out _));
            Assert.True(splitDoc.RootElement.TryGetProperty("haloPixelCount", out _));
            Assert.True(splitDoc.RootElement.GetProperty("cleanupOptions").GetProperty("skipBackgroundRemoval").GetBoolean());
            string? overlayPath = splitDoc.RootElement.GetProperty("diagnosticOverlayPath").GetString();
            Assert.False(string.IsNullOrWhiteSpace(overlayPath));
            Assert.True(File.Exists(overlayPath));
            Assert.Equal(0.06, splitDoc.RootElement.GetProperty("splitBounds").GetProperty("jointOverlapRatio").GetDouble(), 3);
        }

        (int rigCode, string rigOut) = await RunHostCliAsync(
            "rig",
            "--no-daemon",
            "--project", projectDir,
            "--neck-pivot-x", "0.49",
            "--neck-pivot-y", "0.57",
            "--main-left-eye-x", "0.35",
            "--iris-color", "#336699");
        Assert.Equal(0, rigCode);

        using (JsonDocument rigDoc = JsonDocument.Parse(rigOut))
        {
            string? rigOverlay = rigDoc.RootElement.GetProperty("diagnosticOverlayPath").GetString();
            Assert.False(string.IsNullOrWhiteSpace(rigOverlay));
            Assert.True(File.Exists(rigOverlay));
            Assert.Equal("#336699", rigDoc.RootElement.GetProperty("rigConfig").GetProperty("irisColorHex").GetString());
        }

        using var dispatcher = new StudioHostDispatcher();
        var mcp = new McpStdioServer(dispatcher);
        string? mcpSplit = mcp.ProcessMessage(JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 10,
            method = "tools/call",
            @params = new
            {
                name = "cleanup_split",
                arguments = new { projectPath = projectDir, jointOverlapRatio = 0.05 }
            }
        }));
        Assert.NotNull(mcpSplit);
        using (JsonDocument mcpSplitDoc = JsonDocument.Parse(mcpSplit))
        {
            Assert.False(mcpSplitDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        }

        string? mcpRig = mcp.ProcessMessage(JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 11,
            method = "tools/call",
            @params = new
            {
                name = "rig",
                arguments = new { projectPath = projectDir, mainRightEyeX = 0.65 }
            }
        }));
        Assert.NotNull(mcpRig);
        using (JsonDocument mcpRigDoc = JsonDocument.Parse(mcpRig))
        {
            Assert.False(mcpRigDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        }

        (int exportCode, _) = await RunHostCliAsync(
            "export",
            "--no-daemon",
            "--project", projectDir,
            "--output-root", charsRoot);
        Assert.Equal(0, exportCode);
        Assert.True(File.Exists(Path.Combine(charsRoot, "calibcat", "main_head_core.png")));
        Assert.True(File.Exists(Path.Combine(charsRoot, "calibcat", "rig.json")));
    }

    [Fact]
    public void Rigging_canvas_split_drag_preserves_joint_overlap_and_feather_ratios()
    {
        var bounds = new PartSplitBounds
        {
            HeadBottomY = 0.56,
            JointOverlapRatio = 0.085,
            JointFeatherRatio = 0.042
        };
        var controller = new RiggingCanvasController(new CharacterRigConfig(), bounds);
        var imageRect = new SKRect(0f, 0f, 200f, 200f);

        controller.DragHandle(RigHandleKind.SplitHeadBottomY, 100f, 120f, imageRect);

        Assert.Equal(0.60, controller.SplitBounds.HeadBottomY, 3);
        Assert.Equal(0.085, controller.SplitBounds.JointOverlapRatio, 4);
        Assert.Equal(0.042, controller.SplitBounds.JointFeatherRatio, 4);
    }

    [Fact]
    public void Cli_parser_returns_structured_error_on_malformed_args_json()
    {
        CliParseResult result = CliCommandParser.Parse(new[]
        {
            "rig",
            "--project", "proj",
            "--args-json", "{bad json"
        });

        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Contains("Invalid JSON", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<(int ExitCode, string StdOut)> RunHostCliAsync(params string[] args)
    {
        string hostAssemblyPath = typeof(XiaoheiPetStudio.Host.Program).Assembly.Location;
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(hostAssemblyPath);
        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using Process? proc = Process.Start(startInfo);
        Assert.NotNull(proc);
        string stdout = await proc.StandardOutput.ReadToEndAsync();
        await proc.WaitForExitAsync();
        return (proc.ExitCode, stdout.Trim());
    }

    private static void WriteSampleCharacterPng(string path)
    {
        using var bitmap = new SKBitmap(160, 160, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(255, 255, 255, 255));
        using var paint = new SKPaint { Color = new SKColor(32, 32, 38, 255), IsAntialias = true };
        canvas.DrawCircle(80f, 80f, 46f, paint);

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
    }
}
