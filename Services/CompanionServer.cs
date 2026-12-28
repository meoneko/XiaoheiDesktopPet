using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public sealed class CompanionServer : IDisposable
{
    public const int MaxBodyBytes = 64 * 1024;
    public const int MaxBodiesAtOnce = 8;
    public static readonly TimeSpan BodyDeadline = TimeSpan.FromSeconds(2);

    private const string EventsPath = "/events";
    // Windows error codes for a port or prefix that someone else holds.
    private const int SharingViolation = 32;
    private const int AlreadyExists = 183;

    private readonly HttpListener _listener;
    private readonly string _host;
    private readonly byte[] _authorization;
    private readonly Action<CompanionEvent> _receive;
    private readonly TimeSpan _bodyDeadline;
    private int _bodiesBeingRead;

    private CompanionServer(
        HttpListener listener, int port, string token, Action<CompanionEvent> receive, TimeSpan bodyDeadline)
    {
        _listener = listener;
        _host = $"127.0.0.1:{port}";
        _authorization = Encoding.UTF8.GetBytes($"Bearer {token}");
        _receive = receive;
        _bodyDeadline = bodyDeadline;
        // Off the caller's thread, so that no request is ever handled on the UI thread.
        _ = Task.Run(AcceptAsync);
    }

    // receive is called on a thread pool thread.
    public static CompanionServerStatus Start(
        int port, string token, Action<CompanionEvent> receive, TimeSpan bodyDeadline, out CompanionServer? server)
    {
        server = null;
        var listener = new HttpListener();
        try
        {
            // Asked first, because http.sys lets two programs share a port when their prefixes differ.
            if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(end => end.Port == port))
            {
                return CompanionServerStatus.PortBusy;
            }

            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();
        }
        catch (HttpListenerException exception)
        {
            return exception.ErrorCode is SharingViolation or AlreadyExists
                ? CompanionServerStatus.PortBusy
                : CompanionServerStatus.Failed;
        }
        catch (NetworkInformationException)
        {
            return CompanionServerStatus.Failed;
        }

        server = new CompanionServer(listener, port, token, receive, bodyDeadline);
        return CompanionServerStatus.Running;
    }

    // Does not wait for requests in progress, so no caller can delay the exit.
    public void Dispose() => _listener.Close();

    private async Task AcceptAsync()
    {
        while (_listener.IsListening)
        {
            try
            {
                _ = HandleAsync(await _listener.GetContextAsync().ConfigureAwait(false));
            }
            catch (Exception exception) when (
                exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                // Closing the listener ends the pending wait this way.
            }
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        try
        {
            int status = Refusal(context.Request) ?? await ReceiveAsync(context.Request).ConfigureAwait(false);
            context.Response.StatusCode = status;
            // One event per connection, so no idle one outlives the server.
            context.Response.KeepAlive = false;
            context.Response.Close(Array.Empty<byte>(), willBlock: false);
        }
        catch (Exception)
        {
            // Whatever a caller does, it ends this request and nothing else.
            context.Response.Abort();
        }
    }

    // Decided from the headers alone, so that only a caller with the token gets its body read.
    private int? Refusal(HttpListenerRequest request)
    {
        // http.sys routes by address and passes any Host on, so a web page that resolves its own name to
        // this machine gets this far.
        if (!IPAddress.IsLoopback(request.LocalEndPoint.Address)
            || (request.Headers["Host"] != _host)
            || (request.Headers["Origin"] != null))
        {
            return (int)HttpStatusCode.Forbidden;
        }

        byte[] presented = Encoding.UTF8.GetBytes(request.Headers["Authorization"] ?? string.Empty);
        if (!CryptographicOperations.FixedTimeEquals(presented, _authorization))
        {
            return (int)HttpStatusCode.Unauthorized;
        }

        if (request.Url?.AbsolutePath != EventsPath)
        {
            return (int)HttpStatusCode.NotFound;
        }

        if (request.HttpMethod != HttpMethod.Post.Method)
        {
            return (int)HttpStatusCode.MethodNotAllowed;
        }

        if (!IsJson(request.ContentType))
        {
            return (int)HttpStatusCode.UnsupportedMediaType;
        }

        return request.ContentLength64 > MaxBodyBytes ? (int)HttpStatusCode.RequestEntityTooLarge : null;
    }

    private static bool IsJson(string? contentType)
        => MediaTypeHeaderValue.TryParse(contentType, out MediaTypeHeaderValue? type)
            && string.Equals(type.MediaType, "application/json", StringComparison.OrdinalIgnoreCase);

    private async Task<int> ReceiveAsync(HttpListenerRequest request)
    {
        try
        {
            if (Interlocked.Increment(ref _bodiesBeingRead) > MaxBodiesAtOnce)
            {
                return (int)HttpStatusCode.ServiceUnavailable;
            }

            // One byte more than allowed, to tell a body without a length that is too long.
            var body = new byte[MaxBodyBytes + 1];
            int length = await request.InputStream
                .ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false)
                .AsTask()
                .WaitAsync(_bodyDeadline)
                .ConfigureAwait(false);
            if (length > MaxBodyBytes)
            {
                return (int)HttpStatusCode.RequestEntityTooLarge;
            }

            if (!CompanionEventReader.TryRead(body.AsMemory(0, length), out CompanionEvent? received))
            {
                return (int)HttpStatusCode.BadRequest;
            }

            if (received != null)
            {
                _receive(received);
            }

            return (int)HttpStatusCode.NoContent;
        }
        finally
        {
            Interlocked.Decrement(ref _bodiesBeingRead);
        }
    }
}
