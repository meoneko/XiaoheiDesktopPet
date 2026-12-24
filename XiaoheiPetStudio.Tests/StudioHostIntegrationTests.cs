using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading.Tasks;
using SkiaSharp;
using XiaoheiDesktopPet.Services;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless end-to-end integration tests for <c>XiaoheiPetStudio.Host</c>:
/// CLI (--no-daemon and auto-started Named Pipe daemon with idle shutdown),
/// MCP JSON-RPC stdio (including opt-in inline image), Run Artifact output integrity,
/// and atomic Character Pack export triggering hot-reload in <see cref="CharacterPackManager"/>.
/// </summary>
public sealed class StudioHostIntegrationTests : IDisposable
{
    private readonly string _tempRoot;

    public StudioHostIntegrationTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-host-e2e-" + Guid.NewGuid().ToString("N"));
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
            // Ignore temp cleanup errors on Windows file handles.
        }
    }

    [Fact]
    public async Task Cli_no_daemon_mode_runs_project_preview_and_export_end_to_end()
    {
        string rawImagePath = Path.Combine(_tempRoot, "raw_pet.png");
        WriteSampleCharacterPng(rawImagePath);

        string projectDir = Path.Combine(_tempRoot, "studio_proj_nodaemon");
        string charsRoot = Path.Combine(_tempRoot, "Characters");

        (int createCode, string createOut) = await RunHostCliAsync(
            "project", "create",
            "--no-daemon",
            "--project", projectDir,
            "--character-id", "calico",
            "--display-name", "Calico",
            "--raw-image", rawImagePath);
        Assert.Equal(0, createCode);

        using (JsonDocument createDoc = JsonDocument.Parse(createOut))
        {
            Assert.Equal("calico", createDoc.RootElement.GetProperty("characterId").GetString());
            Assert.True(createDoc.RootElement.GetProperty("hasRawSource").GetBoolean());
        }

        (int previewCode, string previewOut) = await RunHostCliAsync(
            "preview",
            "--no-daemon",
            "--project", projectDir,
            "--state", "Idle",
            "--frames", "4",
            "--fps", "8",
            "--width", "128",
            "--height", "128");
        Assert.Equal(0, previewCode);

        using (JsonDocument previewDoc = JsonDocument.Parse(previewOut))
        {
            string? contactSheet = previewDoc.RootElement.GetProperty("contactSheetPath").GetString();
            string? gifPath = previewDoc.RootElement.GetProperty("animatedPreviewPath").GetString();
            string? metricsPath = previewDoc.RootElement.GetProperty("metricsPath").GetString();

            Assert.False(string.IsNullOrWhiteSpace(contactSheet));
            Assert.False(string.IsNullOrWhiteSpace(gifPath));
            Assert.False(string.IsNullOrWhiteSpace(metricsPath));
            Assert.True(File.Exists(contactSheet));
            Assert.True(File.Exists(gifPath));
            Assert.True(File.Exists(metricsPath));
            Assert.False(previewDoc.RootElement.TryGetProperty("inlineImageBase64", out _));
        }

        (int exportCode, string exportOut) = await RunHostCliAsync(
            "export",
            "--no-daemon",
            "--project", projectDir,
            "--output-root", charsRoot);
        Assert.Equal(0, exportCode);

        using (JsonDocument exportDoc = JsonDocument.Parse(exportOut))
        {
            string? charDir = exportDoc.RootElement.GetProperty("characterDirectory").GetString();
            Assert.False(string.IsNullOrWhiteSpace(charDir));
            Assert.True(File.Exists(Path.Combine(charDir, "rig.json")));
            Assert.True(File.Exists(Path.Combine(charDir, "anim.json")));
            Assert.True(File.Exists(Path.Combine(charDir, "main_idle.png")));
        }
    }

    [Fact]
    public async Task Cli_daemon_mode_autostarts_keeps_workspace_warm_and_shuts_down_after_idle_timeout()
    {
        string rawImagePath = Path.Combine(_tempRoot, "raw_daemon.png");
        WriteSampleCharacterPng(rawImagePath);

        string projectDir = Path.Combine(_tempRoot, "studio_proj_daemon");
        string pipeName = "xiaohei-test-pipe-" + Guid.NewGuid().ToString("N");

        (int createCode, string createOut) = await RunHostCliAsync(
            "project", "create",
            "--pipe", pipeName,
            "--idle-seconds", "4",
            "--project", projectDir,
            "--character-id", "daemoncat",
            "--display-name", "Daemon Cat",
            "--raw-image", rawImagePath);
        Assert.Equal(0, createCode);

        using (JsonDocument createDoc = JsonDocument.Parse(createOut))
        {
            Assert.False(createDoc.RootElement.GetProperty("wasWarm").GetBoolean());
        }

        (int previewCode, string previewOut) = await RunHostCliAsync(
            "preview",
            "--pipe", pipeName,
            "--idle-seconds", "4",
            "--project", projectDir,
            "--state", "Happy",
            "--frames", "4",
            "--fps", "8",
            "--width", "128",
            "--height", "128");
        Assert.Equal(0, previewCode);

        using (JsonDocument previewDoc = JsonDocument.Parse(previewOut))
        {
            Assert.True(previewDoc.RootElement.GetProperty("wasWarm").GetBoolean());
            string? contactSheetPath = previewDoc.RootElement.GetProperty("contactSheetPath").GetString();
            Assert.True(File.Exists(contactSheetPath));
        }

        // Wait past the 4-second idle timeout without probing the pipe, then verify it has shut down.
        await Task.Delay(5000);
        bool pipeClosed = false;
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 4000)
        {
            if (!await IsPipeReachableAsync(pipeName))
            {
                pipeClosed = true;
                break;
            }

            await Task.Delay(250);
        }

        Assert.True(pipeClosed, "Expected Named Pipe daemon to shut down after idle timeout.");
    }

    [Fact]
    public async Task Mcp_stdio_process_handles_initialize_tools_list_preview_opt_in_image_and_export()
    {
        string rawImagePath = Path.Combine(_tempRoot, "raw_mcp.png");
        WriteSampleCharacterPng(rawImagePath);

        string projectDir = Path.Combine(_tempRoot, "studio_proj_mcp");
        string charsRoot = Path.Combine(_tempRoot, "McpCharacters");

        string hostExePath = typeof(XiaoheiPetStudio.Host.Program).Assembly.Location;
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(hostExePath);
        startInfo.ArgumentList.Add("mcp");

        using Process? proc = Process.Start(startInfo);
        Assert.NotNull(proc);
        try
        {
            await SendJsonLineAsync(proc.StandardInput, new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new { protocolVersion = "2024-11-05", clientInfo = new { name = "test", version = "1.0" } }
            });
            string? initLine = await proc.StandardOutput.ReadLineAsync();
            Assert.NotNull(initLine);
            using (JsonDocument initDoc = JsonDocument.Parse(initLine))
            {
                Assert.Equal(1, initDoc.RootElement.GetProperty("id").GetInt32());
                string? serverName = initDoc.RootElement
                    .GetProperty("result")
                    .GetProperty("serverInfo")
                    .GetProperty("name")
                    .GetString();
                Assert.Equal("xiaohei-pet-studio-host", serverName);
            }

            await SendJsonLineAsync(proc.StandardInput, new { jsonrpc = "2.0", id = 2, method = "tools/list" });
            string? listLine = await proc.StandardOutput.ReadLineAsync();
            Assert.NotNull(listLine);
            using (JsonDocument listDoc = JsonDocument.Parse(listLine!))
            {
                JsonElement tools = listDoc.RootElement.GetProperty("result").GetProperty("tools");
                Assert.Equal(3, tools.GetArrayLength());
            }

            await SendJsonLineAsync(proc.StandardInput, new
            {
                jsonrpc = "2.0",
                id = 3,
                method = "tools/call",
                @params = new
                {
                    name = "project",
                    arguments = new
                    {
                        action = "create",
                        projectPath = projectDir,
                        characterId = "mcpcat",
                        displayName = "MCP Cat",
                        rawImagePath
                    }
                }
            });
            string? createLine = await proc.StandardOutput.ReadLineAsync();
            Assert.NotNull(createLine);

            // Default preview: compact JSON text only, no inline image block.
            await SendJsonLineAsync(proc.StandardInput, new
            {
                jsonrpc = "2.0",
                id = 4,
                method = "tools/call",
                @params = new
                {
                    name = "preview",
                    arguments = new
                    {
                        projectPath = projectDir,
                        state = "Idle",
                        frames = 4,
                        fps = 8,
                        width = 128,
                        height = 128
                    }
                }
            });
            string? previewCompactLine = await proc.StandardOutput.ReadLineAsync();
            Assert.NotNull(previewCompactLine);
            using (JsonDocument compactDoc = JsonDocument.Parse(previewCompactLine!))
            {
                JsonElement content = compactDoc.RootElement.GetProperty("result").GetProperty("content");
                Assert.Equal(1, content.GetArrayLength());
                Assert.Equal("text", content[0].GetProperty("type").GetString());
            }

            // Opt-in includeImage: true attaches inline PNG block.
            await SendJsonLineAsync(proc.StandardInput, new
            {
                jsonrpc = "2.0",
                id = 5,
                method = "tools/call",
                @params = new
                {
                    name = "preview",
                    arguments = new
                    {
                        projectPath = projectDir,
                        state = "Idle",
                        frames = 4,
                        fps = 8,
                        width = 128,
                        height = 128,
                        includeImage = true
                    }
                }
            });
            string? previewImgLine = await proc.StandardOutput.ReadLineAsync();
            Assert.NotNull(previewImgLine);
            using (JsonDocument imgDoc = JsonDocument.Parse(previewImgLine))
            {
                JsonElement content = imgDoc.RootElement.GetProperty("result").GetProperty("content");
                Assert.Equal(2, content.GetArrayLength());
                Assert.Equal("image", content[1].GetProperty("type").GetString());
                Assert.Equal("image/png", content[1].GetProperty("mimeType").GetString());
                string? base64Data = content[1].GetProperty("data").GetString();
                Assert.False(string.IsNullOrWhiteSpace(base64Data));
                byte[] decodedBytes = Convert.FromBase64String(base64Data);
                using SKBitmap decodedBitmap = SKBitmap.Decode(decodedBytes);
                Assert.NotNull(decodedBitmap);
            }

            await SendJsonLineAsync(proc.StandardInput, new
            {
                jsonrpc = "2.0",
                id = 6,
                method = "tools/call",
                @params = new
                {
                    name = "export",
                    arguments = new
                    {
                        projectPath = projectDir,
                        outputRoot = charsRoot
                    }
                }
            });
            string? exportLine = await proc.StandardOutput.ReadLineAsync();
            Assert.NotNull(exportLine);
            using (JsonDocument exportDoc = JsonDocument.Parse(exportLine!))
            {
                Assert.False(exportDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
                Assert.True(File.Exists(Path.Combine(charsRoot, "mcpcat", "rig.json")));
                Assert.True(File.Exists(Path.Combine(charsRoot, "mcpcat", "anim.json")));
            }

            proc.StandardInput.Close();
            await proc.WaitForExitAsync();
            Assert.Equal(0, proc.ExitCode);
        }
        finally
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }
        }
    }

    [Fact]
    public void Host_export_triggers_hot_reload_detection_in_character_pack_manager()
    {
        string rawV1 = Path.Combine(_tempRoot, "raw_v1.png");
        string rawV2 = Path.Combine(_tempRoot, "raw_v2.png");
        WriteSampleCharacterPng(rawV1);
        WriteSampleCharacterPng(rawV2);

        string projectDir = Path.Combine(_tempRoot, "studio_proj_reload");
        string charsRoot = Path.Combine(_tempRoot, "ReloadCharacters");
        Directory.CreateDirectory(charsRoot);

        using var dispatcher = new StudioHostDispatcher();
        HostCommandResponse createResp = dispatcher.Execute(new HostCommandRequest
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
        });
        Assert.True(createResp.Success);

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

        HostCommandResponse saveV2 = dispatcher.Execute(new HostCommandRequest
        {
            Command = "project",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                action = "save",
                projectPath = projectDir,
                characterId = "reloadcat",
                displayName = "Reload Cat V2"
            }, StudioHostDispatcher.JsonOptions)
        });
        Assert.True(saveV2.Success);

        HostCommandResponse exportV2 = dispatcher.Execute(new HostCommandRequest
        {
            Command = "export",
            Arguments = JsonSerializer.SerializeToElement(new
            {
                projectPath = projectDir,
                outputRoot = charsRoot
            }, StudioHostDispatcher.JsonOptions)
        });
        Assert.True(exportV2.Success);

        Assert.True(scheduler.WaitForSchedule(TimeSpan.FromSeconds(5)));
        scheduler.Flush();

        Assert.True(reloadCount >= 1, "Expected CharacterPackManager to detect atomic export hot-reload.");
        Assert.NotNull(lastReloadArgs);
        Assert.Equal("reloadcat", lastReloadArgs.CharacterId);
        Assert.Equal("Reload Cat V2", lastReloadArgs.Pack?.Animation?.DisplayName);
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

    private static async Task<bool> IsPipeReachableAsync(string pipeName)
    {
        using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            await client.ConnectAsync(150);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task SendJsonLineAsync(StreamWriter writer, object payload)
    {
        string json = JsonSerializer.Serialize(payload, StudioHostDispatcher.JsonOptions);
        await writer.WriteLineAsync(json);
        await writer.FlushAsync();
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
