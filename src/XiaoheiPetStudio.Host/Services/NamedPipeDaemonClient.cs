using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiPetStudio.Host.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Connects to an existing Named Pipe Studio Host daemon or auto-starts one in the background.
/// </summary>
public sealed class NamedPipeDaemonClient
{
    private const int InitialConnectTimeoutMs = 250;
    private const int SyncProbeTimeoutMs = 150;
    private const int RetryConnectTimeoutMs = 200;
    private const int StartupTimeoutMs = 6000;
    private const int BusyTimeoutMs = (RoslynCodeModeService.MaxTimeoutSeconds + 30) * 1000;
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    public async Task<HostCommandResponse> SendAsync(
        string pipeName,
        int idleSeconds,
        HostCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        NamedPipeClientStream? client = await TryConnectAsync(
            pipeName,
            InitialConnectTimeoutMs,
            cancellationToken).ConfigureAwait(false);

        if (client is null)
        {
            client = await ConnectOrStartDaemonAsync(pipeName, idleSeconds, cancellationToken).ConfigureAwait(false);
        }

        await using (client)
        {
            using var writer = new StreamWriter(client, Utf8WithoutBom, bufferSize: 4096, leaveOpen: true)
            {
                AutoFlush = true
            };
            using var reader = new StreamReader(
                client,
                Utf8WithoutBom,
                detectEncodingFromByteOrderMarks: false,
                leaveOpen: true);

            string requestJson = JsonSerializer.Serialize(request, StudioHostDispatcher.JsonOptions);
            await writer.WriteLineAsync(requestJson.AsMemory(), cancellationToken).ConfigureAwait(false);

            string? responseLine = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(responseLine))
            {
                return new HostCommandResponse
                {
                    Success = false,
                    Error = "Studio Host daemon closed the pipe without returning a response."
                };
            }

            HostCommandResponse? response = JsonSerializer.Deserialize<HostCommandResponse>(
                responseLine,
                StudioHostDispatcher.JsonOptions);

            return response ?? new HostCommandResponse
            {
                Success = false,
                Error = "Failed to deserialize Studio Host daemon response."
            };
        }
    }

    private static async Task<NamedPipeClientStream> ConnectOrStartDaemonAsync(
        string pipeName,
        int idleSeconds,
        CancellationToken cancellationToken)
    {
        // Keep OS Mutex strictly synchronous on one thread — never hold a Mutex across await.
        NamedPipeClientStream? existing = EnsureDaemonStartedSynchronously(pipeName, idleSeconds);
        if (existing is not null)
        {
            return existing;
        }

        return await WaitForDaemonAsync(pipeName, idleSeconds, cancellationToken).ConfigureAwait(false);
    }

    private static NamedPipeClientStream? EnsureDaemonStartedSynchronously(string pipeName, int idleSeconds)
    {
        using var startupMutex = new Mutex(false, $"Local\\xiaohei-host-daemon-{pipeName}");
        bool acquired = false;
        try
        {
            try
            {
                acquired = startupMutex.WaitOne(StartupTimeoutMs);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            NamedPipeClientStream? existing = TryConnectSync(pipeName, SyncProbeTimeoutMs);
            if (existing is not null)
            {
                return existing;
            }

            if (!NamedPipeDaemonServer.IsRunning(pipeName))
            {
                StartBackgroundDaemon(pipeName, idleSeconds);
            }

            return null;
        }
        finally
        {
            if (acquired)
            {
                startupMutex.ReleaseMutex();
            }
        }
    }

    private static async Task<NamedPipeClientStream> WaitForDaemonAsync(
        string pipeName,
        int idleSeconds,
        CancellationToken cancellationToken)
    {
        Stopwatch sw = Stopwatch.StartNew();
        bool wasRunning = NamedPipeDaemonServer.IsRunning(pipeName);
        // A running daemon that does not answer is busy with the command of another client.
        while (sw.ElapsedMilliseconds < (wasRunning ? BusyTimeoutMs : StartupTimeoutMs))
        {
            NamedPipeClientStream? client = await TryConnectAsync(
                pipeName,
                RetryConnectTimeoutMs,
                cancellationToken).ConfigureAwait(false);
            if (client is not null)
            {
                return client;
            }

            bool isRunning = NamedPipeDaemonServer.IsRunning(pipeName);
            if (wasRunning && !isRunning)
            {
                NamedPipeClientStream? restarted = EnsureDaemonStartedSynchronously(pipeName, idleSeconds);
                if (restarted is not null)
                {
                    return restarted;
                }

                sw.Restart();
            }

            wasRunning = isRunning;
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException($"Timed out waiting for Studio Host daemon on pipe '{pipeName}'.");
    }

    private static NamedPipeClientStream? TryConnectSync(string pipeName, int timeoutMs)
    {
        var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            client.Connect(timeoutMs);
            return client;
        }
        catch (TimeoutException)
        {
            client.Dispose();
            return null;
        }
        catch (IOException)
        {
            client.Dispose();
            return null;
        }
    }

    private static async Task<NamedPipeClientStream?> TryConnectAsync(
        string pipeName,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            await client.ConnectAsync(timeoutMs, cancellationToken).ConfigureAwait(false);
            return client;
        }
        catch (TimeoutException)
        {
            client.Dispose();
            return null;
        }
        catch (IOException)
        {
            client.Dispose();
            return null;
        }
    }

    private static void StartBackgroundDaemon(string pipeName, int idleSeconds)
    {
        string? processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            throw new InvalidOperationException("Unable to determine XiaoheiPetStudio.Host executable path.");
        }

        string safeIdle = Math.Max(1, idleSeconds).ToString();
        string quotedPipe = QuoteWindowsArgument(pipeName);
        string exeName = Path.GetFileNameWithoutExtension(processPath);
        string baseFlags = $"--daemon --pipe {quotedPipe} --idle-seconds {safeIdle}";
        string daemonArgs = string.Equals(exeName, "dotnet", StringComparison.OrdinalIgnoreCase)
            ? $"{QuoteWindowsArgument(typeof(NamedPipeDaemonClient).Assembly.Location)} {baseFlags}"
            : baseFlags;

        // UseShellExecute = true (with Arguments, not ArgumentList) uses ShellExecuteExW so the
        // background daemon never inherits the parent CLI's redirected stdout/stderr pipe handles.
        var startInfo = new ProcessStartInfo
        {
            FileName = processPath,
            Arguments = daemonArgs,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        using Process? started = Process.Start(startInfo);
    }

    private static string QuoteWindowsArgument(string value)
    {
        string escaped = value.Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }
}
