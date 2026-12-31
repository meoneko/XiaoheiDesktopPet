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

public sealed class HostBridgeFishingTests : IDisposable
{
    private const string Load = """{"version":1,"type":"load_progress","payload":{"section":"fishing"}}""";

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly ProgressStore _progress;
    private readonly TypingProgress _typing;
    private readonly ActivityProgress _activities;
    private readonly HostBridge _bridge;
    private readonly List<string> _sent = new();

    public HostBridgeFishingTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _typing = new TypingProgress(_progress, new FakeTimeProvider());
        _activities = new ActivityProgress(_progress, _typing);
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
    public void A_load_tells_the_casts_earned_and_so_does_every_new_one()
    {
        _bridge.Receive(Load);
        Assert.Equal("""{"earned":5}""", Last("casts_changed"));

        _sent.Clear();
        foreach (int _ in Enumerable.Range(0, 500))
        {
            _typing.CountCastInput();
        }

        Assert.Equal("""{"earned":6}""", Last("casts_changed"));
        Assert.Single(_sent);
    }

    [Fact]
    public void A_load_tells_the_level_of_the_effects_and_so_does_every_change()
    {
        _bridge.Receive(Load);
        Assert.Equal("""{"effects":1}""", Last("sound_changed"));

        _settings.Update(current => current with { EffectsSound = new SoundLevel(40) });
        Assert.Equal("""{"effects":0.4}""", Last("sound_changed"));

        _settings.Update(current => current with { EffectsSound = new SoundLevel(40, Muted: true) });
        Assert.Equal("""{"effects":0}""", Last("sound_changed"));
    }

    [Fact]
    public void Clearing_gives_back_the_starting_casts_and_no_spent_one()
    {
        foreach (int _ in Enumerable.Range(0, 1000))
        {
            _typing.CountKey();
        }

        _bridge.Receive(Save(0, Section()));
        _sent.Clear();

        _activities.Clear();

        Assert.Equal("""{"earned":5}""", Last("casts_changed"));
        Assert.Equal("""{"section":"fishing","revision":2,"data":{}}""", _sent
            .Select(message => JsonNode.Parse(message)!)
            .Single(message => (string?)message["payload"]!["section"] == "fishing")["payload"]!.ToJsonString());
        Assert.Equal(1000, _typing.Total);
    }

    [Fact]
    public void Each_crown_caught_earns_its_own_item()
    {
        var earned = new List<string>();
        _activities.UnlocksChanged += items => earned.AddRange(items.Select(item => item.Id));
        JsonObject data = Section();

        _bridge.Receive(Save(0, data));
        Assert.Empty(earned);

        data["catches"]!["crown"] = 1;
        _bridge.Receive(Save(1, data));
        Assert.Equal(new[] { "gold-crown" }, earned);

        data["catches"]!["diamond_crown"] = 2;
        _bridge.Receive(Save(2, data));
        Assert.Equal(new[] { "gold-crown", "diamond-crown" }, earned);
        Assert.Equal(
            "Mèo 3D đã câu được: Vương miện vàng. Mở tủ đồ để đội thử.",
            SettingLabels.Earned(new[] { WardrobeCatalog.Items.Single(item => item.Id == "gold-crown") }));
    }

    [Fact]
    public void Trading_the_duplicates_keeps_the_crowns_and_takes_no_fish_off_the_catches()
    {
        JsonObject data = Section();
        data["catches"] = JsonNode.Parse("""{"koi":3,"crown":2}""");
        _bridge.Receive(Save(0, data));

        data["traded"] = JsonNode.Parse("""{"koi":2}""");
        data["treats"] = JsonNode.Parse("""{"chicken":2,"salmon":6,"lobster":2}""");
        _bridge.Receive(Save(1, data));

        Assert.Contains("\"saved\":true", Last("save_result"));
        Assert.True(_activities.HasEarned(WardrobeCatalog.Items.Single(item => item.Id == "gold-crown")));
        Assert.Equal("""{"koi":3,"crown":2}""", _progress.Read("fishing").Data["catches"]!.ToJsonString());

        _activities.Clear();
        Assert.Equal("{}", _progress.Read("fishing").Data.ToJsonString());
    }

    [Theory]
    [InlineData("spent", "-1")]
    [InlineData("spent", "1.5")]
    [InlineData("rule", "\"online\"")]
    [InlineData("play", "1")]
    [InlineData("lucky", "4")]
    [InlineData("treats", "{\"chicken\":1,\"salmon\":1}")]
    [InlineData("catches", "{\"yin_yang_koi\":1}")]
    [InlineData("catches", "{\"crown\":\"1\"}")]
    [InlineData("traded", "[]")]
    [InlineData("traded", "{\"koi\":1}")]
    [InlineData("traded", "{\"crown\":1}")]
    [InlineData("traded", "{\"salmon\":0}")]
    [InlineData("traded", "{\"koi\":-1}")]
    [InlineData("extra", "1")]
    public void A_misshapen_save_is_refused(string property, string value)
    {
        JsonObject data = Section();
        data[property] = JsonNode.Parse(value);

        _bridge.Receive(Save(0, data));

        Assert.Equal("""{"section":"fishing","revision":0,"data":{},"saved":false}""", Last("save_result"));
    }

    private static JsonObject Section() => (JsonObject)JsonNode.Parse("""
        {"spent":2,"rule":"focus","play":"companion","lucky":3,
        "treats":{"chicken":2,"salmon":2,"lobster":2},"catches":{"koi":1},"traded":{}}
        """)!;

    private static string Save(long revision, JsonObject data)
    {
        var payload = new JsonObject
        {
            ["section"] = "fishing",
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
