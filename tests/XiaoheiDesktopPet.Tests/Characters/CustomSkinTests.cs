using System.Linq;
using XiaoheiDesktopPet.Characters;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CustomSkinTests
{
    [Fact]
    public void A_custom_skin_without_an_id_is_left_out_and_the_others_stay()
    {
        const string json = """
            [
                { "id": null, "name": "Không id" },
                { "id": " ", "name": "Id trống" },
                null,
                { "id": "mun", "name": null, "bodyColor": null }
            ]
            """;

        Assert.Equal(new[] { ("mun", "mun") }, SkinLoader.Parse(json).Select(skin => (skin.Id, skin.Name)));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("{}")]
    public void A_file_that_holds_no_list_of_skins_gives_none(string json)
    {
        Assert.Empty(SkinLoader.Parse(json));
    }
}
