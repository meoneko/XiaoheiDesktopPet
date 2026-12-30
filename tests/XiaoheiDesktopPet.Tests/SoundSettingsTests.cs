using System;
using System.IO;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class SoundSettingsTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();
    private readonly ManualDebounceScheduler _scheduler = new();

    private string SettingsPath => _dataRoot.File("settings.json");

    public void Dispose()
    {
        _scheduler.Dispose();
        _dataRoot.Dispose();
    }

    [Fact]
    public void Every_channel_starts_at_full_volume_and_audible()
    {
        PetSettings settings = OpenStore().Current;

        Assert.Equal(new SoundLevel(100, false), settings.TypingSound);
        Assert.Equal(new SoundLevel(100, false), settings.EffectsSound);
        Assert.Equal(new SoundLevel(100, false), settings.AlertSound);
    }

    [Fact]
    public void Volume_and_mute_of_each_channel_survive_a_restart()
    {
        SettingsStore store = OpenStore();

        store.Update(settings => settings with
        {
            TypingSound = new SoundLevel(10, true),
            EffectsSound = new SoundLevel(55, false),
            AlertSound = new SoundLevel(0, true)
        });
        store.Dispose();

        PetSettings reloaded = OpenStore().Current;
        Assert.Equal(new SoundLevel(10, true), reloaded.TypingSound);
        Assert.Equal(new SoundLevel(55, false), reloaded.EffectsSound);
        Assert.Equal(new SoundLevel(0, true), reloaded.AlertSound);
        string saved = File.ReadAllText(SettingsPath);
        Assert.Contains("\"typingVolume\": 10", saved);
        Assert.Contains("\"alertMuted\": true", saved);
    }

    [Fact]
    public void The_old_single_mute_silences_typing_and_effects_but_not_alerts()
    {
        File.WriteAllText(SettingsPath, """{ "schemaVersion": 1, "muted": true }""");

        PetSettings settings = OpenStore().Current;

        Assert.True(settings.TypingSound.Muted);
        Assert.True(settings.EffectsSound.Muted);
        Assert.False(settings.AlertSound.Muted);
        Assert.Equal(100, settings.TypingSound.Volume);
    }

    [Fact]
    public void Once_saved_per_channel_the_old_mute_is_gone()
    {
        File.WriteAllText(SettingsPath, """{ "schemaVersion": 1, "muted": true }""");
        SettingsStore store = OpenStore();

        store.Update(settings => settings with { TypingSound = settings.TypingSound with { Muted = false } });
        store.Dispose();

        PetSettings reloaded = OpenStore().Current;
        Assert.False(reloaded.TypingSound.Muted);
        Assert.True(reloaded.EffectsSound.Muted);
        Assert.DoesNotContain("\"muted\"", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void Channel_values_win_over_the_old_mute()
    {
        File.WriteAllText(
            SettingsPath, """{ "schemaVersion": 1, "muted": true, "typingMuted": false, "alertMuted": true }""");

        PetSettings settings = OpenStore().Current;

        Assert.False(settings.TypingSound.Muted);
        Assert.True(settings.EffectsSound.Muted);
        Assert.True(settings.AlertSound.Muted);
    }

    [Fact]
    public void Values_out_of_range_or_of_the_wrong_type_fall_back()
    {
        File.WriteAllText(
            SettingsPath,
            """
            {
              "schemaVersion": 1,
              "typingVolume": 500,
              "typingMuted": "yes",
              "effectsVolume": -5,
              "effectsMuted": 1,
              "alertVolume": "loud",
              "alertMuted": null
            }
            """);

        PetSettings settings = OpenStore().Current;

        Assert.Equal(new SoundLevel(100, false), settings.TypingSound);
        Assert.Equal(new SoundLevel(0, false), settings.EffectsSound);
        Assert.Equal(new SoundLevel(100, false), settings.AlertSound);
    }

    [Fact]
    public void Muting_typing_and_effects_together_keeps_their_volumes_and_leaves_alerts_alone()
    {
        var settings = new PetSettings { TypingSound = new SoundLevel(40), AlertSound = new SoundLevel(70) };

        PetSettings muted = settings.WithTypingAndEffectsMuted(true);

        Assert.True(muted.TypingAndEffectsMuted);
        Assert.Equal(new SoundLevel(70), muted.AlertSound);
        Assert.Equal(settings, muted.WithTypingAndEffectsMuted(false));
        Assert.False((settings with { TypingSound = new SoundLevel(40, true) }).TypingAndEffectsMuted);
    }

    private SettingsStore OpenStore() => new(_dataRoot.Path, _scheduler);
}
