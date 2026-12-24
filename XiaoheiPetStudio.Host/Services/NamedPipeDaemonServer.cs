using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiPetStudio.Host.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Background Named Pipe server keeping warm <see cref="StudioHostDispatcher"/> workspaces
/// in memory across CLI invocations and shutting down automatically after an idle timeout.
/// </summary>
public sealed class NamedPipeDaemonServer
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _pipeName;
    private readonly TimeSpan _idleTimeout;
    private readonly StudioHostDispatcher _dispatcher;
    private readonly Func<DateTimeOffset> _utcNowProvider;
    private readonly TimeSpan _idlePollInterval;
    private long _lastActivityUtcTicks;

    public NamedPipeDaemonServer(
        string pipeName,
        TimeSpan idleTimeout,
        StudioHostDispatcher dispatcher,
        Func<DateTimeOffset>? utcNowProvider = null,
        TimeSpan? idlePollInterval = null)
    {
        if (string.IsNullOrWhiteSpace(pipeName))
        {
            throw new ArgumentException("Pipe name cannot be empty.", nameof(pipeName));
        }

        _pipeName = pipeName;
        _idleTimeout = idleTimeout > TimeSpan.Zero ? idleTimeout : TimeSpan.FromSeconds(1);
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        double clampedPollMs = Math.Clamp(_idleTimeout.TotalMilliseconds / 4.0, 25.0, 1000.0);
        _idlePollInterval = idlePollInterval ?? TimeSpan.FromMilliseconds(clampedPollMs);
        _lastActivityUtcTicks = _utcNowProvider().UtcTicks;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        using var shutdownCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task idleMonitorTask = MonitorIdleTimeoutAsync(shutdownCts);

        try
        {
            while (!shutdownCts.IsCancellationRequested)
            {
                using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                try
                {
                    await server.WaitForConnectionAsync(shutdownCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                bool stopRequested = await HandleClientConnectionAsync(server, shutdownCts.Token).ConfigureAwait(false);

                if (stopRequested)
                {
                    shutdownCts.Cancel();
                }
            }
        }
        finally
        {
            shutdownCts.Cancel();
            try
            {
                await idleMonitorTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
        }
    }

    private async Task<bool> HandleClientConnectionAsync(NamedPipeServerStream server, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(server, Utf8WithoutBom, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        using var writer = new StreamWriter(server, Utf8WithoutBom, bufferSize: 4096, leaveOpen: true)
        {
            AutoFlush = true
        };

        string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        Interlocked.Exchange(ref _lastActivityUtcTicks, _utcNowProvider().UtcTicks);

        HostCommandRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<HostCommandRequest>(line, StudioHostDispatcher.JsonOptions);
        }
        catch (JsonException ex)
        {
            var parseError = new HostCommandResponse { Success = false, Error = ex.Message };
            string errorJson = JsonSerializer.Serialize(parseError, StudioHostDispatcher.JsonOptions);
            await writer.WriteLineAsync(errorJson).ConfigureAwait(false);
            return false;
        }

        if (request is null)
        {
            var nullError = new HostCommandResponse { Success = false, Error = "Empty request payload." };
            string nullJson = JsonSerializer.Serialize(nullError, StudioHostDispatcher.JsonOptions);
            await writer.WriteLineAsync(nullJson).ConfigureAwait(false);
            return false;
        }

        if (string.Equals(request.Command, "shutdown", StringComparison.OrdinalIgnoreCase))
        {
            var ack = new HostCommandResponse
            {
                Success = true,
                Payload = JsonSerializer.SerializeToElement(new { status = "shutting_down" }, StudioHostDispatcher.JsonOptions)
            };
            await writer.WriteLineAsync(JsonSerializer.Serialize(ack, StudioHostDispatcher.JsonOptions)).ConfigureAwait(false);
            return true;
        }

        HostCommandResponse response = _dispatcher.Execute(request, cancellationToken);
        string responseJson = JsonSerializer.Serialize(response, StudioHostDispatcher.JsonOptions);
        await writer.WriteLineAsync(responseJson).ConfigureAwait(false);
        return false;
    }

    private async Task MonitorIdleTimeoutAsync(CancellationTokenSource shutdownCts)
    {
        while (!shutdownCts.IsCancellationRequested)
        {
            await Task.Delay(_idlePollInterval, shutdownCts.Token).ConfigureAwait(false);
            long lastTicks = Interlocked.Read(ref _lastActivityUtcTicks);
            TimeSpan elapsed = TimeSpan.FromTicks(_utcNowProvider().UtcTicks - lastTicks);
            if (elapsed >= _idleTimeout)
            {
                shutdownCts.Cancel();
                break;
            }
        }
    }
}
