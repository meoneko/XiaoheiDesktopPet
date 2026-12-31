using System;
using System.Drawing;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskSessionTests : IDisposable
{
    private static readonly DeskPlace Left = new("main", 900, 40);

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly ProgressStore _progress;
    private readonly SettingsStore _settings;
    private readonly FakeDeskStage _desk = new();
    private readonly FakeTimeProvider _time = new();
    private readonly DeskSession _session;
    private int _petted;

    public DeskSessionTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _session = Open(_settings);
    }

    public void Dispose()
    {
        _session.Dispose();
        _settings.Dispose();
        _progress.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_new_window_is_placed_at_full_zoom_with_no_saved_place()
    {
        Assert.Equal((null, 100), Assert.Single(_desk.Placements));
    }

    [Fact]
    public void A_drag_is_saved_without_placing_the_window_again()
    {
        _desk.Drag(Left);

        Assert.Equal(Left, _settings.Current.DeskPlace);
        Assert.Single(_desk.Placements);
    }

    [Fact]
    public void A_new_zoom_places_the_window_from_the_same_place()
    {
        _desk.Drag(Left);

        _settings.Update(settings => settings with { DeskZoom = 150 });

        Assert.Equal((Left, 150), _desk.Placements[^1]);
    }

    [Fact]
    public void A_new_layout_places_the_window_from_the_same_place()
    {
        Assert.Equal(DeskLayout.Compact65, _desk.Layout);
        _desk.Drag(Left);

        _settings.Update(settings => settings with { DeskLayout = DeskLayout.Full108 });

        Assert.Equal((Left, 100), _desk.Placements[^1]);
        Assert.Equal(DeskLayout.Full108, _desk.Layout);
    }

    [Fact]
    public void The_layout_survives_a_restart()
    {
        _settings.Update(settings => settings with { DeskLayout = DeskLayout.MacBook });
        Assert.True(_settings.TrySaveNow());

        using var restarted = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());

        Assert.Equal(DeskLayout.MacBook, restarted.Current.DeskLayout);
    }

    [Fact]
    public void Place_zoom_and_lock_survive_a_restart()
    {
        _desk.Drag(Left);
        _settings.Update(settings => settings with { DeskZoom = 70, DeskLocked = true });
        Assert.True(_settings.TrySaveNow());

        using var restarted = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());

        Assert.Equal(Left, restarted.Current.DeskPlace);
        Assert.Equal(70, restarted.Current.DeskZoom);
        Assert.True(restarted.Current.DeskLocked);
    }

    [Theory]
    [InlineData(10, 50)]
    [InlineData(900, 200)]
    public void Zoom_stays_between_half_and_double(int asked, int kept)
    {
        _settings.Update(settings => settings with { DeskZoom = asked });

        Assert.Equal(kept, _settings.Current.DeskZoom);
    }

    [Fact]
    public void The_page_is_asked_what_is_under_the_cursor_and_its_answer_opens_the_window_to_clicks()
    {
        _desk.Pointer = new PointF(0.5f, 0.25f);

        _session.Tick();

        JsonNode question = JsonNode.Parse(_desk.Posted[^1])!;
        Assert.Equal("hit_test", (string?)question["type"]);
        Assert.Equal((0.5, 0.25), ((double)question["payload"]!["x"]!, (double)question["payload"]!["y"]!));
        Answer((int)question["payload"]!["id"]!, "desk");
        Assert.False(_desk.IsClickThrough);
    }

    [Fact]
    public void The_shortcut_locks_and_unlocks_and_a_locked_window_takes_no_click()
    {
        _desk.Pointer = new PointF(0.5f, 0.5f);
        _session.Tick();
        Answer(1, "cat");

        _desk.PressShortcut();

        Assert.True(_settings.Current.DeskLocked);
        Assert.True(_desk.IsClickThrough);
        _desk.PressShortcut();
        Assert.False(_settings.Current.DeskLocked);
    }

    [Fact]
    public void A_petted_cat_is_heard_and_a_right_click_on_it_opens_the_menu()
    {
        _desk.Receive("""{"version":1,"type":"cat_petted","payload":{}}""");
        _desk.Receive("""{"version":1,"type":"menu_requested","payload":{}}""");

        Assert.Equal(1, _petted);
        Assert.Equal(1, _desk.MenuCount);
    }

    [Fact]
    public void A_closed_session_closes_the_window_and_listens_to_nothing()
    {
        _session.Dispose();
        int placements = _desk.Placements.Count;

        _settings.Update(settings => settings with { DeskZoom = 150 });

        Assert.Equal(placements, _desk.Placements.Count);
        Assert.Equal(1, _desk.CloseCount);
    }

    private DeskSession Open(SettingsStore settings)
        => new(_desk, settings, _time, () => PetSkin.BuiltInSkins[0], () => _petted++,
            new ActivityProgress(_progress), new ActivityArbiter(settings));

    private void Answer(int id, string zone)
        => _desk.Receive($$$"""{"version":1,"type":"hit_test_result","payload":{"id":{{{id}}},"zone":"{{{zone}}}"}}""");
}
