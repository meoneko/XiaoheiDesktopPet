using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class HostResilienceTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly string _folder = Directory.CreateTempSubdirectory("xiaohei-host-").FullName;
    private readonly string _pipe = "xiaohei-test-" + Guid.NewGuid().ToString("N");
    private readonly StudioHostDispatcher _dispatcher = new();

    public void Dispose()
    {
        _dispatcher.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("""{"id":1,"method":7}""")]
    public async Task The_mcp_server_answers_a_message_that_is_no_request_and_goes_on(string message)
    {
        var output = new StringWriter();
        string ping = """{"jsonrpc":"2.0","id":2,"method":"ping"}""";
        var server = new McpStdioServer(_dispatcher, new StringReader(message + "\n" + ping), output);

        await server.RunAsync();

        string[] answers = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, answers.Length);
        Assert.Contains("\"error\"", answers[0]);
        Assert.Contains("\"result\"", answers[1]);
    }

    [Fact]
    public async Task The_mcp_server_reads_vietnamese_names()
    {
        string project = Path.Combine(_folder, "cat");
        var start = new ProcessStartInfo("dotnet")
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8
        };
        start.ArgumentList.Add(typeof(McpStdioServer).Assembly.Location);
        start.ArgumentList.Add("mcp");
        using Process host = Process.Start(start)!;
        string call = JsonSerializer.Serialize(
            new
            {
                id = 1,
                method = "tools/call",
                @params = new
                {
                    name = "project",
                    arguments = new { action = "create", projectPath = project, displayName = "Mèo Tiểu Hắc" }
                }
            },
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        await host.StandardInput.WriteLineAsync(call);
        host.StandardInput.Close();
        await host.StandardOutput.ReadToEndAsync().WaitAsync(Patience);

        using JsonDocument manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(project, StudioProjectManifest.ManifestFileName)));
        Assert.Equal("Mèo Tiểu Hắc", manifest.RootElement.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task The_daemon_outlives_a_client_that_leaves_without_its_answer()
    {
        using var stop = new CancellationTokenSource();
        Task daemon = StartDaemon(TimeSpan.FromMinutes(1), stop.Token);
        using (NamedPipeClientStream client = await ConnectAsync())
        {
            await client.WriteAsync(Encoding.UTF8.GetBytes(ToLine("System.Threading.Thread.Sleep(300); return 1;")));
        }

        HostCommandResponse answer = await SendAsync("return 2;");

        Assert.True(answer.Success, answer.Error);
        stop.Cancel();
        await daemon.WaitAsync(Patience);
    }

    [Fact]
    public async Task A_second_daemon_on_the_same_pipe_leaves_the_first_alone()
    {
        using var stop = new CancellationTokenSource();
        Task first = StartDaemon(TimeSpan.FromMinutes(1), stop.Token);
        using (await ConnectAsync())
        {
        }

        await StartDaemon(TimeSpan.FromMinutes(1), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(first.IsCompleted);
        stop.Cancel();
        await first.WaitAsync(Patience);
    }

    [Fact]
    public async Task A_client_waits_for_a_daemon_that_is_busy()
    {
        Task daemon = StartDaemon(TimeSpan.FromSeconds(1), CancellationToken.None);
        Task<HostCommandResponse> first = SendAsync("await Task.Delay(7000, CancellationToken); return 1;");
        await Task.Delay(300);

        HostCommandResponse second = await new NamedPipeDaemonClient()
            .SendAsync(_pipe, idleSeconds: 1, ToRequest("return 2;"))
            .WaitAsync(Patience);

        Assert.True(second.Success, second.Error);
        Assert.True((await first).Success);
        await daemon.WaitAsync(Patience);
    }

    [Fact]
    public async Task A_command_longer_than_the_idle_time_is_finished()
    {
        Task daemon = StartDaemon(TimeSpan.FromSeconds(1), CancellationToken.None);

        HostCommandResponse answer = await SendAsync("await Task.Delay(3000, CancellationToken); return 5;");

        Assert.True(answer.Success, answer.Error);
        await daemon.WaitAsync(Patience);
    }

    [Theory]
    [InlineData("while (true) { }")]
    [InlineData("for (;;) ;")]
    [InlineData("do { } while (true);")]
    [InlineData("static void Spin() { while (true) { } } Spin();")]
    [InlineData("class Loop { public static void Spin() { while (true) { } } } Loop.Spin();")]
    [InlineData("again: goto again;")]
    public async Task A_script_that_never_ends_is_stopped_at_its_timeout(string code)
    {
        Task<CodeModeExecutionResult> run = Task.Run(
            () => new RoslynCodeModeService().Execute(_dispatcher, code, timeoutSeconds: 1));

        CodeModeExecutionResult result = await run.WaitAsync(Patience);

        Assert.Equal(CodeModeExecutionResult.StatusTimeout, result.Status);
    }

    [Theory]
    [InlineData("int sum = 0; foreach (int n in new[] { 1, 2 }) sum += n; // adds", 0)]
    [InlineData("int sum = 0;\nwhile (sum < 3)\n{\n#region add\n sum++;\n#endregion\n}\nreturn sum;", 3)]
    [InlineData("int sum = 0;\nwhile (sum < 3)\n#pragma warning disable\n sum++;\nreturn sum;", 3)]
    [InlineData("int sum = 0;\nwhile (sum < 3) { // counts\n sum++; }\nreturn sum;", 3)]
    [InlineData("int sum = 0;\nagain: sum++; if (sum < 3) goto again; else sum *= 2;\nreturn sum;", 6)]
    public void A_script_with_comments_and_directives_in_its_loops_still_runs(string code, int expected)
    {
        CodeModeExecutionResult result = new RoslynCodeModeService().Execute(_dispatcher, code);

        Assert.True(result.Status == CodeModeExecutionResult.StatusOk, result.Error);
        Assert.Equal(expected, int.Parse(result.ReturnValue?.ToString() ?? "0"));
    }

    [Theory]
    [InlineData("#r \"System.Net.Http\"")]
    [InlineData("#load \"other.csx\"")]
    public void A_script_cannot_bring_in_other_code(string directive)
    {
        CodeModeExecutionResult result = new RoslynCodeModeService().Execute(_dispatcher, directive + "\nreturn 1;");

        Assert.Equal(CodeModeExecutionResult.StatusGuardrailError, result.Status);
    }

    private Task StartDaemon(TimeSpan idle, CancellationToken stop)
        => Task.Run(() => new NamedPipeDaemonServer(_pipe, idle, _dispatcher).RunAsync(stop));

    private async Task<NamedPipeClientStream> ConnectAsync()
    {
        var client = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync((int)Patience.TotalMilliseconds);
        return client;
    }

    private async Task<HostCommandResponse> SendAsync(string code)
    {
        using NamedPipeClientStream client = await ConnectAsync();
        await client.WriteAsync(Encoding.UTF8.GetBytes(ToLine(code)));
        using var reader = new StreamReader(client, Encoding.UTF8);
        string? answer = await reader.ReadLineAsync().WaitAsync(Patience);
        Assert.False(string.IsNullOrEmpty(answer), "The daemon closed the pipe without an answer.");
        return JsonSerializer.Deserialize<HostCommandResponse>(answer, StudioHostDispatcher.JsonOptions)!;
    }

    private static string ToLine(string code)
        => JsonSerializer.Serialize(ToRequest(code), StudioHostDispatcher.JsonOptions) + "\n";

    private static HostCommandRequest ToRequest(string code) => new()
    {
        Command = "execute_code",
        Arguments = JsonSerializer.SerializeToElement(new { code })
    };
}
