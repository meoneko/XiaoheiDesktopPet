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

public sealed class DeskActivityTests : IDisposable
{
    private const string Ready = """{"version":1,"type":"desk_ready","payload":{}}""";
    private const string Loaded = """{"version":1,"type":"activity_changed","payload":{"activity":"fishing","open":true}}""";
    private const string Failed = """{"version":1,"type":"activity_changed","payload":{"activity":"fishing","open":false}}""";
    private const string Resize = """{"version":1,"type":"request_resize","payload":{"width":640,"height":520}}""";

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly ProgressStore _progress;
    private readonly ActivityArbiter _arbiter;
    private readonly FakeDeskStage _desk = new();
    private readonly DeskSession _session;

    public DeskActivityTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _settings.Update(settings => settings with { StageMode = StageMode.DeskOnly });
        _arbiter = new ActivityArbiter(_settings);
        _session = new DeskSession(_desk, _settings, new FakeTimeProvider(), () => PetSkin.BuiltInSkins[0], () => { },
            new ActivityProgress(_progress), _arbiter);
        _session.Open(() => { }, _ => { });
    }

    public void Dispose()
    {
        _session.Dispose();
        _settings.Dispose();
        _progress.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_choice_made_before_the_page_is_ready_opens_when_it_is()
    {
        _arbiter.Choose(ActivityArbiter.Fishing);
        Assert.Empty(Sent("open_activity"));

        _desk.FinishOpening();

        Assert.Single(Sent("open_activity"));
    }

    [Fact]
    public void The_window_grows_only_for_an_activity_the_page_has_open()
    {
        _desk.FinishOpening();
        _desk.Receive(Resize);
        _arbiter.Choose(ActivityArbiter.Fishing);
        _desk.Receive(Resize);
        Assert.All(_desk.Sizes, size => Assert.Null(size));

        _desk.Receive(Loaded);
        _desk.Receive(Resize);

        Assert.Equal(new Size(640, 520), _desk.Sizes[^1]);
    }

    [Fact]
    public void Closing_takes_the_window_back_at_once_and_refuses_a_late_resize()
    {
        OpenFishing();

        _arbiter.Close();
        _desk.Receive(Resize);

        Assert.Null(_desk.Sizes[^1]);
        Assert.Single(Sent("close_activity"));
    }

    [Theory]
    [InlineData(Ready)]
    [InlineData(Failed)]
    public void A_reload_or_a_failed_chunk_ends_the_activity(string message)
    {
        OpenFishing();

        _desk.Receive(message);

        Assert.Null(_desk.Sizes[^1]);
        Assert.Null(_arbiter.Chosen);
        Assert.Single(Sent("open_activity"));
    }

    [Theory]
    [InlineData(150, DeskLayout.Compact65)]
    [InlineData(100, DeskLayout.Full108)]
    public void A_new_zoom_or_layout_closes_the_activity(int zoom, DeskLayout layout)
    {
        OpenFishing();

        _settings.Update(settings => settings with { DeskZoom = zoom, DeskLayout = layout });

        Assert.Null(_arbiter.Chosen);
        Assert.Null(_desk.Sizes[^1]);
    }

    [Fact]
    public void Locking_neither_closes_the_activity_nor_stops_it_from_closing()
    {
        OpenFishing();

        _settings.Update(settings => settings.WithDeskLockToggled());
        Assert.Equal(ActivityArbiter.Fishing, _arbiter.Chosen);
        _arbiter.Close();

        Assert.Null(_desk.Sizes[^1]);
    }

    [Fact]
    public void Opening_the_other_activity_closes_the_first_and_the_other_way_round()
    {
        OpenFishing();

        _arbiter.Choose(ActivityArbiter.Cafe);
        Assert.Equal(ActivityArbiter.Cafe, _arbiter.Chosen);
        _arbiter.Choose(ActivityArbiter.Fishing);

        Assert.Equal(ActivityArbiter.Fishing, _arbiter.Chosen);
        Assert.Equal(
            new[] { "fishing", "cafe", "fishing" },
            Sent("open_activity").Select(json => (string)JsonNode.Parse(json)!["payload"]!["activity"]!));
    }

    [Fact]
    public void A_closed_session_leaves_no_activity_behind()
    {
        OpenFishing();

        _session.Dispose();

        Assert.Null(_arbiter.Chosen);
    }

    [Theory]
    [InlineData("""{"activity":"piano","open":true}""")]
    [InlineData("""{"activity":"fishing","open":"yes"}""")]
    [InlineData("""{}""")]
    public void A_malformed_report_is_refused(string payload)
    {
        _desk.FinishOpening();

        _desk.Receive($$"""{"version":1,"type":"activity_changed","payload":{{payload}}}""");

        Assert.Contains("malformed", Sent("bridge_error").Single());
    }

    [Theory]
    [InlineData("""{"width":0,"height":520}""")]
    [InlineData("""{"width":640}""")]
    [InlineData("""{"width":640,"height":1e99}""")]
    [InlineData("[]")]
    public void A_malformed_size_is_refused_and_changes_nothing(string payload)
    {
        OpenFishing();
        int sizes = _desk.Sizes.Count;

        _desk.Receive($$"""{"version":1,"type":"request_resize","payload":{{payload}}}""");

        Assert.Contains("malformed", Sent("bridge_error").Single());
        Assert.Equal(sizes, _desk.Sizes.Count);
    }

    [Fact]
    public void Choosing_with_the_stage_off_turns_it_on_and_safe_mode_takes_no_choice()
    {
        _settings.Update(settings => settings with { StageMode = StageMode.DesktopOnly });

        _arbiter.Choose(ActivityArbiter.Fishing);
        Assert.Equal(StageMode.DualStage, _settings.Current.StageMode);

        _arbiter.Close();
        _settings.Update(settings => settings with { AntiCheatSafeMode = true });
        _arbiter.Choose(ActivityArbiter.Fishing);

        Assert.Null(_arbiter.Chosen);
    }

    private void OpenFishing()
    {
        _desk.FinishOpening();
        _arbiter.Choose(ActivityArbiter.Fishing);
        _desk.Receive(Loaded);
        _desk.Receive(Resize);
    }

    private IEnumerable<string> Sent(string type) => _desk.Posted.Where(json => json.Contains($"\"type\":\"{type}\""));
}
