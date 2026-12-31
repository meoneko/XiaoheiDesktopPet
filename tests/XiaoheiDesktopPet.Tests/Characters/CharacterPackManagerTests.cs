using System;
using System.IO;
using System.Linq;
using System.Threading;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Platform;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Seam 2 headless tests for dynamic discovery, single-pack RAM eviction,
/// DecodePixelHeight capping, debounced hot-reload, and invalid-pack fallback.
/// </summary>
public sealed class CharacterPackManagerTests : IDisposable
{
    private readonly string _tempRoot;

    public CharacterPackManagerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-seam2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup errors on Windows file handles.
        }
    }

    // The pet asks for its pack on every frame, and a copy of the repository has none for the default skin.
    [Fact]
    public void A_pack_that_is_missing_is_looked_for_again_only_after_its_folder_changes()
    {
        string pack = Path.Combine(_tempRoot, "xiaohei");
        Directory.CreateDirectory(pack);
        using var scheduler = new ManualDebounceScheduler();
        using var manager = new CharacterPackManager(_tempRoot, debounceScheduler: scheduler);
        manager.StartWatching();
        Assert.Null(manager.GetPack("xiaohei"));

        TestPngFactory.WriteSolidPng(Path.Combine(pack, "main_idle.png"), 64, 64);

        Assert.Null(manager.GetPack("xiaohei"));
        Assert.True(scheduler.WaitForSchedule(TimeSpan.FromSeconds(5)));
        scheduler.Flush();
        Assert.NotNull(manager.GetPack("xiaohei"));
    }

    [Fact]
    public void A_missing_pack_is_looked_for_again_after_a_while_even_without_a_change()
    {
        string pack = Path.Combine(_tempRoot, "xiaohei");
        Directory.CreateDirectory(pack);
        var time = new FakeTimeProvider();
        using var scheduler = new ManualDebounceScheduler();
        using var manager = new CharacterPackManager(_tempRoot, debounceScheduler: scheduler, time: time);
        manager.StartWatching();
        Assert.Null(manager.GetPack("xiaohei"));
        TestPngFactory.WriteSolidPng(Path.Combine(pack, "main_idle.png"), 64, 64);
        Assert.Null(manager.GetPack("xiaohei"));

        time.Advance(TimeSpan.FromSeconds(6));

        Assert.NotNull(manager.GetPack("xiaohei"));
    }

    [Fact]
    public void An_export_in_progress_is_no_character()
    {
        string staging = Path.Combine(_tempRoot, ".staging_xiaohei_1_backup");
        Directory.CreateDirectory(staging);
        TestPngFactory.WriteSolidPng(Path.Combine(staging, "main_idle.png"), 64, 64);
        using var manager = new CharacterPackManager(_tempRoot);

        Assert.Empty(manager.DiscoverPacks());
    }

    [Fact]
    public void A_pack_read_while_half_written_is_loaded_at_the_next_change()
    {
        string pack = Path.Combine(_tempRoot, "xiaohei");
        Directory.CreateDirectory(pack);
        TestPngFactory.WriteSolidPng(Path.Combine(pack, "main_idle.png"), 64, 64);
        using var scheduler = new ManualDebounceScheduler();
        using var manager = new CharacterPackManager(_tempRoot, debounceScheduler: scheduler);
        manager.StartWatching();
        Assert.NotNull(manager.GetPack("xiaohei"));
        CharacterSpritePack? reloaded = null;
        manager.ActivePackReloaded += (_, args) => reloaded = args.Pack;

        foreach (string rig in new[] { "{", "{}" })
        {
            File.WriteAllText(Path.Combine(pack, "rig.json"), rig);
            Assert.True(scheduler.WaitForSchedule(TimeSpan.FromSeconds(5)));
            scheduler.Flush();
        }

        Assert.NotNull(reloaded);
    }

    [Fact]
    public void Dropping_new_valid_character_pack_makes_it_discoverable_and_selectable_in_skin_registry()
    {
        using var manager = new CharacterPackManager(_tempRoot);
        var registry = new CharacterSkinRegistry(manager);

        Assert.DoesNotContain(registry.Skins, s => s.Id == "capybara");

        string packDir = Path.Combine(_tempRoot, "capybara");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 64, 64);
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "capybara",
                DisplayName = "Capybara (Ghibli)",
                BadgeColorHex = "#C68B59"
            }));

        var discovered = manager.DiscoverPacks();
        registry.Refresh();

        Assert.Single(discovered);
        Assert.Equal("capybara", discovered[0].CharacterId);
        Assert.Equal("Capybara (Ghibli)", discovered[0].DisplayName);
        Assert.Equal("#C68B59", discovered[0].BadgeColorHex);

        var capybaraSkin = registry.Skins.FirstOrDefault(s => s.Id == "capybara");
        Assert.NotNull(capybaraSkin);
        Assert.Equal("Capybara (Ghibli)", capybaraSkin.Name);
        Assert.Equal("#C68B59", capybaraSkin.BadgeColorHex);
    }

    [Fact]
    public void Switching_active_character_evicts_previous_pack_from_cache()
    {
        TestPngFactory.WriteSolidPng(Path.Combine(_tempRoot, "alpha", "main_idle.png"), 64, 64);
        TestPngFactory.WriteSolidPng(Path.Combine(_tempRoot, "beta", "main_idle.png"), 64, 64);

        using var manager = new CharacterPackManager(_tempRoot);

        Assert.Equal(0, manager.ResidentPackCount);
        Assert.Null(manager.ActivePackId);

        CharacterSpritePack? alphaFirst = manager.GetPack("alpha");
        Assert.NotNull(alphaFirst);
        Assert.Equal(1, manager.ResidentPackCount);
        Assert.Equal("alpha", manager.ActivePackId);

        CharacterSpritePack? alphaCached = manager.GetPack("alpha");
        Assert.Same(alphaFirst, alphaCached);
        Assert.Equal(1, manager.ResidentPackCount);

        CharacterSpritePack? betaPack = manager.GetPack("beta");
        Assert.NotNull(betaPack);
        Assert.Equal("beta", betaPack.SkinId);
        Assert.Equal(1, manager.ResidentPackCount);
        Assert.Equal("beta", manager.ActivePackId);

        CharacterSpritePack? missingPack = manager.GetPack("nonexistent");
        Assert.Null(missingPack);
        Assert.Equal(0, manager.ResidentPackCount);
        Assert.Null(manager.ActivePackId);
    }

    [Fact]
    public void Loaded_bitmaps_respect_configured_decode_pixel_height_cap()
    {
        string packDir = Path.Combine(_tempRoot, "hires");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 512, 600);
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "mini_idle.png"), 64, 80);
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "walk_sheet.png"), 800, 400);
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "hires",
                DisplayName = "HiRes Cat",
                WalkSheet = new WalkSheetConfig
                {
                    File = "walk_sheet.png",
                    FrameCount = 4,
                    FrameWidth = 200,
                    FrameHeight = 400
                }
            }));

        const int decodeCap = 128;
        using var manager = new CharacterPackManager(_tempRoot, maxDecodePixelHeight: decodeCap);

        CharacterSpritePack? pack = manager.GetPack("hires");
        Assert.NotNull(pack);
        Assert.NotNull(pack.MainIdle);
        Assert.NotNull(pack.MiniIdle);
        Assert.NotNull(pack.WalkSheetBitmap);

        Assert.Equal(decodeCap, pack.MainIdle.PixelHeight);
        Assert.True(pack.MainIdle.IsFrozen);

        Assert.Equal(decodeCap, pack.WalkSheetBitmap.PixelHeight);
        Assert.True(pack.WalkSheetBitmap.IsFrozen);

        // Smaller sprites should retain native height rather than upscaling.
        Assert.Equal(80, pack.MiniIdle.PixelHeight);
        Assert.True(pack.MiniIdle.IsFrozen);
    }

    [Fact]
    public void Modifying_rig_or_anim_json_triggers_debounced_hot_reload_of_active_character()
    {
        string packDir = Path.Combine(_tempRoot, "xiaohei");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 64, 64);
        File.WriteAllText(
            Path.Combine(packDir, "rig.json"),
            CharacterPackJsonSerializer.SerializeRig(new CharacterRigConfig
            {
                MainLeftEyeX = 0.24
            }));
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "xiaohei",
                DisplayName = "Tiểu Hắc V1"
            }));

        using var scheduler = new ManualDebounceScheduler();
        using var manager = new CharacterPackManager(
            _tempRoot,
            debounceDelay: TimeSpan.FromMilliseconds(200),
            debounceScheduler: scheduler);

        CharacterSpritePack? initial = manager.GetPack("xiaohei");
        Assert.NotNull(initial);
        Assert.Equal(0.24, initial.Rig.MainLeftEyeX, precision: 4);
        Assert.Equal("Tiểu Hắc V1", initial.Animation?.DisplayName);

        int reloadCount = 0;
        CharacterPackReloadedEventArgs? lastReload = null;
        manager.ActivePackReloaded += (_, args) =>
        {
            reloadCount++;
            lastReload = args;
        };

        manager.StartWatching();

        // Write both rig.json and anim.json in rapid succession.
        File.WriteAllText(
            Path.Combine(packDir, "rig.json"),
            CharacterPackJsonSerializer.SerializeRig(new CharacterRigConfig
            {
                MainLeftEyeX = 0.31
            }));
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "xiaohei",
                DisplayName = "Tiểu Hắc V2"
            }));

        Assert.True(scheduler.WaitForSchedule(TimeSpan.FromSeconds(5)));
        Assert.Equal(TimeSpan.FromMilliseconds(200), scheduler.LastDelay);

        // Before debounce fires, no reload event has been raised.
        Assert.Equal(0, reloadCount);

        scheduler.Flush();

        Assert.Equal(1, reloadCount);
        Assert.NotNull(lastReload);
        Assert.Equal("xiaohei", lastReload.CharacterId);
        Assert.NotNull(lastReload.Pack);
        Assert.Equal(0.31, lastReload.Pack.Rig.MainLeftEyeX, precision: 4);
        Assert.Equal("Tiểu Hắc V2", lastReload.Pack.Animation?.DisplayName);
        Assert.Same(lastReload.Pack, manager.GetPack("xiaohei"));
    }

    // Windows drops every waiting change when more arrive than its buffer holds, as in an export to a busy computer.
    [Fact]
    public void Changes_lost_to_a_full_watcher_buffer_still_reload_the_pack()
    {
        using var scheduler = new HeldDebounceScheduler();
        using var manager = new CharacterPackManager(_tempRoot, debounceScheduler: scheduler);
        manager.StartWatching();

        // The first change holds the watcher, so the ones after it pile up until the buffer overflows.
        File.WriteAllText(Path.Combine(_tempRoot, "rig.json"), "{}");
        Assert.True(scheduler.Held.Wait(TimeSpan.FromSeconds(5)));
        for (int i = 0; i < 1000; i++)
        {
            // Not a pack file, so only the overflow itself can ask for the second reload.
            File.WriteAllText(Path.Combine(_tempRoot, $"not-a-pack-file-with-a-long-name-{i:D6}.tmp"), string.Empty);
        }

        scheduler.Release.Set();

        Assert.True(scheduler.ScheduledAgain.Wait(TimeSpan.FromSeconds(5)));
    }

    private sealed class HeldDebounceScheduler : IDebounceScheduler
    {
        private int _count;

        public ManualResetEventSlim Held { get; } = new(false);
        public ManualResetEventSlim Release { get; } = new(false);
        public ManualResetEventSlim ScheduledAgain { get; } = new(false);

        public void Schedule(TimeSpan delay, Action callback)
        {
            if (Interlocked.Increment(ref _count) == 1)
            {
                Held.Set();
                Release.Wait(TimeSpan.FromSeconds(30));
                return;
            }

            ScheduledAgain.Set();
        }

        public void Dispose()
        {
            Release.Set();
        }
    }

    [Fact]
    public void Real_timer_debounce_coalesces_rapid_edits_and_fires_hot_reload()
    {
        string packDir = Path.Combine(_tempRoot, "ginger");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 64, 64);
        File.WriteAllText(
            Path.Combine(packDir, "rig.json"),
            CharacterPackJsonSerializer.SerializeRig(new CharacterRigConfig
            {
                NeckPivotY = 0.55
            }));

        using var manager = new CharacterPackManager(
            _tempRoot,
            debounceDelay: TimeSpan.FromMilliseconds(80));

        Assert.NotNull(manager.GetPack("ginger"));

        using var reloadedSignal = new ManualResetEventSlim(false);
        CharacterSpritePack? reloadedPack = null;
        manager.ActivePackReloaded += (_, args) =>
        {
            reloadedPack = args.Pack;
            reloadedSignal.Set();
        };

        manager.StartWatching();

        File.WriteAllText(
            Path.Combine(packDir, "rig.json"),
            CharacterPackJsonSerializer.SerializeRig(new CharacterRigConfig
            {
                NeckPivotY = 0.62
            }));

        Assert.True(reloadedSignal.Wait(TimeSpan.FromSeconds(5)));
        Assert.NotNull(reloadedPack);
        Assert.Equal(0.62, reloadedPack.Rig.NeckPivotY, precision: 4);
    }

    [Fact]
    public void Missing_or_malformed_packs_fall_back_gracefully_without_throwing()
    {
        // Empty folder
        Directory.CreateDirectory(Path.Combine(_tempRoot, "empty_pack"));

        // Malformed rig.json
        string brokenRigDir = Path.Combine(_tempRoot, "broken_rig");
        TestPngFactory.WriteSolidPng(Path.Combine(brokenRigDir, "main_idle.png"), 64, 64);
        File.WriteAllText(Path.Combine(brokenRigDir, "rig.json"), "{ not valid json");

        // Malformed anim.json
        string brokenAnimDir = Path.Combine(_tempRoot, "broken_anim");
        TestPngFactory.WriteSolidPng(Path.Combine(brokenAnimDir, "main_idle.png"), 64, 64);
        File.WriteAllText(Path.Combine(brokenAnimDir, "anim.json"), "{ not valid json");

        // Corrupted PNG bytes
        string corruptPngDir = Path.Combine(_tempRoot, "corrupt_png");
        Directory.CreateDirectory(corruptPngDir);
        File.WriteAllBytes(Path.Combine(corruptPngDir, "main_idle.png"), new byte[] { 1, 2, 3, 4, 5 });

        using var manager = new CharacterPackManager(_tempRoot);

        Assert.Null(manager.GetPack("does_not_exist"));
        Assert.Null(manager.GetPack("empty_pack"));
        Assert.Null(manager.GetPack("broken_rig"));
        Assert.Null(manager.GetPack("broken_anim"));
        Assert.Null(manager.GetPack("corrupt_png"));
        Assert.Equal(0, manager.ResidentPackCount);

        var discovered = manager.DiscoverPacks();
        Assert.DoesNotContain(discovered, p => p.CharacterId == "empty_pack");
        Assert.DoesNotContain(discovered, p => p.CharacterId == "broken_rig");
        Assert.DoesNotContain(discovered, p => p.CharacterId == "broken_anim");
        Assert.DoesNotContain(discovered, p => p.CharacterId == "corrupt_png");
    }

    [Fact]
    public void Built_in_skin_keeps_vector_fallback_and_enriches_display_name_when_pack_present()
    {
        string packDir = Path.Combine(_tempRoot, "xiaohei");
        TestPngFactory.WriteSolidPng(Path.Combine(packDir, "main_idle.png"), 64, 64);
        File.WriteAllText(
            Path.Combine(packDir, "anim.json"),
            CharacterPackJsonSerializer.SerializeAnimation(new CharacterAnimationConfig
            {
                CharacterId = "xiaohei",
                DisplayName = "Tiểu Hắc (Ghibli)",
                BadgeColorHex = "#1E1D23"
            }));

        using var manager = new CharacterPackManager(_tempRoot);
        var registry = new CharacterSkinRegistry(manager);

        PetSkin builtInXiaohei = PetSkin.BuiltInSkins.First(s => s.Id == "xiaohei");
        PetSkin? resolvedXiaohei = registry.Skins.FirstOrDefault(s => s.Id == "xiaohei");

        Assert.NotNull(resolvedXiaohei);
        Assert.Equal("Tiểu Hắc (Ghibli)", resolvedXiaohei.Name);
        Assert.Equal(builtInXiaohei.BodyColor, resolvedXiaohei.BodyColor);
        Assert.True(registry.Skins.Count >= PetSkin.BuiltInSkins.Count);
    }

    [Theory]
    [InlineData("bin/Debug/net10.0-windows")]
    [InlineData("bin/Release/net10.0-windows/win-x64/publish")]
    public void The_characters_folder_prefers_workspace_assets_over_bin_output_copy_for_live_hot_reload(string output)
    {
        string workspaceRoot = Path.Combine(_tempRoot, "dev_repo");
        string workspaceChars = Path.Combine(workspaceRoot, "Assets", "Characters");
        string binDir = Path.Combine(workspaceRoot, "src", "XiaoheiDesktopPet", output);
        string binChars = Path.Combine(binDir, "Assets", "Characters");
        Directory.CreateDirectory(workspaceChars);
        Directory.CreateDirectory(binChars);
        File.WriteAllText(Path.Combine(workspaceRoot, "XiaoheiDesktopPet.sln"), string.Empty);

        string resolvedDev = CharactersFolder.Resolve(binDir, binDir);
        Assert.Equal(Path.GetFullPath(workspaceChars), Path.GetFullPath(resolvedDev));

        string standaloneDir = Path.Combine(_tempRoot, "published_app");
        string standaloneChars = Path.Combine(standaloneDir, "Assets", "Characters");
        Directory.CreateDirectory(standaloneChars);

        string resolvedStandalone = CharactersFolder.Resolve(standaloneDir, _tempRoot);
        Assert.Equal(Path.GetFullPath(standaloneChars), Path.GetFullPath(resolvedStandalone));
    }
}
