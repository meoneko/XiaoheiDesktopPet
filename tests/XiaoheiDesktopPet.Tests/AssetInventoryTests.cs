using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AssetInventoryTests
{
    private static readonly string[] ShippedProjects =
    {
        "src/XiaoheiDesktopPet/XiaoheiDesktopPet.csproj",
        "src/XiaoheiDesktopPet.Contracts/XiaoheiDesktopPet.Contracts.csproj",
        "src/XiaoheiDesktopPet.DeskStage/XiaoheiDesktopPet.DeskStage.csproj",
        "src/XiaoheiPetStudio/XiaoheiPetStudio.csproj",
        "src/XiaoheiPetStudio.Core/XiaoheiPetStudio.Core.csproj",
        "src/XiaoheiPetStudio.Host/XiaoheiPetStudio.Host.csproj"
    };

    [Fact]
    public void Every_source_of_bundled_content_has_a_row_in_the_inventory()
    {
        string[] files = new[] { "Assets", "src/DeskStage.Web/src", "src/DeskStage.Web/kurocat/src" }
            .SelectMany(DeskStageFiles.Under)
            .Append("src/DeskStage.Web/index.html")
            .ToArray();

        AssertListed(files);
    }

    [Fact]
    public void Every_bundled_package_has_a_row_and_a_notice()
    {
        using JsonDocument page = JsonDocument.Parse(Read("src/DeskStage.Web/package.json"));
        string[] npm = page.RootElement.GetProperty("dependencies").EnumerateObject()
            .Select(package => package.Name)
            .ToArray();
        string[] nuget = ShippedProjects
            .SelectMany(project => XDocument.Parse(Read(project)).Descendants("PackageReference"))
            .Select(reference => (string?)reference.Attribute("Include") ?? string.Empty)
            .ToArray();

        Assert.NotEmpty(npm);
        Assert.NotEmpty(nuget);
        AssertListed(npm.Select(name => $"npm:{name}").Concat(nuget.Select(name => $"nuget:{name}")));
        string notices = Read("THIRD_PARTY_NOTICES.md");
        Assert.All(npm.Concat(nuget), name => Assert.Contains($"## {name}", notices));
    }

    [Fact]
    public void Every_wardrobe_item_has_a_row_in_the_inventory()
    {
        AssertListed(WardrobeCatalog.Items.Select(item => $"wardrobe:{item.Id}"));
    }

    [BuiltPageFact]
    public void Every_built_file_has_a_row_in_the_inventory()
    {
        AssertListed(DeskStageFiles.Under("src/DeskStage.Web/dist"));
    }

    // A row starts with its files in backticks; * stands for part of a name and ** for any folders.
    private static void AssertListed(IEnumerable<string> entries)
    {
        Regex[] rows = Read("ASSET_INVENTORY.md")
            .Split('\n')
            .Where(line => line.StartsWith("| `"))
            .SelectMany(line => Regex.Matches(line.Split('|')[1], "`([^`]+)`"))
            .Select(match => new Regex("^" + Regex.Escape(match.Groups[1].Value)
                .Replace(@"\*\*", ".+")
                .Replace(@"\*", "[^/]+") + "$"))
            .ToArray();

        string[] unlisted = entries.Where(entry => !rows.Any(row => row.IsMatch(entry))).ToArray();

        Assert.True(unlisted.Length == 0, "No row in ASSET_INVENTORY.md:\n" + string.Join("\n", unlisted));
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(DeskStageFiles.Root, file));
}
