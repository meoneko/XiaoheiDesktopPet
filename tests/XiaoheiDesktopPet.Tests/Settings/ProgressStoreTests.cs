using System;
using System.IO;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class ProgressStoreTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    private string ProgressPath => _dataRoot.File("progress.json");
    private string BackupPath => _dataRoot.File("progress.json.bak");

    public void Dispose() => _dataRoot.Dispose();

    [Fact]
    public void Two_sections_saved_in_turn_keep_each_other_across_a_restart()
    {
        using (ProgressStore first = OpenStore())
        {
            Assert.True(first.TrySave("typing", 0, Data("total", 3), out _));
            Assert.True(first.TrySave("fishing", 0, Data("spent", 1), out _));
            Assert.True(first.TrySave("typing", 1, Data("total", 4), out _));
        }

        ProgressStore second = OpenStore();

        Assert.Equal(2, second.Read("typing").Revision);
        Assert.Equal("""{"total":4}""", second.Read("typing").Data.ToJsonString());
        Assert.Equal(1, second.Read("fishing").Revision);
        Assert.Equal("""{"spent":1}""", second.Read("fishing").Data.ToJsonString());
    }

    [Fact]
    public void A_save_based_on_an_old_revision_is_refused_and_returns_the_current_section()
    {
        ProgressStore store = OpenStore();
        store.TrySave("fishing", 0, Data("spent", 1), out _);
        store.TrySave("fishing", 1, Data("spent", 2), out _);

        bool isSaved = store.TrySave("fishing", 1, Data("spent", 9), out ProgressSection current);

        Assert.False(isSaved);
        Assert.Equal(2, current.Revision);
        Assert.Equal("""{"spent":2}""", current.Data.ToJsonString());
        Assert.Equal("""{"spent":2}""", store.Read("fishing").Data.ToJsonString());
    }

    [Fact]
    public void Changing_a_section_that_was_read_or_saved_changes_nothing_in_the_store()
    {
        ProgressStore store = OpenStore();
        JsonObject saved = Data("spent", 1);
        store.TrySave("fishing", 0, saved, out _);

        saved["spent"] = 7;
        store.Read("fishing").Data["spent"] = 8;

        Assert.Equal("""{"spent":1}""", store.Read("fishing").Data.ToJsonString());
    }

    [Fact]
    public void Sections_this_version_does_not_know_survive_a_save_untouched()
    {
        File.WriteAllText(
            ProgressPath,
            """{ "schemaVersion": 1, "piano": { "revision": 41, "scores": [ 1.50, "a" ] }, "note": "kept" }""");

        using (ProgressStore store = OpenStore())
        {
            store.TrySave("typing", 0, Data("total", 1), out _);
        }

        JsonObject written = Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(ProgressPath)));
        Assert.Equal("""{"revision":41,"scores":[1.50,"a"]}""", written["piano"]?.ToJsonString());
        Assert.Equal("\"kept\"", written["note"]?.ToJsonString());
    }

    [Theory]
    [InlineData("\"7\"")]
    [InlineData("-2")]
    [InlineData("1e400")]
    [InlineData("2.5")]
    [InlineData("null")]
    public void A_revision_that_is_not_a_count_reads_as_zero(string revision)
    {
        File.WriteAllText(
            ProgressPath,
            "{ \"schemaVersion\": 1, \"typing\": { \"revision\": " + revision + " } }");

        ProgressStore store = OpenStore();

        Assert.Equal(0, store.Read("typing").Revision);
        Assert.True(store.TrySave("typing", 0, Data("total", 1), out ProgressSection current));
        Assert.Equal(1, current.Revision);
    }

    [Fact]
    public void The_largest_revision_does_not_wrap_around()
    {
        File.WriteAllText(
            ProgressPath,
            """{ "schemaVersion": 1, "typing": { "revision": 9223372036854775807 } }""");
        ProgressStore store = OpenStore();

        store.TrySave("typing", long.MaxValue, Data("total", 1), out ProgressSection current);

        Assert.Equal(long.MaxValue, current.Revision);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{ \"schemaVersion\": 1, \"typing\": { \"total\": 1, \"total\": 2 } }")]
    [InlineData("{ \"schemaVersion\": 1, \"piano\": { \"title\": \"\\ud800\" } }")]
    [InlineData("{ \"schemaVersion\": 1, \"piano\": { \"\\udfff\": 1 } }")]
    public void A_damaged_file_is_set_aside_and_the_backup_is_loaded(string damaged)
    {
        SaveTwice();
        File.WriteAllText(ProgressPath, damaged);

        ProgressStore store = OpenStore();

        Assert.Equal(FileLoadOutcome.RestoredFromBackup, store.LoadOutcome);
        Assert.Equal(1, store.Read("typing").Revision);
        Assert.Equal(damaged, File.ReadAllText(_dataRoot.File("progress.json.corrupt")));
    }

    [Fact]
    public void A_file_from_a_newer_version_is_never_overwritten()
    {
        const string newer = """{ "schemaVersion": 2, "typing": { "revision": 9 } }""";
        File.WriteAllText(ProgressPath, newer);

        using (ProgressStore store = OpenStore())
        {
            Assert.Equal(FileLoadOutcome.NewerVersion, store.LoadOutcome);
            store.TrySave("typing", 0, Data("total", 1), out _);
        }

        Assert.Equal(newer, File.ReadAllText(ProgressPath));
        Assert.False(File.Exists(BackupPath));
    }

    private void SaveTwice()
    {
        for (int revision = 0; revision < 2; revision++)
        {
            using ProgressStore store = OpenStore();
            store.TrySave("typing", revision, Data("total", revision), out _);
        }
    }

    private ProgressStore OpenStore() => new(_dataRoot.Path, new ManualDebounceScheduler());

    private static JsonObject Data(string name, int value) => new() { [name] = value };
}
