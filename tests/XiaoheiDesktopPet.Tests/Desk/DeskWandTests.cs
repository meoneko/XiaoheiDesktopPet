using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskWandTests : IDisposable
{
    private const string Loaded = """{"version":1,"type":"activity_changed","payload":{"activity":"wand","open":true}}""";
    private const string Place = """{"version":1,"type":"request_place","payload":{"x":120.5,"y":-40}}""";

    // A screen at 125% to the right of the first one, with a taskbar at the bottom.
    private static readonly DeskMonitor Scaled =
        new("second", new Rectangle(1920, 0, 2560, 1440), new Rectangle(1920, 0, 2560, 1380), 120, false);

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly ProgressStore _progress;
    private readonly ActivityArbiter _arbiter;
    private readonly FakeDeskStage _desk = new();
    private readonly DeskSession _session;

    public DeskWandTests()
    {
        _settings = new SettingsStore(_dataRoot.Path, new ManualDebounceScheduler());
        _progress = new ProgressStore(_dataRoot.Path, new ManualDebounceScheduler());
        _settings.Update(settings => settings with { StageMode = StageMode.DeskOnly });
        _arbiter = new ActivityArbiter(_settings);
        _session = new DeskSession(_desk, _settings, new FakeTimeProvider(), () => PetSkin.BuiltInSkins[0], () => { },
            new ActivityProgress(_progress), _arbiter);
        _session.Open(() => { }, _ => { });
        _desk.FinishOpening();
    }

    public void Dispose()
    {
        _session.Dispose();
        _settings.Dispose();
        _progress.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void A_place_is_taken_only_while_the_wand_is_open()
    {
        _desk.Receive(Place);
        _arbiter.Choose(ActivityArbiter.Fishing);
        _desk.Receive(Place);
        _arbiter.Choose(ActivityArbiter.Wand);
        _desk.Receive(Place);
        Assert.Empty(_desk.WandPlaces);

        _desk.Receive(Loaded);
        _desk.Receive(Place);

        Assert.Equal(new PointF(120.5f, -40), _desk.WandPlaces.Single());
    }

    [Theory]
    [InlineData("""{"x":1}""")]
    [InlineData("""{"x":1,"y":1e99}""")]
    [InlineData("""{"x":"1","y":2}""")]
    public void A_place_that_is_not_two_finite_numbers_is_refused(string payload)
    {
        OpenWand();

        _desk.Receive($$"""{"version":1,"type":"request_place","payload":{{payload}}}""");

        Assert.Empty(_desk.WandPlaces);
        Assert.Contains("malformed", Sent("bridge_error").Single());
    }

    [Fact]
    public void Ending_the_game_gives_the_window_back_and_saves_no_place()
    {
        DeskPlace? saved = _settings.Current.DeskPlace;
        foreach (Action end in new Action[]
        {
            _arbiter.Close,
            () => _arbiter.Choose(ActivityArbiter.Cafe),
            () => _desk.Receive("""{"version":1,"type":"desk_ready","payload":{}}""")
        })
        {
            OpenWand();
            _desk.Receive(Place);
            Assert.True(_desk.HasWand);

            end();

            Assert.False(_desk.HasWand);
            _arbiter.Close();
        }

        Assert.Equal(saved, _settings.Current.DeskPlace);
    }

    [Fact]
    public void The_page_is_told_of_the_screen_when_it_changes()
    {
        _desk.Wand = new WandView(new SizeF(1536, 1104), new RectangleF(10, 20, 420, 440), new PointF(5, 6));
        OpenWand();

        _session.Tick();
        _session.Tick();

        string view = Sent("wand_view").Single();
        Assert.Contains("\"areaWidth\":1536", view);
        Assert.Contains("\"pointer\":{\"x\":5,\"y\":6}", view);
    }

    [Fact]
    public void The_window_is_held_inside_the_work_area_in_pixels_of_its_screen()
    {
        var window = new Size(525, 550);

        Assert.Equal(new Point(2045, 250), DeskPlacement.Roam(new PointF(100, 200), window, Scaled));
        Assert.Equal(new Point(1920, 830), DeskPlacement.Roam(new PointF(-500, 5000), window, Scaled));
        Assert.Equal(new Point(3955, 0), DeskPlacement.Roam(new PointF(5000, -5), window, Scaled));
    }

    [Fact]
    public void The_screen_is_counted_at_100_percent_and_a_pointer_on_another_screen_is_not_told()
    {
        var window = new Rectangle(2045, 250, 525, 550);

        WandView view = DeskPlacement.View(window, new Point(2170, 500), Scaled);

        Assert.Equal(new SizeF(2048, 1104), view.Area);
        Assert.Equal(new RectangleF(100, 200, 420, 440), view.Window);
        Assert.Equal(new PointF(200, 400), view.Pointer);
        Assert.Null(DeskPlacement.View(window, new Point(100, 100), Scaled).Pointer);
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint window, int index);

    [Fact]
    public void The_wand_takes_no_click_or_focus_and_shows_in_no_taskbar()
    {
        StaThread.Run(() =>
        {
            Type type = typeof(DeskStageWindow).Assembly.GetType("XiaoheiDesktopPet.DeskStage.WandForm", true)!;
            using var form = (Form)Activator.CreateInstance(type)!;

            // GWL_EXSTYLE, then: topmost, transparent to clicks, tool window, layered, never activated.
            int style = GetWindowLong(form.Handle, -20);

            const int Wanted = 0x00000008 | 0x00000020 | 0x00000080 | 0x00080000 | 0x08000000;
            Assert.Equal(Wanted, style & Wanted);
            Assert.False(form.ShowInTaskbar);
        });
    }

    private void OpenWand()
    {
        _arbiter.Choose(ActivityArbiter.Wand);
        _desk.Receive(Loaded);
    }

    private IEnumerable<string> Sent(string type) => _desk.Posted.Where(json => json.Contains($"\"type\":\"{type}\""));
}
