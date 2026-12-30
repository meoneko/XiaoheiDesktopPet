using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace XiaoheiDesktopPet.Tests;

// Requests are written byte by byte, so that a test controls every header a caller could forge.
internal static class CompanionWire
{
    private const int TimeoutMilliseconds = 10_000;

    public static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    public static IPEndPoint[] ListenersOn(int port)
        => IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(end => end.Port == port).ToArray();

    public static string Event(
        string sessionId = "s1", string eventName = "coding", string project = "demo", string source = "manual")
        => $"{{\"source\":\"{source}\",\"sessionId\":\"{sessionId}\",\"event\":\"{eventName}\",\"project\":\"{project}\"}}";

    public static string Head(
        int port,
        string? token,
        int? length,
        string method = "POST",
        string path = "/events",
        string? host = null,
        string? contentType = "application/json",
        params string[] extra)
    {
        var lines = new List<string> { $"{method} {path} HTTP/1.1", $"Host: {host ?? $"127.0.0.1:{port}"}" };
        if (token != null)
        {
            lines.Add($"Authorization: Bearer {token}");
        }

        if (contentType != null)
        {
            lines.Add($"Content-Type: {contentType}");
        }

        if (length != null)
        {
            lines.Add($"Content-Length: {length}");
        }

        lines.AddRange(extra);
        return string.Join("\r\n", lines) + "\r\n\r\n";
    }

    public static TcpClient Connect(int port)
    {
        var client = new TcpClient();
        client.Connect(IPAddress.Loopback, port);
        client.ReceiveTimeout = TimeoutMilliseconds;
        client.SendTimeout = TimeoutMilliseconds;
        return client;
    }

    public static void Write(TcpClient client, string text) => Write(client, Encoding.UTF8.GetBytes(text));

    public static void Write(TcpClient client, byte[] bytes) => client.GetStream().Write(bytes, 0, bytes.Length);

    // Up to the blank line that ends a reply head; empty when the server just drops the connection.
    public static string ReadHead(TcpClient client)
    {
        var reply = new StringBuilder();
        try
        {
            int next;
            while (!reply.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)
                && (next = client.GetStream().ReadByte()) >= 0)
            {
                reply.Append((char)next);
            }
        }
        catch (IOException)
        {
        }

        return reply.ToString();
    }

    public static int Status(string reply) => reply.Length == 0 ? 0 : int.Parse(reply.Split(' ')[1]);

    public static string Exchange(int port, string head, byte[]? body = null)
    {
        using TcpClient client = Connect(port);
        Write(client, head);
        if (body != null)
        {
            Write(client, body);
        }

        var reply = new MemoryStream();
        try
        {
            client.GetStream().CopyTo(reply);
        }
        catch (IOException)
        {
        }

        return Encoding.UTF8.GetString(reply.ToArray());
    }

    public static int Send(int port, string token, string json)
    {
        byte[] body = Encoding.UTF8.GetBytes(json);
        return Status(Exchange(port, Head(port, token, body.Length), body));
    }

    // Returns once the server has started to read the body that never comes.
    public static TcpClient StartStuckBody(int port, string token)
    {
        TcpClient client = Connect(port);
        Write(client, Head(port, token, 1000, extra: "Expect: 100-continue"));
        string go = ReadHead(client);
        if (Status(go) != 100)
        {
            throw new InvalidOperationException($"Expected 100 Continue, got: {go}");
        }

        Write(client, "{");
        return client;
    }
}
