using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class TypingProgressTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly ManualDebounceScheduler _scheduler = new();
    private readonly FakeTimeProvider _time = new();

    private string ProgressPath => _dataRoot.File("progress.json");

    public void Dispose()
    {
        _scheduler.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void Key_presses_add_to_today_and_the_total_and_survive_a_restart()
    {
        using (ProgressStore store = OpenStore())
        {
            TypingProgress first = Open(store);
            Type(first, 3);
            first.Save();
        }

        TypingProgress second = Open(OpenStore());

        Assert.Equal(3, second.Today);
        Assert.Equal(3, second.Total);
    }

    [Fact]
    public void Counts_roll_over_at_local_midnight()
    {
        TypingProgress typing = Open(OpenStore());
        _time.SetLocalTime(new DateTime(2026, 3, 10, 23, 59, 59));
        Type(typing, 2);

        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(0, typing.Today);
        Type(typing, 1);
        Assert.Equal(1, typing.Today);
        Assert.Equal(3, typing.Total);
    }

    [Fact]
    public void The_new_day_is_announced_on_the_next_tick_without_a_key_press()
    {
        TypingProgress typing = Open(OpenStore());
        _time.SetLocalTime(new DateTime(2026, 3, 10, 23, 59, 59));
        Type(typing, 1);
        int changes = 0;
        typing.Changed += () => changes++;

        typing.Tick();
        _time.Advance(TimeSpan.FromSeconds(1));
        typing.Tick();
        typing.Tick();

        Assert.Equal(1, changes);
    }

    [Fact]
    public void A_clock_or_time_zone_moved_back_keeps_what_each_day_already_had()
    {
        TypingProgress typing = Open(OpenStore());
        Type(typing, 5);
        _time.Advance(TimeSpan.FromDays(1));
        Type(typing, 2);

        _time.SetLocalTime(new DateTime(2026, 3, 10, 0, 30, 0));
        Type(typing, 1);

        Assert.Equal(6, typing.Today);
        Assert.Equal(8, typing.Total);

        _time.SetUtcOffset(-10);
        Type(typing, 1);

        Assert.Equal(1, typing.Today);
        Assert.Equal(9, typing.Total);
    }

    [Fact]
    public void Only_a_number_per_day_and_the_total_are_written()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        // A Buddhist calendar would write 2569 for 2026.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
        try
        {
            using ProgressStore store = OpenStore();
            TypingProgress typing = Open(store);
            Type(typing, 2);
            _time.Advance(TimeSpan.FromDays(1));
            Type(typing, 1);
            typing.Save();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        Assert.Equal(
            """{"schemaVersion":1,"typing":{"revision":1,"total":3,"days":{"2026-03-10":2,"2026-03-11":1},"castInputs":3}}""",
            JsonNode.Parse(File.ReadAllText(ProgressPath))?.ToJsonString());
    }

    [Fact]
    public void Steady_typing_is_written_every_30_seconds_and_not_per_key()
    {
        TypingProgress typing = Open(OpenStore());

        for (int second = 0; second < 90; second++)
        {
            Type(typing, 4);
            _time.Advance(TimeSpan.FromSeconds(1));
            typing.Tick();
        }

        Assert.Equal(3, _scheduler.ScheduleCallCount);
        _scheduler.Flush();
        Assert.Equal(360, Open(OpenStore()).Total);
    }

    [Fact]
    public void Nothing_is_written_while_nobody_types()
    {
        TypingProgress typing = Open(OpenStore());

        _time.Advance(TimeSpan.FromHours(30));
        typing.Tick();
        typing.Save();

        Assert.Equal(0, _scheduler.ScheduleCallCount);
    }

    [Fact]
    public void Reset_puts_today_and_the_total_to_zero_at_once()
    {
        using (ProgressStore store = OpenStore())
        {
            TypingProgress typing = Open(store);
            Type(typing, 2);
            _time.Advance(TimeSpan.FromDays(1));
            Type(typing, 1);
            int changes = 0;
            typing.Changed += () => changes++;

            typing.Reset();

            Assert.Equal(0, typing.Today);
            Assert.Equal(0, typing.Total);
            Assert.Equal(1, changes);
        }

        TypingProgress restarted = Open(OpenStore());
        _time.Advance(TimeSpan.FromDays(-1));
        Assert.Equal(0, restarted.Today);
        Assert.Equal(0, restarted.Total);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("\"12\"")]
    [InlineData("1e400")]
    [InlineData("99999999999999999999")]
    [InlineData("{ }")]
    public void A_count_that_makes_no_sense_reads_as_zero(string count)
    {
        WriteTyping("\"total\": " + count + ", \"days\": { \"2026-03-10\": " + count + " }");

        TypingProgress typing = Open(OpenStore());

        Assert.Equal(0, typing.Total);
        Assert.Equal(0, typing.Today);
    }

    [Theory]
    [InlineData("\"days\": [ 1 ]")]
    [InlineData("\"days\": \"2026-03-10\"")]
    [InlineData("\"days\": { \"10/03/2026\": 4, \"2026-13-40\": 4, \"\": 4 }")]
    public void Days_that_are_not_dates_are_ignored(string days)
    {
        WriteTyping("\"total\": 4, " + days);

        TypingProgress typing = Open(OpenStore());

        Assert.Equal(4, typing.Total);
        Assert.Equal(0, typing.Today);
    }

    [Fact]
    public void The_largest_count_does_not_wrap_around()
    {
        WriteTyping("\"total\": 9223372036854775807, \"days\": { \"2026-03-10\": 9223372036854775807 }");
        TypingProgress typing = Open(OpenStore());

        Type(typing, 1);

        Assert.Equal(long.MaxValue, typing.Total);
        Assert.Equal(long.MaxValue, typing.Today);
    }

    [Fact]
    public void Fields_of_the_typing_section_this_version_does_not_know_are_kept()
    {
        WriteTyping("\"total\": 4, \"casts\": 7");

        using (ProgressStore store = OpenStore())
        {
            TypingProgress typing = Open(store);
            Type(typing, 1);
            typing.Save();
        }

        Assert.Equal("7", OpenStore().Read("typing").Data["casts"]?.ToJsonString());
    }

    [Fact]
    public void Every_500_keys_or_buttons_earn_one_cast_and_only_keys_are_shown_as_typing()
    {
        using (ProgressStore store = OpenStore())
        {
            TypingProgress typing = Open(store);
            int changes = 0;
            typing.CastsChanged += () => changes++;
            Type(typing, 300);
            foreach (int _ in Enumerable.Range(0, 199))
            {
                typing.CountCastInput();
            }

            Assert.Equal(5, typing.CastsEarned);

            typing.CountCastInput();

            Assert.Equal(6, typing.CastsEarned);
            Assert.Equal(1, changes);
            Assert.Equal(300, typing.Total);
            typing.Save();
        }

        Assert.Equal(6, Open(OpenStore()).CastsEarned);
    }

    [Fact]
    public void Resetting_the_counts_leaves_the_casts_and_keys_of_an_older_version_earn_none()
    {
        WriteTyping("\"total\": 100000");
        TypingProgress typing = Open(OpenStore());
        Assert.Equal(5, typing.CastsEarned);

        Type(typing, 500);
        typing.Reset();

        Assert.Equal(6, typing.CastsEarned);
    }

    private void WriteTyping(string properties)
        => File.WriteAllText(ProgressPath, "{ \"schemaVersion\": 1, \"typing\": { " + properties + " } }");

    private ProgressStore OpenStore() => new(_dataRoot.Path, _scheduler);

    private TypingProgress Open(ProgressStore store) => new(store, _time);

    private static void Type(TypingProgress typing, int keys)
    {
        foreach (int _ in Enumerable.Range(0, keys))
        {
            typing.CountKey();
        }
    }
}
