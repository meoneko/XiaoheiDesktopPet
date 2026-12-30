using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class CompanionLifetimeTests : IDisposable
{
    private static readonly TimeSpan NoDeadlineInSight = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PromptEnough = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan DroppedInTime = TimeSpan.FromSeconds(5);

    private readonly CompanionHubRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void Until_it_is_enabled_there_is_no_server_token_or_beacon()
    {
        _rig.Hub.Apply(isEnabled: false, CompanionWire.FreePort());

        Assert.Equal(CompanionServerStatus.Off, _rig.Hub.Status);
        Assert.Empty(Directory.GetFiles(_rig.DataRoot.Path));
        Assert.Null(CompanionBeacon.ReadPort(_rig.DataRoot.Path));
    }

    [Fact]
    public void Turning_it_off_frees_the_port_and_forgets_the_sessions()
    {
        _rig.Start();
        _rig.Send(CompanionWire.Event());

        _rig.Hub.Apply(isEnabled: false, _rig.Port);

        Assert.Equal(CompanionServerStatus.Off, _rig.Hub.Status);
        Assert.Empty(_rig.Sessions);
        Assert.Empty(CompanionWire.ListenersOn(_rig.Port));
        var other = new TcpListener(IPAddress.Loopback, _rig.Port);
        other.Start();
        other.Stop();
    }

    [Fact]
    public void Disposing_it_frees_the_port_and_it_stays_down()
    {
        _rig.Start();

        _rig.Hub.Dispose();
        _rig.Hub.Apply(isEnabled: true, _rig.Port);

        Assert.Empty(CompanionWire.ListenersOn(_rig.Port));
    }

    [Fact]
    public void A_new_port_moves_the_server_and_keeps_the_sessions_and_the_token()
    {
        _rig.Start();
        _rig.Send(CompanionWire.Event());
        int first = _rig.Port;
        string token = _rig.Token;

        _rig.Start();

        Assert.Empty(CompanionWire.ListenersOn(first));
        Assert.Equal(token, _rig.Token);
        Assert.Single(_rig.Sessions);
        Assert.Equal(204, _rig.Send(CompanionWire.Event("s2")));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void A_port_another_socket_listens_on_leaves_it_off_until_a_free_one_is_chosen(string address)
    {
        int busy = CompanionWire.FreePort();
        var other = new TcpListener(IPAddress.Parse(address), busy);
        other.Start();
        try
        {
            _rig.Hub.Apply(isEnabled: true, busy);

            Assert.Equal(CompanionServerStatus.PortBusy, _rig.Hub.Status);
            Assert.Null(CompanionBeacon.ReadPort(_rig.DataRoot.Path));
            Assert.Single(CompanionWire.ListenersOn(busy));
            _rig.Start();
            Assert.Equal(CompanionServerStatus.Running, _rig.Hub.Status);
        }
        finally
        {
            other.Stop();
        }
    }

    // Windows would let these share the port with us, each answering its own addresses.
    [Theory]
    [InlineData("http://127.0.0.1:{0}/")]
    [InlineData("http://127.0.0.1:{0}/other/")]
    [InlineData("http://localhost:{0}/")]
    public void A_port_another_http_sys_program_uses_is_busy(string prefix)
    {
        int busy = CompanionWire.FreePort();
        using var other = new HttpListener();
        other.Prefixes.Add(string.Format(prefix, busy));
        other.Start();

        _rig.Hub.Apply(isEnabled: true, busy);

        Assert.Equal(CompanionServerStatus.PortBusy, _rig.Hub.Status);
    }

    [Fact]
    public void A_busy_port_is_tried_again_when_it_is_applied_again()
    {
        int port = CompanionWire.FreePort();
        var other = new TcpListener(IPAddress.Loopback, port);
        other.Start();
        _rig.Hub.Apply(isEnabled: true, port);
        other.Stop();

        _rig.Hub.Apply(isEnabled: true, port);

        Assert.Equal(CompanionServerStatus.Running, _rig.Hub.Status);
    }

    [Fact]
    public void The_beacon_names_the_port_only_while_the_server_listens()
    {
        _rig.Start();
        Assert.Equal(_rig.Port, CompanionBeacon.ReadPort(_rig.DataRoot.Path));
        Assert.Equal(_rig.Port, CompanionBeacon.ReadPort(_rig.DataRoot.Path + Path.DirectorySeparatorChar));

        _rig.Hub.Apply(isEnabled: false, _rig.Port);

        Assert.Null(CompanionBeacon.ReadPort(_rig.DataRoot.Path));
    }

    [Fact]
    public void Each_install_gets_its_own_random_token_and_keeps_it()
    {
        using var other = new TemporaryDirectory();

        string? first = CompanionToken.LoadOrCreate(_rig.DataRoot.Path);

        Assert.Matches("^[0-9A-F]{64}$", first);
        Assert.Equal(first, CompanionToken.LoadOrCreate(_rig.DataRoot.Path));
        Assert.Equal(first, CompanionToken.TryRead(_rig.DataRoot.Path));
        Assert.NotEqual(first, CompanionToken.LoadOrCreate(other.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0123456789ABCDEF")]
    [InlineData("zz23456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("\0\0\0\0")]
    public void An_empty_or_damaged_token_file_is_replaced(string content)
    {
        string file = _rig.DataRoot.File(CompanionToken.FileName);
        File.WriteAllText(file, content);
        Assert.Null(CompanionToken.TryRead(_rig.DataRoot.Path));

        _rig.Start();

        Assert.Equal(CompanionServerStatus.Running, _rig.Hub.Status);
        Assert.Matches("^[0-9A-F]{64}$", File.ReadAllText(file));
        Assert.Single(Directory.GetFiles(_rig.DataRoot.Path));
    }

    [Fact]
    public void A_token_file_that_cannot_be_read_is_left_alone_and_the_server_stays_off()
    {
        string token = CompanionToken.LoadOrCreate(_rig.DataRoot.Path)!;
        string file = _rig.DataRoot.File(CompanionToken.FileName);
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _rig.Start();
            Assert.Equal(CompanionServerStatus.TokenUnavailable, _rig.Hub.Status);
            Assert.Empty(CompanionWire.ListenersOn(_rig.Port));
        }

        Assert.Equal(token, File.ReadAllText(file));
    }

    [Fact]
    public void A_data_folder_that_cannot_be_written_leaves_the_server_off()
    {
        string blocked = _rig.DataRoot.File("a-file");
        File.WriteAllText(blocked, string.Empty);
        using var hub = new CompanionHub(blocked, _rig.UiQueue.Enqueue, () => 0);
        int port = CompanionWire.FreePort();

        hub.Apply(isEnabled: true, port);

        Assert.Equal(CompanionServerStatus.TokenUnavailable, hub.Status);
        Assert.Empty(CompanionWire.ListenersOn(port));
    }

    [Fact]
    public void Exit_does_not_wait_for_a_client_that_never_finishes_its_body()
    {
        using CompanionServer server = StartServer(NoDeadlineInSight, out int port, out string token);
        using TcpClient stuck = CompanionWire.StartStuckBody(port, token);
        var clock = Stopwatch.StartNew();

        server.Dispose();

        Assert.True(clock.Elapsed < PromptEnough, $"Stopping took {clock.Elapsed}.");
        Assert.Empty(CompanionWire.ListenersOn(port));
    }

    [Fact]
    public void Exit_does_not_wait_for_a_client_that_never_finishes_its_headers()
    {
        using CompanionServer server = StartServer(NoDeadlineInSight, out int port, out string token);
        using TcpClient headers = CompanionWire.Connect(port);
        CompanionWire.Write(headers, "POST /events HTTP/1.1\r\nHost: ");
        using TcpClient idle = CompanionWire.Connect(port);
        // A whole exchange afterwards, so that Windows has taken in both connections by now.
        Assert.Equal(204, CompanionWire.Send(port, token, CompanionWire.Event()));
        var clock = Stopwatch.StartNew();

        server.Dispose();

        Assert.True(clock.Elapsed < PromptEnough, $"Stopping took {clock.Elapsed}.");
        Assert.Empty(CompanionWire.ListenersOn(port));
    }

    [Fact]
    public void A_body_that_never_finishes_is_dropped_and_others_are_served_meanwhile()
    {
        using CompanionServer server = StartServer(TimeSpan.FromMilliseconds(500), out int port, out string token);
        using TcpClient stuck = CompanionWire.StartStuckBody(port, token);

        var clock = Stopwatch.StartNew();

        Assert.Equal(204, CompanionWire.Send(port, token, CompanionWire.Event()));
        Assert.Equal(string.Empty, CompanionWire.ReadHead(stuck));
        // Well before the client's own receive timeout, which also ends the read with nothing.
        Assert.True(clock.Elapsed < DroppedInTime, $"Still connected after {clock.Elapsed}.");
    }

    [Fact]
    public void Only_so_many_bodies_are_read_at_once()
    {
        using CompanionServer server = StartServer(NoDeadlineInSight, out int port, out string token);
        var stuck = new List<TcpClient>();
        try
        {
            for (int index = 0; index < CompanionServer.MaxBodiesAtOnce; index++)
            {
                stuck.Add(CompanionWire.StartStuckBody(port, token));
            }

            Assert.Equal(503, CompanionWire.Send(port, token, CompanionWire.Event()));
        }
        finally
        {
            stuck.ForEach(client => client.Dispose());
        }
    }

    [Fact]
    public void A_body_that_arrives_byte_by_byte_in_time_is_accepted()
    {
        using CompanionServer server = StartServer(NoDeadlineInSight, out int port, out string token);
        byte[] body = System.Text.Encoding.UTF8.GetBytes(CompanionWire.Event());
        using TcpClient client = CompanionWire.Connect(port);
        CompanionWire.Write(client, CompanionWire.Head(port, token, body.Length));

        foreach (byte next in body)
        {
            CompanionWire.Write(client, new[] { next });
        }

        Assert.Equal(204, CompanionWire.Status(CompanionWire.ReadHead(client)));
    }

    private CompanionServer StartServer(TimeSpan bodyDeadline, out int port, out string token)
    {
        token = CompanionToken.LoadOrCreate(_rig.DataRoot.Path)!;
        CompanionServer? server = null;
        port = 0;
        for (int attempt = 0; (attempt < 5) && (server == null); attempt++)
        {
            port = CompanionWire.FreePort();
            CompanionServer.Start(
                port, token, _ => { }, _ => Task.FromResult(CompanionCueOutcome.Shown), bodyDeadline, out server);
        }

        Assert.NotNull(server);
        return server;
    }
}
