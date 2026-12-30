using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly ManualDebounceScheduler _scheduler = new();

    private string SettingsPath => _dataRoot.File("settings.json");
    private string BackupPath => _dataRoot.File("settings.json.bak");

    public void Dispose()
    {
        _scheduler.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void Every_preference_survives_a_restart()
    {
        var chosen = new PetSettings
        {
            SkinId = "calico",
            MiniCount = 9,
            SoundTheme = SoundTheme.Marimba,
            TypingSound = new SoundLevel(30, true),
            EffectsSound = new SoundLevel(60),
            AlertSound = new SoundLevel(80, true),
            KeyboardReaction = false,
            MenuStyle = BubbleMenuStyle.RadialCatWheel,
            SpanAllScreens = false,
            WalkInsideTaskbar = false
        };
        SettingsStore first = OpenStore();

        first.Update(_ => chosen);
        first.Dispose();

        Assert.Equal(chosen, OpenStore().Current);
    }

    [Fact]
    public void A_first_launch_uses_defaults_without_writing_or_complaining()
    {
        SettingsStore store = OpenStore();

        Assert.Equal(new PetSettings(), store.Current);
        Assert.Equal(FileLoadOutcome.Ok, store.LoadOutcome);
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void Rapid_changes_are_grouped_into_one_write()
    {
        SettingsStore store = OpenStore();

        store.Update(settings => settings with { MiniCount = 4 });
        store.Update(settings => settings with { MiniCount = 5 });
        store.Update(settings => settings with { MiniCount = 7 });

        Assert.False(File.Exists(SettingsPath));
        _scheduler.Flush();
        Assert.Equal(7, OpenStore().Current.MiniCount);
        Assert.False(File.Exists(BackupPath));
    }

    [Fact]
    public void Each_write_keeps_the_previous_file_as_the_only_backup()
    {
        SettingsStore store = OpenStore();

        Save(store, 4);
        Save(store, 5);
        Save(store, 8);

        Assert.Contains("\"miniCount\": 5", File.ReadAllText(BackupPath));
        Assert.Equal(
            new[] { SettingsPath, BackupPath },
            Directory.GetFiles(_dataRoot.Path).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Subscribers_see_each_change_once_and_ignore_a_repeat_of_the_same_value()
    {
        SettingsStore store = OpenStore();
        var seen = new List<(int Before, int After)>();
        store.Changed += (previous, current) => seen.Add((previous.MiniCount, current.MiniCount));

        store.Update(settings => settings with { MiniCount = 10 });
        store.Update(settings => settings with { MiniCount = 10 });

        Assert.Equal(new[] { (6, 10) }, seen);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(40, 12)]
    public void Mini_count_stays_within_the_supported_range(int requested, int expected)
    {
        SettingsStore store = OpenStore();

        store.Update(settings => settings with { MiniCount = requested });

        Assert.Equal(expected, store.Current.MiniCount);
    }

    [Fact]
    public void Out_of_range_or_unknown_values_fall_back_one_by_one()
    {
        File.WriteAllText(
            SettingsPath,
            """
            {
              "schemaVersion": 1,
              "skinId": "",
              "miniCount": 99,
              "soundTheme": "Kazoo",
              "muted": "yes",
              "keyboardReaction": null,
              "menuStyle": 7,
              "spanAllScreens": false,
              "walkInsideTaskbar": { "nested": true },
              "somethingElse": 1
            }
            """);

        SettingsStore store = OpenStore();

        Assert.Equal(new PetSettings { MiniCount = 12, SpanAllScreens = false }, store.Current);
        Assert.Equal(FileLoadOutcome.Ok, store.LoadOutcome);
    }

    [Fact]
    public void Text_that_is_not_valid_unicode_falls_back_to_the_default()
    {
        File.WriteAllText(
            SettingsPath,
            """{ "schemaVersion": 1, "skinId": "\ud800", "soundTheme": "\udfff", "miniCount": 4 }""");

        SettingsStore store = OpenStore();

        Assert.Equal(new PetSettings { MiniCount = 4 }, store.Current);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"miniCount\": 4 }")]
    [InlineData("{ \"schemaVersion\": 1, \"miniCount\": 4, \"miniCount\": 5 }")]
    [InlineData("{ \"schemaVersion\": 1, \"\\ud800\": 4 }")]
    public void An_unreadable_file_is_set_aside_and_the_backup_is_loaded(string damaged)
    {
        Save(OpenStore(), 4);
        Save(OpenStore(), 5);
        File.WriteAllText(SettingsPath, damaged);
        string goodBackup = File.ReadAllText(BackupPath);

        SettingsStore store = OpenStore();

        Assert.Equal(4, store.Current.MiniCount);
        Assert.Equal(FileLoadOutcome.RestoredFromBackup, store.LoadOutcome);
        Assert.Equal(damaged, File.ReadAllText(_dataRoot.File("settings.json.corrupt")));
        Assert.Equal(goodBackup, File.ReadAllText(BackupPath));

        Save(store, 8);

        Assert.Equal(goodBackup, File.ReadAllText(BackupPath));
        Assert.Equal(8, OpenStore().Current.MiniCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("also broken")]
    public void Defaults_are_used_when_no_backup_is_usable(string? backup)
    {
        File.WriteAllText(SettingsPath, "broken");
        if (backup != null)
        {
            File.WriteAllText(BackupPath, backup);
        }

        SettingsStore store = OpenStore();

        Assert.Equal(new PetSettings(), store.Current);
        Assert.Equal(FileLoadOutcome.LostWithoutBackup, store.LoadOutcome);
        Assert.Equal("broken", File.ReadAllText(_dataRoot.File("settings.json.corrupt")));
    }

    [Fact]
    public void A_second_corrupt_file_does_not_replace_the_first_one_set_aside()
    {
        File.WriteAllText(SettingsPath, "first");
        OpenStore();
        File.WriteAllText(SettingsPath, "second");

        OpenStore();

        Assert.Equal("first", File.ReadAllText(_dataRoot.File("settings.json.corrupt")));
        Assert.Equal("second", File.ReadAllText(_dataRoot.File("settings.json.corrupt-2")));
    }

    [Fact]
    public void A_file_damaged_while_the_pet_runs_never_becomes_the_backup()
    {
        SettingsStore store = OpenStore();
        Save(store, 4);
        Save(store, 5);
        File.WriteAllText(SettingsPath, "broken");

        Save(store, 8);

        Assert.Contains("\"miniCount\": 4", File.ReadAllText(BackupPath));
        Assert.Equal(8, OpenStore().Current.MiniCount);
    }

    [Fact]
    public void A_missing_file_is_recovered_from_the_backup()
    {
        Save(OpenStore(), 4);
        Save(OpenStore(), 5);
        File.Delete(SettingsPath);

        Assert.Equal(4, OpenStore().Current.MiniCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_newer_file_is_left_untouched_and_nothing_is_saved(bool newerIsTheMainFile)
    {
        const string newer = "{ \"schemaVersion\": 2, \"miniCount\": 11 }";
        string newerPath = newerIsTheMainFile ? SettingsPath : BackupPath;
        File.WriteAllText(newerPath, newer);
        if (!newerIsTheMainFile)
        {
            File.WriteAllText(SettingsPath, "broken");
        }

        SettingsStore store = OpenStore();
        Save(store, 8);
        store.Dispose();

        Assert.Equal(FileLoadOutcome.NewerVersion, store.LoadOutcome);
        Assert.Equal(8, store.Current.MiniCount);
        Assert.Equal(newer, File.ReadAllText(newerPath));
        Assert.Equal(newerIsTheMainFile, File.Exists(SettingsPath));
    }

    [Fact]
    public void A_newer_backup_beside_a_readable_file_is_not_overwritten()
    {
        const string newer = "{ \"schemaVersion\": 2 }";
        Save(OpenStore(), 4);
        File.WriteAllText(BackupPath, newer);

        SettingsStore store = OpenStore();
        Save(store, 8);

        Assert.Equal(FileLoadOutcome.NewerVersion, store.LoadOutcome);
        Assert.Equal(newer, File.ReadAllText(BackupPath));
        Assert.Contains("\"miniCount\": 4", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void A_file_that_cannot_be_opened_is_left_alone()
    {
        Save(OpenStore(), 4);

        using (new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            SettingsStore store = OpenStore();
            Assert.Equal(FileLoadOutcome.Inaccessible, store.LoadOutcome);
            Save(store, 8);
        }

        Assert.Equal(4, OpenStore().Current.MiniCount);
    }

    [Fact]
    public void A_backup_that_cannot_be_opened_is_not_overwritten()
    {
        Save(OpenStore(), 4);
        Save(OpenStore(), 5);
        File.Delete(SettingsPath);
        string goodBackup = File.ReadAllText(BackupPath);

        using (new FileStream(BackupPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            SettingsStore store = OpenStore();
            Assert.Equal(FileLoadOutcome.Inaccessible, store.LoadOutcome);
            Save(store, 8);
        }

        Assert.Equal(goodBackup, File.ReadAllText(BackupPath));
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void A_write_that_fails_is_retried_on_the_next_flush()
    {
        SettingsStore store = OpenStore();
        Save(store, 4);

        using (new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Save(store, 8);
        }

        store.Dispose();

        Assert.Equal(8, OpenStore().Current.MiniCount);
        Assert.Empty(Directory.GetFiles(_dataRoot.Path, "*.tmp"));
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, _scheduler);

    private void Save(SettingsStore store, int miniCount)
    {
        store.Update(settings => settings with { MiniCount = miniCount });
        _scheduler.Flush();
    }
}
