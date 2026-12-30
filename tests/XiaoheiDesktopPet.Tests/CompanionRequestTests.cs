using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class CompanionRequestTests : IDisposable
{
    private const int Limit = CompanionServer.MaxBodyBytes;

    private readonly CompanionHubRig _rig = CompanionHubRig.Started();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void It_accepts_an_event_that_carries_the_token()
    {
        Assert.Equal(CompanionServerStatus.Running, _rig.Hub.Status);

        Assert.Equal(204, _rig.Send(CompanionWire.Event()));

        Assert.Single(_rig.Sessions);
    }

    [Fact]
    public async Task It_accepts_what_an_ordinary_http_client_sends()
    {
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{_rig.Port}/events")
        {
            Content = new StringContent(CompanionWire.Event(), Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Authorization", $"Bearer {_rig.Token}");

        using HttpResponseMessage response = await client.SendAsync(request);
        _rig.RunUiQueue();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Single(_rig.Sessions);
    }

    [Theory]
    [InlineData("evil.example:{0}")]
    [InlineData("evil.example")]
    [InlineData("localhost:{0}")]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.1:1")]
    [InlineData("127.0.0.1.evil.example:{0}")]
    public void A_foreign_host_is_refused(string host)
    {
        string head = CompanionWire.Head(_rig.Port, _rig.Token, 0, host: string.Format(host, _rig.Port));

        AssertRefused(403, CompanionWire.Exchange(_rig.Port, head));
    }

    [Theory]
    [InlineData("Origin: http://evil.example")]
    [InlineData("Origin: null")]
    [InlineData("Origin: http://127.0.0.1")]
    [InlineData("Origin:")]
    public void Any_origin_header_is_refused(string origin)
    {
        string body = CompanionWire.Event();
        string head = CompanionWire.Head(_rig.Port, _rig.Token, body.Length, extra: origin);

        AssertRefused(403, CompanionWire.Exchange(_rig.Port, head, Encoding.UTF8.GetBytes(body)));
    }

    [Fact]
    public void A_missing_and_a_wrong_token_get_the_same_short_reply()
    {
        string token = _rig.Token;
        string[] wrong = { new string('0', token.Length), token[..^1], token + "0", token.ToLowerInvariant(), "" };
        string missing = CompanionWire.Exchange(_rig.Port, CompanionWire.Head(_rig.Port, null, 0));

        AssertRefused(401, missing);
        foreach (string candidate in wrong)
        {
            string reply = CompanionWire.Exchange(_rig.Port, CompanionWire.Head(_rig.Port, candidate, 0));
            Assert.Equal(WithoutDate(missing), WithoutDate(reply));
        }
    }

    [Fact]
    public void The_token_is_not_taken_from_the_address()
    {
        string head = CompanionWire.Head(_rig.Port, null, 0, path: $"/events?token={_rig.Token}");

        AssertRefused(401, CompanionWire.Exchange(_rig.Port, head));
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("multipart/form-data; boundary=x")]
    [InlineData("text/plain, application/json")]
    [InlineData(null)]
    public void A_content_type_other_than_json_is_refused(string? contentType)
    {
        string body = CompanionWire.Event();
        string head = CompanionWire.Head(_rig.Port, _rig.Token, body.Length, contentType: contentType);

        AssertRefused(415, CompanionWire.Exchange(_rig.Port, head, Encoding.UTF8.GetBytes(body)));
    }

    [Fact]
    public void A_json_content_type_may_name_its_charset()
    {
        string body = CompanionWire.Event();
        string head = CompanionWire.Head(
            _rig.Port, _rig.Token, body.Length, contentType: "Application/JSON; charset=utf-8");

        Assert.Equal(204, CompanionWire.Status(CompanionWire.Exchange(_rig.Port, head, Encoding.UTF8.GetBytes(body))));
    }

    [Fact]
    public void A_body_announced_over_64_KB_is_refused_before_it_is_sent()
    {
        string head = CompanionWire.Head(_rig.Port, _rig.Token, Limit + 1);

        AssertRefused(413, CompanionWire.Exchange(_rig.Port, head));
    }

    [Theory]
    [InlineData(Limit, 204)]
    [InlineData(Limit + 1, 413)]
    public void A_body_without_a_length_is_cut_off_at_64_KB(int size, int expected)
    {
        byte[] body = Encoding.UTF8.GetBytes(CompanionWire.Event().PadRight(size));
        byte[] chunked = Encoding.ASCII.GetBytes($"{body.Length:x}\r\n")
            .Concat(body).Concat(Encoding.ASCII.GetBytes("\r\n0\r\n\r\n")).ToArray();
        string head = CompanionWire.Head(_rig.Port, _rig.Token, null, extra: "Transfer-Encoding: chunked");

        int status = CompanionWire.Status(CompanionWire.Exchange(_rig.Port, head, chunked));
        _rig.RunUiQueue();

        Assert.Equal(expected, status);
        Assert.Equal(expected == 204 ? 1 : 0, _rig.Sessions.Count);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/events/")]
    [InlineData("/events/more")]
    [InlineData("/mcp/")]
    public void Every_route_checks_the_caller_before_saying_whether_it_exists(string path)
    {
        string token = _rig.Token;

        AssertRefused(401, CompanionWire.Exchange(_rig.Port, CompanionWire.Head(_rig.Port, null, 0, path: path)));
        AssertRefused(
            403,
            CompanionWire.Exchange(_rig.Port, CompanionWire.Head(_rig.Port, token, 0, path: path, host: "evil.example")));
        AssertRefused(404, CompanionWire.Exchange(_rig.Port, CompanionWire.Head(_rig.Port, token, 0, path: path)));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    [InlineData("OPTIONS")]
    public void Another_method_is_refused(string method)
    {
        string head = CompanionWire.Head(_rig.Port, _rig.Token, 0, method: method);

        AssertRefused(405, CompanionWire.Exchange(_rig.Port, head));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("\"text\"")]
    [InlineData("{\"source\":\"manual\",\"event\":\"coding\"}")]
    [InlineData("{\"source\":\"manual\",\"sessionId\":7,\"event\":\"coding\"}")]
    [InlineData("{\"source\":\"manual\",\"sessionId\":\"\\u200B\",\"event\":\"coding\"}")]
    [InlineData("{\"source\":\"manual\",\"sessionId\":\"\\uD800\",\"event\":\"coding\"}")]
    [InlineData("{\"source\":\"manual\",\"sessionId\":\"s\",\"event\":\"coding\",\"project\":5}")]
    public void A_body_that_is_not_an_event_is_refused(string json)
    {
        int status = _rig.Send(json);

        Assert.Equal(400, status);
        Assert.Empty(_rig.Sessions);
    }

    [Fact]
    public void Bytes_that_are_not_utf8_and_deeply_nested_json_are_refused()
    {
        byte[] invalid = Encoding.UTF8.GetBytes(CompanionWire.Event(sessionId: "?"));
        invalid[Array.IndexOf(invalid, (byte)'?')] = 0xFF;
        byte[] nested = Encoding.UTF8.GetBytes(new string('[', 5000) + new string(']', 5000));

        foreach (byte[] body in new[] { invalid, nested })
        {
            string head = CompanionWire.Head(_rig.Port, _rig.Token, body.Length);
            AssertRefused(400, CompanionWire.Exchange(_rig.Port, head, body));
        }
    }

    [Fact]
    public void No_reply_repeats_what_the_caller_sent_or_the_token()
    {
        const string Marker = "echo-marker-731";
        string token = _rig.Token;
        byte[] body = Encoding.UTF8.GetBytes($"{{\"source\":\"{Marker}");
        string[] heads =
        {
            CompanionWire.Head(_rig.Port, token, body.Length),
            CompanionWire.Head(_rig.Port, Marker, body.Length),
            CompanionWire.Head(_rig.Port, token, body.Length, path: $"/{Marker}"),
            CompanionWire.Head(_rig.Port, token, body.Length, method: Marker),
            CompanionWire.Head(_rig.Port, token, body.Length, host: Marker),
            CompanionWire.Head(_rig.Port, token, body.Length, contentType: Marker),
            CompanionWire.Head(_rig.Port, token, body.Length, extra: $"Origin: {Marker}"),
            $"{Marker}\r\n\r\n"
        };

        foreach (string head in heads)
        {
            string reply = CompanionWire.Exchange(_rig.Port, head, body);
            Assert.DoesNotContain(Marker, reply);
            Assert.DoesNotContain(token, reply);
        }

        Assert.Equal(204, _rig.Send(CompanionWire.Event()));
    }

    [Fact]
    public void It_listens_on_the_loopback_address_and_nowhere_else()
    {
        Assert.Equal(new IPEndPoint(IPAddress.Loopback, _rig.Port), Assert.Single(CompanionWire.ListenersOn(_rig.Port)));
    }

    [Fact]
    public async Task A_connection_through_a_network_address_of_this_machine_fails()
    {
        IPAddress[] addresses = NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up)
            .SelectMany(card => card.GetIPProperties().UnicastAddresses)
            .Select(unicast => unicast.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
            .ToArray();

        // Without one this would pass having tried nothing.
        Assert.NotEmpty(addresses);
        bool[] connected = await Task.WhenAll(addresses.Select(Connects));

        Assert.DoesNotContain(true, connected);
    }

    private async Task<bool> Connects(IPAddress address)
    {
        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(address, _rig.Port).WaitAsync(TimeSpan.FromSeconds(2));
            return true;
        }
        catch (Exception exception) when (exception is SocketException or TimeoutException)
        {
            return false;
        }
    }

    private void AssertRefused(int expected, string reply)
    {
        _rig.RunUiQueue();
        Assert.Equal(expected, CompanionWire.Status(reply));
        Assert.DoesNotContain(_rig.Token, reply);
        Assert.Empty(_rig.Sessions);
    }

    private static string WithoutDate(string reply) => Regex.Replace(reply, "Date: [^\r]*", "Date:");
}
