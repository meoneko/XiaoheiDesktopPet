using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace XiaoheiDesktopPet.Tests;

// Stands where the pet's server would, to see exactly what a relay sends.
internal sealed class FakeCompanionListener : IDisposable
{
    public const string Accepted = "HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n";

    private const string LengthHeader = "Content-Length:";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentQueue<TcpClient> _clients = new();
    private readonly string? _reply;

    public int Port { get; }
    public BlockingCollection<string> Requests { get; } = new();

    public FakeCompanionListener(string? reply = Accepted)
    {
        _reply = reply;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        new Thread(Accept) { IsBackground = true }.Start();
    }

    public void Dispose()
    {
        _listener.Stop();
        foreach (TcpClient client in _clients)
        {
            client.Dispose();
        }
    }

    private void Accept()
    {
        try
        {
            while (true)
            {
                TcpClient client = _listener.AcceptTcpClient();
                _clients.Enqueue(client);
                Serve(client.GetStream());
            }
        }
        catch (Exception exception) when (exception is SocketException or IOException or ObjectDisposedException)
        {
        }
    }

    private void Serve(NetworkStream stream)
    {
        var head = new StringBuilder();
        int next;
        while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal) && ((next = stream.ReadByte()) >= 0))
        {
            head.Append((char)next);
        }

        string text = head.ToString();
        int start = text.IndexOf(LengthHeader, StringComparison.OrdinalIgnoreCase);
        var body = Array.Empty<byte>();
        if (start >= 0)
        {
            start += LengthHeader.Length;
            body = new byte[int.Parse(text[start..text.IndexOf('\r', start)].Trim())];
            stream.ReadExactly(body);
        }

        Requests.Add(text + Encoding.UTF8.GetString(body));
        if (_reply != null)
        {
            stream.Write(Encoding.ASCII.GetBytes(_reply));
            stream.Socket.Shutdown(SocketShutdown.Send);
        }
    }
}
