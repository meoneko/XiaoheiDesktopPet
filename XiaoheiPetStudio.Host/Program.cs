using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;

namespace XiaoheiPetStudio.Host;

/// <summary>
/// Dual-mode Studio Host executable serving MCP stdio, Named Pipe daemon, and CLI subcommands.
/// </summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        CliParseResult parsed = CliCommandParser.Parse(args);
        if (!string.IsNullOrWhiteSpace(parsed.Error))
        {
            WriteErrorJson(parsed.Error);
            return 1;
        }

        switch (parsed.Mode)
        {
            case HostExecutionMode.Help:
                PrintUsage();
                return 0;

            case HostExecutionMode.Mcp:
                return await RunMcpAsync().ConfigureAwait(false);

            case HostExecutionMode.Daemon:
                return await RunDaemonAsync(parsed.PipeName, parsed.IdleSeconds).ConfigureAwait(false);

            case HostExecutionMode.Cli:
                return await RunCliAsync(parsed).ConfigureAwait(false);

            default:
                return 1;
        }
    }

    private static async Task<int> RunMcpAsync()
    {
        using var dispatcher = new StudioHostDispatcher();
        var server = new McpStdioServer(dispatcher);
        await server.RunAsync().ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> RunDaemonAsync(string pipeName, int idleSeconds)
    {
        using var dispatcher = new StudioHostDispatcher();
        var daemon = new NamedPipeDaemonServer(pipeName, TimeSpan.FromSeconds(idleSeconds), dispatcher);
        await daemon.RunAsync(CancellationToken.None).ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> RunCliAsync(CliParseResult parsed)
    {
        if (parsed.Request is null)
        {
            WriteErrorJson("Missing CLI command request.");
            return 1;
        }

        HostCommandRequest request = parsed.Request;
        HostCommandResponse response;

        if (parsed.NoDaemon)
        {
            using var dispatcher = new StudioHostDispatcher();
            response = dispatcher.Execute(request);
        }
        else
        {
            var client = new NamedPipeDaemonClient();
            response = await client.SendAsync(parsed.PipeName, parsed.IdleSeconds, request).ConfigureAwait(false);
        }

        if (response.Success && response.Payload.HasValue)
        {
            Console.WriteLine(JsonSerializer.Serialize(response.Payload.Value, StudioHostDispatcher.JsonOptions));
            return 0;
        }

        if (response.Payload.HasValue)
        {
            Console.WriteLine(JsonSerializer.Serialize(response.Payload.Value, StudioHostDispatcher.JsonOptions));
            return 1;
        }

        WriteErrorJson(response.Error ?? "Command failed.");
        return 1;
    }

    private static void WriteErrorJson(string error)
    {
        Console.WriteLine(JsonSerializer.Serialize(new { success = false, error }, StudioHostDispatcher.JsonOptions));
    }

    private static void PrintUsage()
    {
        Console.WriteLine("XiaoheiPetStudio.Host — Dual-mode Studio Host (CLI + Named Pipe Daemon + MCP stdio)");
        Console.WriteLine("Modes:");
        Console.WriteLine("  mcp                              Run MCP JSON-RPC 2.0 server over stdio");
        Console.WriteLine("  --daemon [--pipe N] [--idle-seconds S]");
        Console.WriteLine("  project <action> [options]       Manage Studio Projects");
        Console.WriteLine(
            "                                   (create|open|status|import-raw|import-walk|import-part|save|close|list-runs)");
        Console.WriteLine("  cleanup_split [options]          Tune cleanup, split guides, overlap/feather & diagnostics");
        Console.WriteLine("  rig [options]                    Tune pivots, eyes, sclera fill, palette & special poses");
        Console.WriteLine("  walk_bake [options]              Bake C2 mesh or pre-normalized Grid Sheet Walk Cycle");
        Console.WriteLine("  walk_optimize [options]          Optimize Gait Profile via seeded LHS + CMA-ES inner loop");
        Console.WriteLine("  preview [options]                Render Run Artifact (Contact Sheet, Overlay, GIF, metrics)");
        Console.WriteLine("  export [options]                 Atomically export Character Pack");
        Console.WriteLine("  execute_code [options]           Run C# Roslyn Code Mode script against warm handles");
        Console.WriteLine("Options:");
        Console.WriteLine("  --no-daemon                      Execute CLI command in-process without starting daemon");
        Console.WriteLine("  --pipe <name>                    Named Pipe name for daemon communication");
    }
}
