using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using SkiaSharp;
using XiaoheiPetStudio.Host.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless integration tests for Roslyn Code Mode (<c>execute_code</c>) across CLI and MCP:
/// multi-turn warm-handle workflows (open, bake, objective sweep, contact sheet, export),
/// fresh per-call local variable scopes, blocked System.IO/Process guardrails, and timeout cancellation.
/// </summary>
public sealed class CodeModeExecutionTests : IDisposable
{
    private readonly string _tempRoot;

    public CodeModeExecutionTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-codemode-" + Guid.NewGuid().ToString("N"));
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
            // Ignore transient Windows file lock during temp cleanup.
        }
    }

    [Fact]
    public async Task Execute_code_is_exposed_via_cli_and_mcp_and_runs_multi_turn_workflow()
    {
        string rawImagePath = Path.Combine(_tempRoot, "raw_pet.png");
        WriteSampleCharacterPng(rawImagePath);

        string projectDir = Path.Combine(_tempRoot, "proj_codemode");
        string charsRoot = Path.Combine(_tempRoot, "Characters");

        using var dispatcher = new StudioHostDispatcher();
        var mcp = new McpStdioServer(dispatcher);

        string? listJson = mcp.ProcessMessage("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""");
        Assert.NotNull(listJson);
        using (JsonDocument listDoc = JsonDocument.Parse(listJson))
        {
            JsonElement tools = listDoc.RootElement.GetProperty("result").GetProperty("tools");
            bool hasExecuteCode = false;
            foreach (JsonElement tool in tools.EnumerateArray())
            {
                if (tool.GetProperty("name").GetString() == "execute_code")
                {
                    hasExecuteCode = true;
                    break;
                }
            }

            Assert.True(hasExecuteCode, "MCP tools/list must expose execute_code.");
        }

        string turn1Script = $$"""
            var h = Studio.Create(@"{{projectDir}}", "calico", "Calico", "#FFB74D", @"{{rawImagePath}}");
            var bakeId = Studio.BakeWalk(h, frameCount: 8, fps: 10, frameWidth: 96, frameHeight: 96);
            var t2 = Metrics.ComputeBakeTier2(bakeId, h);
            return new { h, bakeId, loopSeam = t2.LoopSeam };
            """;

        using (JsonDocument turn1Doc = CallMcpExecuteCode(mcp, 2, turn1Script))
        {
            Assert.False(turn1Doc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(turn1Doc);
            Assert.Equal("ok", payload.RootElement.GetProperty("status").GetString());
            Assert.Equal(1, payload.RootElement.GetProperty("warmProjects").GetInt32());
            Assert.Equal(1, payload.RootElement.GetProperty("warmBakes").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(
                payload.RootElement.GetProperty("returnValue").GetProperty("bakeId").GetString()));
        }

        // Turn 2 reuses the warm handle & redeclares `var h` in a clean local scope.
        string turn2Script = $$"""
            var h = Studio.ListHandles()[0].HandleId;
            var objectives = new[]
            {
                Optimizer.CreateObjective("balanced"),
                Optimizer.CreateObjective("ghibli")
            };
            var sweep = Optimizer.SweepObjectives(
                h,
                objectives,
                seed: 42,
                lhsSamples: 6,
                generations: 2,
                topK: 2,
                persistBest: true);
            var sheet = Preview.RenderContactSheet(
                h,
                PreviewAnimationState.Walk,
                frames: 4,
                fps: 8,
                width: 96,
                height: 96,
                label: "codemode-walk");
            var exported = Studio.Export(h, @"{{charsRoot}}");
            return new
            {
                sweepCount = sweep.Count,
                contactSheetPath = sheet.ContactSheetPath,
                charDir = exported.CharacterDirectory
            };
            """;

        using (JsonDocument turn2Doc = CallMcpExecuteCode(mcp, 3, turn2Script))
        {
            Assert.False(turn2Doc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(turn2Doc);
            Assert.Equal("ok", payload.RootElement.GetProperty("status").GetString());
            JsonElement ret = payload.RootElement.GetProperty("returnValue");
            Assert.Equal(2, ret.GetProperty("sweepCount").GetInt32());

            string? contactSheetPath = ret.GetProperty("contactSheetPath").GetString();
            string? charDir = ret.GetProperty("charDir").GetString();
            Assert.False(string.IsNullOrWhiteSpace(contactSheetPath));
            Assert.False(string.IsNullOrWhiteSpace(charDir));
            Assert.True(File.Exists(contactSheetPath));
            Assert.True(File.Exists(Path.Combine(charDir, "rig.json")));
            Assert.True(File.Exists(Path.Combine(charDir, "anim.json")));
            Assert.True(File.Exists(Path.Combine(charDir, "walk_sheet.png")));
        }

        // Verify CLI --no-daemon execute_code parity.
        (int cliCode, string cliOut) = await RunHostCliAsync(
            "execute_code",
            "--no-daemon",
            "--timeout", "30",
            "--code", "var x = 6 * 7; return x;");
        Assert.Equal(0, cliCode);
        using (JsonDocument cliDoc = JsonDocument.Parse(cliOut))
        {
            Assert.Equal("ok", cliDoc.RootElement.GetProperty("status").GetString());
            Assert.Equal(42, cliDoc.RootElement.GetProperty("returnValue").GetInt32());
        }
    }

    [Fact]
    public void Execute_code_starts_with_clean_local_scope_each_turn()
    {
        using var dispatcher = new StudioHostDispatcher();
        var mcp = new McpStdioServer(dispatcher);

        using (JsonDocument doc1 = CallMcpExecuteCode(mcp, 10, """int x = 10; string label = "first"; return x;"""))
        {
            using JsonDocument payload1 = ParseMcpTextPayload(doc1);
            Assert.Equal("ok", payload1.RootElement.GetProperty("status").GetString());
            Assert.Equal(10, payload1.RootElement.GetProperty("returnValue").GetInt32());
        }

        using (JsonDocument doc2 = CallMcpExecuteCode(
            mcp,
            11,
            """int x = 25; string label = "second"; return $"{label}:{x}";"""))
        {
            using JsonDocument payload2 = ParseMcpTextPayload(doc2);
            Assert.Equal("ok", payload2.RootElement.GetProperty("status").GetString());
            Assert.Equal("second:25", payload2.RootElement.GetProperty("returnValue").GetString());
        }
    }

    [Fact]
    public void Execute_code_blocks_direct_system_io_and_process_apis()
    {
        using var dispatcher = new StudioHostDispatcher();
        var mcp = new McpStdioServer(dispatcher);

        string[] blockedScripts =
        {
            """
            using System.IO;
            File.WriteAllText("blocked.txt", "nope");
            return 1;
            """,
            """
            return System.IO.Directory.GetCurrentDirectory();
            """,
            """
            var p = System.Diagnostics.Process.Start("cmd.exe");
            return p?.Id;
            """
        };

        for (int i = 0; i < blockedScripts.Length; i++)
        {
            using JsonDocument doc = CallMcpExecuteCode(mcp, 20 + i, blockedScripts[i]);
            Assert.True(doc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(doc);
            Assert.Equal("guardrail_error", payload.RootElement.GetProperty("status").GetString());
            Assert.True(payload.RootElement.GetProperty("violations").GetArrayLength() > 0);
        }

        // Verify MCP server remains healthy after guardrail rejections.
        using JsonDocument okDoc = CallMcpExecuteCode(mcp, 30, "return 123;");
        Assert.False(okDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        using JsonDocument okPayload = ParseMcpTextPayload(okDoc);
        Assert.Equal("ok", okPayload.RootElement.GetProperty("status").GetString());
        Assert.Equal(123, okPayload.RootElement.GetProperty("returnValue").GetInt32());
    }

    [Fact]
    public void Execute_code_enforces_timeout_and_returns_structured_diagnostics_without_crashing()
    {
        using var dispatcher = new StudioHostDispatcher();
        var mcp = new McpStdioServer(dispatcher);

        string timeoutScript = """
            while (true)
            {
                CancellationToken.ThrowIfCancellationRequested();
                await Task.Delay(25, CancellationToken);
            }
            """;

        using (JsonDocument timeoutDoc = CallMcpExecuteCode(mcp, 40, timeoutScript, timeoutSeconds: 1))
        {
            Assert.True(timeoutDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(timeoutDoc);
            Assert.Equal("timeout", payload.RootElement.GetProperty("status").GetString());
            Assert.True(payload.RootElement.GetProperty("timedOut").GetBoolean());
            Assert.Equal(1, payload.RootElement.GetProperty("timeoutSeconds").GetInt32());
        }

        // Timeout values above 300s are clamped to 300s.
        using (JsonDocument clampedDoc = CallMcpExecuteCode(mcp, 41, "return 7;", timeoutSeconds: 999))
        {
            using JsonDocument payload = ParseMcpTextPayload(clampedDoc);
            Assert.Equal("ok", payload.RootElement.GetProperty("status").GetString());
            Assert.Equal(300, payload.RootElement.GetProperty("timeoutSeconds").GetInt32());
        }

        // Compile error returns structured diagnostics.
        using (JsonDocument compileDoc = CallMcpExecuteCode(mcp, 42, "int x = \"wrong\"; return x;"))
        {
            Assert.True(compileDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(compileDoc);
            Assert.Equal("compile_error", payload.RootElement.GetProperty("status").GetString());
            Assert.True(payload.RootElement.GetProperty("diagnostics").GetArrayLength() > 0);
        }

        // Runtime exception returns structured error without crashing host.
        using (JsonDocument runtimeDoc = CallMcpExecuteCode(
            mcp,
            43,
            """throw new InvalidOperationException("boom");"""))
        {
            Assert.True(runtimeDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(runtimeDoc);
            Assert.Equal("runtime_error", payload.RootElement.GetProperty("status").GetString());
            Assert.Equal("System.InvalidOperationException", payload.RootElement.GetProperty("exceptionType").GetString());
            Assert.Equal("boom", payload.RootElement.GetProperty("error").GetString());
        }
    }

    [Fact]
    public async Task Execute_code_async_await_and_concurrent_console_capture_do_not_deadlock_or_race()
    {
        Task<string> runA = Task.Run(() =>
        {
            using var dispatcher = new StudioHostDispatcher();
            var mcp = new McpStdioServer(dispatcher);
            const string script = """
                await Task.Delay(25, CancellationToken);
                Console.WriteLine("marker-alpha");
                var handles = Studio.ListHandles();
                return handles.Count;
                """;
            using JsonDocument doc = CallMcpExecuteCode(mcp, 100, script, timeoutSeconds: 10);
            Assert.False(doc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(doc);
            Assert.Equal("ok", payload.RootElement.GetProperty("status").GetString());
            return string.Join("|", payload.RootElement.GetProperty("logs").EnumerateArray());
        });

        Task<string> runB = Task.Run(() =>
        {
            using var dispatcher = new StudioHostDispatcher();
            var mcp = new McpStdioServer(dispatcher);
            const string script = """
                await Task.Delay(25, CancellationToken);
                Console.WriteLine("marker-beta");
                var handles = Studio.ListHandles();
                return handles.Count;
                """;
            using JsonDocument doc = CallMcpExecuteCode(mcp, 101, script, timeoutSeconds: 10);
            Assert.False(doc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
            using JsonDocument payload = ParseMcpTextPayload(doc);
            Assert.Equal("ok", payload.RootElement.GetProperty("status").GetString());
            return string.Join("|", payload.RootElement.GetProperty("logs").EnumerateArray());
        });

        string[] logs = await Task.WhenAll(runA, runB);
        Assert.Contains("marker-alpha", logs[0], StringComparison.Ordinal);
        Assert.DoesNotContain("marker-beta", logs[0], StringComparison.Ordinal);
        Assert.Contains("marker-beta", logs[1], StringComparison.Ordinal);
        Assert.DoesNotContain("marker-alpha", logs[1], StringComparison.Ordinal);
    }

    private static JsonDocument CallMcpExecuteCode(
        McpStdioServer mcp,
        int id,
        string code,
        int? timeoutSeconds = null)
    {
        object arguments = timeoutSeconds.HasValue
            ? new { code, timeoutSeconds = timeoutSeconds.Value }
            : new { code };

        string requestJson = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id,
            method = "tools/call",
            @params = new
            {
                name = "execute_code",
                arguments
            }
        });

        string? responseJson = mcp.ProcessMessage(requestJson);
        Assert.NotNull(responseJson);
        return JsonDocument.Parse(responseJson);
    }

    private static JsonDocument ParseMcpTextPayload(JsonDocument mcpResponse)
    {
        string? text = mcpResponse.RootElement
            .GetProperty("result")
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString();
        Assert.False(string.IsNullOrWhiteSpace(text));
        return JsonDocument.Parse(text);
    }

    private static async Task<(int ExitCode, string Stdout)> RunHostCliAsync(params string[] args)
    {
        string hostExe = Path.Combine(AppContext.BaseDirectory, "XiaoheiPetStudio.Host.exe");
        string hostDll = Path.Combine(AppContext.BaseDirectory, "XiaoheiPetStudio.Host.dll");

        var startInfo = File.Exists(hostExe)
            ? new ProcessStartInfo(hostExe)
            : new ProcessStartInfo("dotnet", $"\"{hostDll}\"");

        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.CreateNoWindow = true;

        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start XiaoheiPetStudio.Host.");
        string stdout = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, stdout.Trim());
    }

    private static void WriteSampleCharacterPng(string path)
    {
        using var bmp = new SKBitmap(160, 160, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);

        using var bodyPaint = new SKPaint { Color = new SKColor(0xE8, 0xA8, 0x5C, 0xFF), IsAntialias = true };
        using var headPaint = new SKPaint { Color = new SKColor(0xFF, 0xD7, 0x99, 0xFF), IsAntialias = true };
        canvas.DrawOval(80, 108, 32, 26, bodyPaint);
        canvas.DrawCircle(80, 62, 26, headPaint);
        canvas.DrawRect(54, 122, 12, 24, bodyPaint);
        canvas.DrawRect(94, 122, 12, 24, bodyPaint);

        using var stream = File.Open(path, FileMode.Create, FileAccess.Write, FileShare.None);
        bmp.Encode(stream, SKEncodedImageFormat.Png, 100);
    }
}
