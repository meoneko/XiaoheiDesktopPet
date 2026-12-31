using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class HostBridgeProgressTests : IDisposable
{
    private const string Ready = """{"version":1,"type":"desk_ready","payload":{}}""";
    private const string Load = """{"version":1,"type":"load_progress","payload":{"section":"knitting"}}""";

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly List<string> _sent = new();
    private ProgressStore _progress = null!;
    private ActivityProgress _activities = null!;
    private HostBridge _bridge = null!;

    public HostBridgeProgressTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        Start();
    }

    public void Dispose()
    {
        Stop();
        _settings.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_loaded_section_is_saved_on_its_revision_and_survives_a_restart()
    {
        _bridge.Receive(Load);
        Assert.Equal("""{"section":"knitting","revision":0,"data":{}}""", Last("progress_section"));

        _bridge.Receive(Save(0, 120.5, 0));
        Assert.Equal(
            """{"section":"knitting","revision":1,"data":{"hatSeconds":120.5,"scarfSeconds":0},"saved":true}""",
            Last("save_result"));

        Stop();
        Start();
        _bridge.Receive(Load);

        Assert.Equal(
            """{"section":"knitting","revision":1,"data":{"hatSeconds":120.5,"scarfSeconds":0}}""",
            Last("progress_section"));
    }

    [Theory]
    [InlineData("""{"section":"knitting","revision":0,"data":{"hatSeconds":9,"scarfSeconds":0}}""")]
    [InlineData("""{"section":"knitting","revision":1,"data":{"hatSeconds":9}}""")]
    [InlineData("""{"section":"knitting","revision":1,"data":{"hatSeconds":"9","scarfSeconds":0}}""")]
    [InlineData("""{"section":"knitting","revision":1,"data":{"hatSeconds":5401,"scarfSeconds":0}}""")]
    [InlineData("""{"section":"knitting","revision":1,"data":{"hatSeconds":-1,"scarfSeconds":0}}""")]
    public void A_stale_or_misshapen_save_is_refused_with_the_current_section(string payload)
    {
        _bridge.Receive(Save(0, 100, 0));

        _bridge.Receive($$$"""{"version":1,"type":"save_progress","payload":{{{payload}}}}""");

        Assert.Equal(
            """{"section":"knitting","revision":1,"data":{"hatSeconds":100,"scarfSeconds":0},"saved":false}""",
            Last("save_result"));
    }

    [Fact]
    public void An_oversized_save_is_refused()
    {
        string padding = new('x', 70_000);

        _bridge.Receive($$$"""
            {"version":1,"type":"save_progress","payload":{"section":"knitting","revision":0,
            "data":{"hatSeconds":1,"scarfSeconds":0,"padding":"{{{padding}}}"} } }
            """);

        Assert.Equal("""{"section":"knitting","revision":0,"data":{},"saved":false}""", Last("save_result"));
    }

    [Theory]
    [InlineData("load_progress", """{"section":"typing"}""")]
    [InlineData("save_progress", """{"section":"typing","revision":0,"data":{}}""")]
    [InlineData("save_progress", """{"section":"knitting","revision":"0","data":{}}""")]
    [InlineData("save_progress", """{"section":"knitting","revision":0,"data":[]}""")]
    public void A_section_the_page_does_not_own_and_a_message_it_cannot_read_are_refused(string type, string payload)
    {
        _bridge.Receive($$$"""{"version":1,"type":"{{{type}}}","payload":{{{payload}}}}""");

        Assert.Equal($$$"""{"reason":"malformed","type":"{{{type}}}"}""", Last("bridge_error"));
    }

    [Fact]
    public void Enough_knitting_earns_the_hat_which_the_cat_then_wears_and_a_clear_takes_it_back()
    {
        _settings.Update(settings => settings with
        {
            Outfits = settings.Outfits.With("xiaohei", new Outfit(Head: "santa-hat", Neck: "christmas-scarf"))
        });
        var typing = new TypingProgress(_progress, new FakeTimeProvider());
        typing.CountKey();
        var earned = new List<string>();
        _activities.UnlocksChanged += items => earned.AddRange(items.Select(item => item.Id));

        _bridge.Receive(Save(0, 5400, 5399));

        Assert.Equal(new[] { "santa-hat" }, earned);
        Assert.Equal("""{"head":"santa-hat"}""", Outfit());

        _sent.Clear();
        _activities.Clear();

        Assert.Contains(_sent, message => message.Contains("""{"section":"knitting","revision":2,"data":{}}"""));
        Assert.Null(Outfit());
        Assert.Equal(1, typing.Total);
    }

    [Theory]
    [InlineData("""{"hatSeconds":"5400"}""")]
    [InlineData("""{"hatSeconds":999999}""")]
    [InlineData("""{"hatSeconds":true}""")]
    public void A_hand_edited_progress_file_earns_nothing_it_should_not(string section)
    {
        Stop();
        File.WriteAllText(_dataRoot.File("progress.json"), $$$"""{"schemaVersion":1,"knitting":{{{section}}}}""");
        Start();
        _settings.Update(settings => settings with
        {
            Outfits = settings.Outfits.With("xiaohei", new Outfit(Head: "santa-hat"))
        });

        _bridge.Receive(Ready);

        Assert.Null(Outfit());
    }

    [Fact]
    public void The_knitting_setting_is_stored_and_reaches_the_page_at_once()
    {
        _bridge.Receive(Ready);
        Assert.Null(JsonNode.Parse(_sent.Last())!["payload"]!["knitting"]);

        _settings.Update(settings => settings with { Knitting = true });

        Assert.True((bool)JsonNode.Parse(_sent.Last())!["payload"]!["knitting"]!);
        Assert.True(_settings.TrySaveNow());
        using var reopened = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        Assert.True(reopened.Current.Knitting);
    }

    private static string Save(long revision, double hat, double scarf)
    {
        var payload = new JsonObject
        {
            ["section"] = "knitting",
            ["revision"] = revision,
            ["data"] = new JsonObject { ["hatSeconds"] = hat, ["scarfSeconds"] = scarf }
        };
        return new JsonObject { ["version"] = 1, ["type"] = "save_progress", ["payload"] = payload }.ToJsonString();
    }

    private void Start()
    {
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _activities = new ActivityProgress(_progress);
        _bridge = new HostBridge(_settings, () => PetSkin.BuiltInSkins[0], _sent.Add, _activities);
    }

    private void Stop()
    {
        _bridge.Dispose();
        _progress.Dispose();
    }

    private string Last(string type) => _sent
        .Select(message => JsonNode.Parse(message)!)
        .Last(message => (string?)message["type"] == type)["payload"]!
        .ToJsonString();

    private string? Outfit() => JsonNode.Parse(_sent.Last(message => message.Contains("settings_sync")))!
        ["payload"]!["outfit"]?.ToJsonString();
}
