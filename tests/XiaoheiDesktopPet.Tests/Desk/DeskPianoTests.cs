using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Desk;
using XiaoheiDesktopPet.DeskStage;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskPianoTests : IDisposable
{
    private const string Loaded = """{"version":1,"type":"activity_changed","payload":{"activity":"piano","open":true}}""";

    private readonly TemporaryDirectory _dataRoot = new();
    private readonly SettingsStore _settings;
    private readonly ProgressStore _progress;
    private readonly ActivityArbiter _arbiter;
    private readonly FakeDeskStage _desk = new();
    private readonly DeskSession _session;

    public DeskPianoTests()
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
    public void The_keyboard_is_held_only_once_the_piano_is_open()
    {
        _arbiter.Choose(ActivityArbiter.Piano);
        Assert.False(_desk.HasKeyboard);

        _desk.Receive(Loaded);

        Assert.True(_desk.HasKeyboard);
    }

    [Fact]
    public void Every_ending_of_the_piano_lets_the_keyboard_go()
    {
        foreach (Action end in new Action[]
        {
            _arbiter.Close,
            () => _arbiter.Choose(ActivityArbiter.Cafe),
            () => _desk.Receive("""{"version":1,"type":"desk_ready","payload":{}}"""),
            () => _desk.Receive("""{"version":1,"type":"activity_changed","payload":{"activity":"piano","open":false}}"""),
            () => _settings.Update(settings => settings with { DeskZoom = 150 })
        })
        {
            _arbiter.Choose(ActivityArbiter.Piano);
            _desk.Receive(Loaded);
            Assert.True(_desk.HasKeyboard);

            end();

            Assert.False(_desk.HasKeyboard);
            _arbiter.Close();
        }
    }

    [Theory]
    // The stage is in front: given back unless the piano is open.
    [InlineData(9, false, 5, true)]
    [InlineData(9, true, 5, false)]
    // Another app is in front: it is remembered and left alone.
    [InlineData(7, false, 7, false)]
    [InlineData(0, false, 5, false)]
    public void The_keyboard_is_given_back_only_while_the_stage_holds_it(
        int front, bool isHeld, int previous, bool isGivenBack)
    {
        (nint remembered, bool giveBack) = DeskFocus.Judge(front, stage: 9, previous: 5, isHeld);

        Assert.Equal((previous, isGivenBack), ((int)remembered, giveBack));
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [Fact]
    public void The_window_refuses_the_focus_except_while_it_takes_the_keyboard()
    {
        StaThread.Run(() =>
        {
            Type type = typeof(DeskStageWindow).Assembly.GetType("XiaoheiDesktopPet.DeskStage.DeskForm", true)!;
            using var form = (Form)Activator.CreateInstance(type)!;
            var takesKeyboard = type.GetProperty("TakesKeyboard")!;
            // GWL_EXSTYLE and WS_EX_NOACTIVATE; then WM_MOUSEACTIVATE answered with MA_NOACTIVATE.
            bool RefusesFocus() => (GetWindowLong(form.Handle, -20) & 0x08000000) != 0;
            nint Click() => SendMessage(form.Handle, 0x0021, form.Handle, 0x02010001);

            Assert.True(RefusesFocus());
            Assert.Equal(3, Click());

            takesKeyboard.SetValue(form, true);
            Assert.False(RefusesFocus());
            Assert.NotEqual(3, Click());

            takesKeyboard.SetValue(form, false);
            Assert.True(RefusesFocus());
            Assert.Equal(3, Click());
        });
    }
}
