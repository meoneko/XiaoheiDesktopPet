using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class HostBridgeCafeTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly ProgressStore _progress;
    private readonly ActivityProgress _activities;
    private readonly HostBridge _bridge;
    private readonly List<string> _sent = new();

    public HostBridgeCafeTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _activities = new ActivityProgress(_progress);
        _bridge = new HostBridge(_settings, () => PetSkin.BuiltInSkins[0], _sent.Add, _activities);
    }

    public void Dispose()
    {
        _bridge.Dispose();
        _progress.Dispose();
        _settings.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_load_tells_the_level_of_the_effects_and_no_casts()
    {
        _settings.Update(current => current with { EffectsSound = new SoundLevel(40) });
        _sent.Clear();

        _bridge.Receive("""{"version":1,"type":"load_progress","payload":{"section":"cafe"}}""");

        Assert.Equal("""{"effects":0.4}""", Last("sound_changed"));
        Assert.DoesNotContain(_sent, message => message.Contains("casts_changed"));
    }

    [Fact]
    public void A_saved_cafe_is_kept_until_the_activities_are_cleared()
    {
        _bridge.Receive(Save(0, Section()));
        Assert.Contains("\"saved\":true", Last("save_result"));
        Assert.Equal(Section().ToJsonString(), _progress.Read("cafe").Data.ToJsonString());
        _sent.Clear();

        _activities.Clear();

        Assert.Equal("{}", _progress.Read("cafe").Data.ToJsonString());
        Assert.Contains(_sent, message => message.Contains("\"section\":\"cafe\",\"revision\":2,\"data\":{}"));
    }

    [Theory]
    [InlineData("date", "\"31/12/2026\"")]
    [InlineData("today", "-1")]
    [InlineData("total", "1.5")]
    [InlineData("drinks", "{\"whisky\":1}")]
    [InlineData("drinks", "{\"paw_latte\":\"1\"}")]
    [InlineData("log", "[{\"drinkId\":\"paw_latte\",\"time\":\"10:00\",\"note\":\"x\"}]")]
    [InlineData("log", "[{\"drinkId\":\"paw_latte\",\"time\":\"99:00\"}]")]
    [InlineData("tray", "[null,null]")]
    [InlineData("tray", "[null,null,\"whisky\"]")]
    [InlineData("choice", "\"whisky\"")]
    [InlineData("ambient", "\"radio\"")]
    [InlineData("extra", "1")]
    public void A_misshapen_save_is_refused(string property, string value)
    {
        JsonObject data = Section();
        data[property] = JsonNode.Parse(value);

        _bridge.Receive(Save(0, data));

        Assert.Equal("""{"section":"cafe","revision":0,"data":{},"saved":false}""", Last("save_result"));
    }

    [Theory]
    [InlineData(24, true)]
    [InlineData(25, false)]
    public void The_log_of_the_day_is_bounded(int cups, bool isSaved)
    {
        JsonObject data = Section();
        data["log"] = new JsonArray(Enumerable.Range(0, cups)
            .Select(_ => (JsonNode)new JsonObject { ["drinkId"] = "paw_latte", ["time"] = "10:00" })
            .ToArray());

        _bridge.Receive(Save(0, data));

        Assert.Contains($"\"saved\":{(isSaved ? "true" : "false")}", Last("save_result"));
    }

    private static JsonObject Section() => (JsonObject)JsonNode.Parse("""
        {"date":"2026-12-31","today":1,"total":5,"drinks":{"paw_latte":5},
        "log":[{"drinkId":"paw_latte","time":"10:32"}],"tray":["paw_latte",null,null],
        "choice":"auto","ambient":"rain"}
        """)!;

    private static string Save(long revision, JsonObject data)
    {
        var payload = new JsonObject
        {
            ["section"] = "cafe",
            ["revision"] = revision,
            ["data"] = data.DeepClone()
        };
        return new JsonObject { ["version"] = 1, ["type"] = "save_progress", ["payload"] = payload }.ToJsonString();
    }

    private string Last(string type) => _sent
        .Select(message => JsonNode.Parse(message)!)
        .Last(message => (string?)message["type"] == type)["payload"]!
        .ToJsonString();
}
