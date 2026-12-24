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
    private const int RetryConnectTimeoutMs = 200;
    private const int StartupTimeoutMs = 6000;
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
        using var startupMutex = new Mutex(false, $"Local\\xiaohei-host-daemon-{pipeName}");
        bool acquired = false;
        try
        {
            acquired = startupMutex.WaitOne(StartupTimeoutMs);
            NamedPipeClientStream? existing = await TryConnectAsync(
                pipeName,
                InitialConnectTimeoutMs,
                cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                return existing;
            }

            StartBackgroundDaemon(pipeName, idleSeconds);
            return await WaitForDaemonAsync(pipeName, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (acquired)
            {
                startupMutex.ReleaseMutex();
            }
        }
    }

    private static async Task<NamedPipeClientStream> WaitForDaemonAsync(string pipeName, CancellationToken cancellationToken)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < StartupTimeoutMs)
        {
            NamedPipeClientStream? client = await TryConnectAsync(
                pipeName,
                RetryConnectTimeoutMs,
                cancellationToken).ConfigureAwait(false);
            if (client is not null)
            {
                return client;
            }

            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException($"Timed out waiting for Studio Host daemon on pipe '{pipeName}'.");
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

        var startInfo = new ProcessStartInfo
        {
            FileName = processPath,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        string exeName = Path.GetFileNameWithoutExtension(processPath);
        if (string.Equals(exeName, "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            string entryAssembly = typeof(NamedPipeDaemonClient).Assembly.Location;
            startInfo.ArgumentList.Add(entryAssembly);
        }

        startInfo.ArgumentList.Add("--daemon");
        startInfo.ArgumentList.Add("--pipe");
        startInfo.ArgumentList.Add(pipeName);
        startInfo.ArgumentList.Add("--idle-seconds");
        startInfo.ArgumentList.Add(Math.Max(1, idleSeconds).ToString());

        Process.Start(startInfo);
    }
}
