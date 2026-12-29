using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class HostBridgeTests : IDisposable
{
    private const string Ready = """{"version":1,"type":"desk_ready","payload":{}}""";

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly List<string> _sent = new();
    private readonly HostBridge _bridge;

    public HostBridgeTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _bridge = new HostBridge(_settings, _sent.Add);
    }

    public void Dispose()
    {
        _bridge.Dispose();
        _settings.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_ready_page_is_told_the_desk_cat_which_is_then_kept()
    {
        _bridge.Receive(Ready);
        _settings.Update(settings => settings with { SkinId = "calico" });

        AssertSent(SettingsSync("calico"));
        Assert.Equal("calico", _settings.Current.DeskCat);
    }

    [Fact]
    public void A_new_choice_reaches_the_page_and_other_settings_do_not()
    {
        _bridge.Receive(Ready);
        _sent.Clear();

        _settings.Update(settings => settings with { MiniCount = 4 });
        _settings.Update(settings => settings with { DeskCat = DeskCats.Xiaohei });

        AssertSent(SettingsSync("xiaohei"));
    }

    [Fact]
    public void A_closed_bridge_sends_nothing_more()
    {
        _bridge.Dispose();

        _settings.Update(settings => settings with { DeskCat = DeskCats.Xiaohei });

        Assert.Empty(_sent);
    }

    [Theory]
    [InlineData("""{"version":1,"type":"fly","payload":{}}""", "unknown_type", "fly")]
    [InlineData("""{"version":2,"type":"desk_ready","payload":{}}""", "unknown_version", "desk_ready")]
    [InlineData("""{"type":"desk_ready"}""", "unknown_version", "desk_ready")]
    [InlineData("""{"version":"1","type":"desk_ready"}""", "unknown_version", "desk_ready")]
    [InlineData("""{"version":1.5,"type":"desk_ready"}""", "unknown_version", "desk_ready")]
    [InlineData("""{"version":1}""", "malformed", "")]
    [InlineData("""{"version":1,"type":7}""", "malformed", "")]
    [InlineData("""{"version":1,"type":"\ud800"}""", "malformed", "")]
    [InlineData("\"desk_ready\"", "malformed", "")]
    [InlineData("[]", "malformed", "")]
    [InlineData("null", "malformed", "")]
    [InlineData("not json", "malformed", "")]
    [InlineData("", "malformed", "")]
    public void A_message_that_is_not_understood_is_answered_with_bridge_error_and_breaks_nothing(
        string message, string reason, string type)
    {
        _bridge.Receive(message);

        Assert.Null(_settings.Current.DeskCat);
        AssertSent(Error(reason, type));
        _sent.Clear();

        _bridge.Receive(Ready);

        AssertSent(SettingsSync("calico"));
    }

    [Theory]
    [InlineData("""{"version":1,"type":"bridge_error","payload":{"reason":"unknown_type","type":"settings_sync"}}""")]
    [InlineData("""{"version":9,"type":"bridge_error"}""")]
    public void A_bridge_error_is_never_answered_so_two_sides_cannot_loop(string message)
    {
        _bridge.Receive(message);

        Assert.Empty(_sent);
    }

    private static string SettingsSync(string cat)
        => $$$"""{"version":1,"type":"settings_sync","payload":{"cat":"{{{cat}}}"}}""";

    private static string Error(string reason, string type)
        => $$$"""{"version":1,"type":"bridge_error","payload":{"reason":"{{{reason}}}","type":"{{{type}}}"}}""";

    private void AssertSent(string expected)
    {
        string sent = Assert.Single(_sent);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(sent)), sent);
    }
}
