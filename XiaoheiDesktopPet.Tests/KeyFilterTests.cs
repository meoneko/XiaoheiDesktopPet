using System.Linq;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class KeyFilterTests
{
    private const int KeyA = 0x41;
    private const int KeyB = 0x42;

    private readonly KeyFilter _filter = new();

    [Fact]
    public void A_normal_press_keeps_its_key_code()
    {
        Assert.Equal(KeyA, Down(KeyA, InputLevel.Normal));
    }

    [Fact]
    public void Anonymous_typing_turns_every_key_into_the_same_neutral_key()
    {
        int?[] keys = new[] { KeyA, KeyB, 0x0D, 0x31 }.Select(key => Down(key, InputLevel.Anonymous)).ToArray();

        Assert.All(keys, key => Assert.Equal(KeyFilter.NeutralKey, key));
    }

    [Theory]
    [InlineData(InputLevel.Shield)]
    [InlineData(InputLevel.Off)]
    public void No_key_passes_the_shield_or_off(InputLevel level)
    {
        Assert.Null(Down(KeyA, level));
    }

    [Fact]
    public void A_held_key_passes_once_until_it_is_released()
    {
        Assert.NotNull(Down(KeyA, InputLevel.Normal));
        Assert.Null(Down(KeyA, InputLevel.Normal));
        Assert.Null(_filter.Press(new KeyStroke(KeyA, IsDown: false, Window: 0), InputLevel.Normal));
        Assert.NotNull(Down(KeyA, InputLevel.Normal));
    }

    [Theory]
    [InlineData(0x10)]
    [InlineData(0x11)]
    [InlineData(0x12)]
    [InlineData(0xA0)]
    [InlineData(0xA5)]
    [InlineData(0x5B)]
    [InlineData(0x5C)]
    public void A_modifier_alone_does_not_pass(int key)
    {
        Assert.Null(Down(key, InputLevel.Normal));
        Assert.Null(Down(key, InputLevel.Anonymous));
    }

    [Fact]
    public void Reset_releases_held_keys_so_the_next_press_is_not_swallowed()
    {
        Down(KeyA, InputLevel.Normal);

        _filter.Reset();

        Assert.NotNull(Down(KeyA, InputLevel.Normal));
    }

    private int? Down(int key, InputLevel level) => _filter.Press(new KeyStroke(key, IsDown: true, Window: 0), level);
}
