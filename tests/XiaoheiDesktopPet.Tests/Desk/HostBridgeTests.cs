using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class HostBridgeTests : IDisposable
{
    private const string Ready = """{"version":1,"type":"desk_ready","payload":{}}""";

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly ProgressStore _progress;
    private readonly List<string> _sent = new();
    private readonly HostBridge _bridge;
    private PetSkin _skin = Skin("xiaohei");

    public HostBridgeTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _bridge = new HostBridge(_settings, () => _skin, _sent.Add, new ActivityProgress(_progress));
    }

    public void Dispose()
    {
        _bridge.Dispose();
        _settings.Dispose();
        _progress.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_ready_page_is_told_the_colors_of_the_skin_the_2d_pet_wears()
    {
        _bridge.Receive(Ready);

        AssertSent("""
            {"version":1,"type":"settings_sync","payload":{"skin":{"id":"xiaohei","name":"Tiểu Hắc (Gốc)",
            "fur":"#1b191e","innerEar":"#f5e7ce","pupil":"#141218","blush":"#ff8fa3"}}}
            """);
    }

    [Fact]
    public void A_change_of_outfit_is_sent_at_once_with_only_what_the_cat_may_wear()
    {
        _settings.Update(settings => settings with
        {
            Outfits = settings.Outfits.With("xiaohei", new Outfit(Head: "santa-hat", Neck: "red-bowtie"))
        });

        JsonNode payload = JsonNode.Parse(Assert.Single(_sent))!["payload"]!;
        Assert.Equal("""{"neck":"red-bowtie"}""", payload["outfit"]!.ToJsonString());
    }

    [Theory]
    [InlineData(DeskLayout.Full98, "98")]
    [InlineData(DeskLayout.Full108, "108")]
    [InlineData(DeskLayout.MacBook, "macbook")]
    public void A_change_of_layout_is_sent_at_once(DeskLayout layout, string keyboard)
    {
        _settings.Update(settings => settings with { DeskLayout = layout });

        JsonNode payload = JsonNode.Parse(Assert.Single(_sent))!["payload"]!;
        Assert.Equal(keyboard, (string?)payload["keyboard"]);
    }

    [Theory]
    [InlineData("ginger", "stripe", "#c96a1b")]
    [InlineData("calico", "patchA", "#ee933c")]
    [InlineData("calico", "patchB", "#2a262b")]
    public void The_markings_of_a_skin_are_sent_only_when_it_has_them(string skinId, string marking, string color)
    {
        _skin = Skin(skinId);

        _bridge.Receive(Ready);

        JsonNode sent = SentSkin();
        Assert.Equal(color, (string?)sent[marking]);
        Assert.Equal(skinId == "ginger", sent["stripe"] != null);
        Assert.Equal(skinId == "calico", sent["patchA"] != null);
    }

    [Fact]
    public void A_new_skin_reaches_the_page_and_other_settings_do_not()
    {
        _bridge.Receive(Ready);
        _sent.Clear();

        _settings.Update(settings => settings with { MiniCount = 4 });
        _skin = Skin("mochi");
        _settings.Update(settings => settings with { SkinId = "mochi" });

        Assert.Equal("mochi", (string?)SentSkin()["id"]);
    }

    [Fact]
    public void The_page_is_asked_what_is_at_a_fraction_of_the_window()
    {
        _bridge.AskWhatIsAt(7, new PointF(0.25f, 0.75f));

        AssertSent("""{"version":1,"type":"hit_test","payload":{"id":7,"x":0.25,"y":0.75}}""");
    }

    [Theory]
    [InlineData("cat", true)]
    [InlineData("desk", true)]
    [InlineData("none", false)]
    public void An_answer_says_whether_something_of_the_desk_is_there(string zone, bool isSolid)
    {
        var answers = new List<(int, bool)>();
        _bridge.HitTested += (question, solid) => answers.Add((question, solid));

        _bridge.Receive($$$"""{"version":1,"type":"hit_test_result","payload":{"id":7,"zone":"{{{zone}}}"}}""");

        Assert.Equal((7, isSolid), Assert.Single(answers));
        Assert.Empty(_sent);
    }

    [Theory]
    [InlineData("""{"version":1,"type":"hit_test_result"}""")]
    [InlineData("""{"version":1,"type":"hit_test_result","payload":{"id":"7","zone":"cat"}}""")]
    [InlineData("""{"version":1,"type":"hit_test_result","payload":{"id":7,"zone":"sky"}}""")]
    [InlineData("""{"version":1,"type":"hit_test_result","payload":{"id":7}}""")]
    public void An_answer_that_cannot_be_read_is_refused(string message)
    {
        _bridge.HitTested += (_, _) => Assert.Fail("Nothing was answered.");

        _bridge.Receive(message);

        AssertSent(Error("malformed", "hit_test_result"));
    }

    [Fact]
    public void A_closed_bridge_sends_nothing_more()
    {
        _bridge.Dispose();

        _settings.Update(settings => settings with { SkinId = "mochi" });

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

        AssertSent(Error(reason, type));
        _sent.Clear();

        _bridge.Receive(Ready);

        Assert.Equal("xiaohei", (string?)SentSkin()["id"]);
    }

    [Theory]
    [InlineData("""{"version":1,"type":"bridge_error","payload":{"reason":"unknown_type","type":"settings_sync"}}""")]
    [InlineData("""{"version":9,"type":"bridge_error"}""")]
    public void A_bridge_error_is_never_answered_so_two_sides_cannot_loop(string message)
    {
        _bridge.Receive(message);

        Assert.Empty(_sent);
    }

    private static PetSkin Skin(string id) => PetSkin.BuiltInSkins.Single(skin => skin.Id == id);

    private JsonNode SentSkin() => JsonNode.Parse(Assert.Single(_sent))!["payload"]!["skin"]!;

    private static string Error(string reason, string type)
        => $$$"""{"version":1,"type":"bridge_error","payload":{"reason":"{{{reason}}}","type":"{{{type}}}"}}""";

    private void AssertSent(string expected)
    {
        string sent = Assert.Single(_sent);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(sent)), sent);
    }
}
