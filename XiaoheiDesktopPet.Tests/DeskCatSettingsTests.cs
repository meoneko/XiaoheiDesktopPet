using System;
using System.IO;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskCatSettingsTests : IDisposable
{
    private readonly TemporaryDirectory _dataRoot = new();

    public void Dispose() => _dataRoot.Dispose();

    [Theory]
    [InlineData("xiaohei", "calico")]
    [InlineData("calico", "xiaohei")]
    [InlineData("Calico", "xiaohei")]
    [InlineData("snow", "xiaohei")]
    public void Before_a_choice_the_desk_cat_is_one_the_2d_pet_is_not_showing(string skinId, string cat)
    {
        Assert.Equal(cat, new PetSettings { SkinId = skinId }.DeskCatId);
    }

    [Fact]
    public void A_chosen_desk_cat_survives_a_restart_and_a_change_of_2d_skin()
    {
        using (SettingsStore store = Open())
        {
            store.Update(settings => settings with { DeskCat = DeskCats.Xiaohei });
        }

        using SettingsStore reopened = Open();
        reopened.Update(settings => settings with { SkinId = "xiaohei" });

        Assert.Equal("xiaohei", reopened.Current.DeskCatId);
    }

    [Theory]
    [InlineData("""{"version":1,"deskCat":"ragdoll"}""")]
    [InlineData("""{"version":1,"deskCat":3}""")]
    public void An_unknown_saved_desk_cat_counts_as_no_choice(string document)
    {
        File.WriteAllText(_dataRoot.File("settings.json"), document);

        using SettingsStore store = Open();

        Assert.Null(store.Current.DeskCat);
        Assert.Equal("calico", store.Current.DeskCatId);
    }

    private SettingsStore Open() => new(_dataRoot.Path, new ManualDebounceScheduler());
}
