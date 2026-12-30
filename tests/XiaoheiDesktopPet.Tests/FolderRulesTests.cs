using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

/// <summary>
/// Holds the feature folders of the pet to the rules of ADR 0011.
/// </summary>
public sealed class FolderRulesTests
{
    private static readonly string Project =
        Path.Combine(RepositoryPathLocator.FindRepoRoot(), "src", "XiaoheiDesktopPet");

    // ponytail: reads the text, so a type written as Theme.PawIcon without a using is missed; use Roslyn if that spreads.
    private static readonly Regex UsedFolder = new(@"\bXiaoheiDesktopPet\.(\w+)", RegexOptions.Compiled);

    private const string PackSource = "(CharacterPackManager|CharacterSkinRegistry)";

    private static readonly Regex MadePackSource = new($@"\bnew {PackSource}\(|\b{PackSource} \w+ = new\(");

    // A static field or property, which anything could look up. A static method may take one as a parameter.
    private static readonly Regex SharedPackSource = new($@"\bstatic\b[^(\r\n]*\b{PackSource}\b");

    private static readonly string[] Folders = Directory.GetDirectories(Project)
        .Select(folder => Path.GetFileName(folder))
        .Where(folder => folder is not ("bin" or "obj"))
        .ToArray();

    [Fact]
    public void Every_file_has_the_namespace_of_its_folder()
    {
        string[] strays = Folders
            .SelectMany(folder => Sources(folder)
                .Where(source => !source.Text.Contains($"\nnamespace XiaoheiDesktopPet.{folder};"))
                .Select(source => source.Name))
            .ToArray();

        Assert.Empty(strays);
    }

    [Theory]
    [InlineData("Platform")]
    [InlineData("World", "Platform", "Characters", "Audio", "Settings")]
    public void A_low_folder_uses_only_what_is_below_it(string folder, params string[] allowed)
    {
        Assert.DoesNotContain(Uses(folder), use => !allowed.Contains(use.Folder));
    }

    [Fact]
    public void Only_the_runtime_uses_the_settings_window()
    {
        Assert.DoesNotContain(
            Folders.Where(folder => folder != "Runtime").SelectMany(Uses),
            use => use.Folder == "SettingsUi");
    }

    [Fact]
    public void Only_characters_and_the_runtime_make_the_source_of_character_packs()
    {
        IEnumerable<string> makers = Folders
            .Where(folder => folder is not ("Characters" or "Runtime"))
            .SelectMany(Sources)
            .Where(source => MadePackSource.IsMatch(source.Text))
            .Select(source => source.Name);

        Assert.Empty(makers);
    }

    [Fact]
    public void The_source_of_character_packs_is_handed_over_and_never_shared_as_a_static()
    {
        IEnumerable<string> shared = Folders
            .SelectMany(Sources)
            .Where(source => SharedPackSource.IsMatch(source.Text))
            .Select(source => source.Name);

        Assert.Empty(shared);
    }

    private static IEnumerable<(string File, string Folder)> Uses(string folder) => Sources(folder)
        .SelectMany(source => UsedFolder.Matches(source.Text)
            .Select(match => (source.Name, match.Groups[1].Value)))
        .Where(use => (use.Value != folder) && Folders.Contains(use.Value))
        .Distinct();

    private static IEnumerable<(string Name, string Text)> Sources(string folder) => Directory
        .GetFiles(Path.Combine(Project, folder), "*.cs", SearchOption.AllDirectories)
        .Select(file => (Path.GetRelativePath(Project, file), "\n" + File.ReadAllText(file)));
}
