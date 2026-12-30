using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskHitTestTests
{
    private static readonly PointF Cat = new(0.5f, 0.4f);
    private static readonly PointF Elsewhere = new(0.1f, 0.1f);

    private readonly FakeDeskStage _desk = new();
    private readonly FakeTimeProvider _time = new();
    private readonly List<(int Id, PointF Point)> _asked = new();
    private readonly DeskHitTest _hitTest;

    public DeskHitTestTests()
    {
        _hitTest = new DeskHitTest(_desk, _time, (id, point) => _asked.Add((id, point)));
        _desk.Pointer = Cat;
    }

    [Fact]
    public void Clicks_pass_through_until_the_page_has_answered()
    {
        Tick();

        Assert.Equal(Cat, Assert.Single(_asked).Point);
        Assert.True(_desk.IsClickThrough);

        _hitTest.Answer(_asked[0].Id, true);

        Assert.False(_desk.IsClickThrough);
    }

    [Fact]
    public void A_transparent_spot_passes_clicks_on()
    {
        AnswerAt(Cat, true);

        AnswerAt(Elsewhere, false);

        Assert.True(_desk.IsClickThrough);
    }

    [Fact]
    public void Clicks_pass_through_again_when_the_page_stops_answering_under_a_resting_cursor()
    {
        AnswerAt(Cat, true);

        Tick(times: 30);

        Assert.True(_desk.IsClickThrough);
    }

    [Fact]
    public void A_slow_answer_to_an_old_question_is_ignored()
    {
        Tick();
        int first = _asked[0].Id;
        Tick(times: 20);

        _hitTest.Answer(first, true);

        Assert.True(_desk.IsClickThrough);
    }

    [Fact]
    public void Only_one_question_is_open_at_a_time()
    {
        Tick();
        _desk.Pointer = Elsewhere;

        Tick(times: 5);

        Assert.Single(_asked);
    }

    [Fact]
    public void A_resting_cursor_is_asked_about_four_times_a_second_and_a_moving_one_at_every_poll()
    {
        foreach (int _ in Enumerable.Range(0, 34))
        {
            Tick();
            _hitTest.Answer(_asked[^1].Id, true);
        }

        Assert.InRange(_asked.Count, 3, 5);
        _asked.Clear();

        foreach (int step in Enumerable.Range(0, 10))
        {
            _desk.Pointer = new PointF(step / 20f, 0.5f);
            Tick();
            _hitTest.Answer(_asked[^1].Id, true);
        }

        Assert.Equal(10, _asked.Count);
    }

    [Fact]
    public void Ticks_closer_together_than_the_poll_interval_do_nothing()
    {
        _hitTest.Tick(isLocked: false);
        _hitTest.Answer(_asked[0].Id, true);
        _desk.Pointer = Elsewhere;

        _time.Advance(TimeSpan.FromMilliseconds(16));
        _hitTest.Tick(isLocked: false);

        Assert.Single(_asked);
    }

    [Fact]
    public void A_cursor_outside_the_window_asks_nothing_and_takes_no_click()
    {
        AnswerAt(Cat, true);
        _asked.Clear();
        _desk.Pointer = null;

        Tick(times: 20);

        Assert.Empty(_asked);
        Assert.True(_desk.IsClickThrough);
    }

    [Fact]
    public void A_locked_window_asks_nothing_and_takes_no_click()
    {
        AnswerAt(Cat, true);
        _asked.Clear();

        Tick(times: 20, isLocked: true);

        Assert.Empty(_asked);
        Assert.True(_desk.IsClickThrough);
    }

    private void AnswerAt(PointF point, bool isSolid)
    {
        _desk.Pointer = point;
        Tick();
        _hitTest.Answer(_asked[^1].Id, isSolid);
    }

    private void Tick(int times = 1, bool isLocked = false)
    {
        foreach (int _ in Enumerable.Range(0, times))
        {
            _time.Advance(TimeSpan.FromMilliseconds(30));
            _hitTest.Tick(isLocked);
        }
    }
}
