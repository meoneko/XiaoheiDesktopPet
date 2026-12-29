using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class EmojiFreeSourceTests
{
    private static readonly string[] ScannedExtensions =
        { ".cs", ".xaml", ".resx", ".json", ".csproj", ".manifest", ".txt", ".svg", ".html", ".js", ".ts", ".css" };

    [Fact]
    public void Desktop_pet_source_and_bundled_files_contain_no_emoji()
    {
        string repoRoot = RepositoryPathLocator.FindRepoRoot();
        string[] files = EnumeratePetFiles(repoRoot).ToArray();

        string[] offenders = files
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(entry => EmojiScanner.ContainsEmoji(entry.line))
            .Select(entry => $"{Path.GetRelativePath(repoRoot, entry.file)}:{entry.number}: {entry.line.Trim()}")
            .ToArray();

        Assert.Contains(files, file => file.EndsWith("TrayIconService.cs", StringComparison.Ordinal));
        Assert.True(offenders.Length == 0, "Emoji found:\n" + string.Join("\n", offenders));
    }

    [Theory]
    [InlineData("\"\U0001F3A8 Skin\"")]
    [InlineData("\"\u2728 Tricks\"")]
    [InlineData("\"\u2715 Exit\"")]
    [InlineData("\"\u2328 Typing\"")]
    [InlineData("\"\u2B06 Up\"")]
    [InlineData("\"\u25B6 Play\"")]
    [InlineData("\"Up \u2194\uFE0F\"")]
    [InlineData(@"""\u2728""")]
    [InlineData(@"""\uD83C\uDFA8""")]
    [InlineData(@"""\uD83D""")]
    [InlineData(@"""\U0001F43E""")]
    [InlineData(@"""\x2764""")]
    [InlineData("<Button Content=\"&#x2728;\" />")]
    [InlineData("<value>&#127912;</value>")]
    public void Emoji_scan_detects_pictographs_and_their_escapes(string line)
    {
        Assert.True(EmojiScanner.ContainsEmoji(line));
    }

    [Theory]
    [InlineData("\"Đứng mép trên thanh Taskbar, chế độ Tự do\"")]
    [InlineData("\"(3–12) … “bé” • − × © ®\"")]
    [InlineData("\"Trái ← phải → lên ↑ xuống ↓\"")]
    [InlineData("// ┌─┐ │ └─┘ ▀▄█")]
    [InlineData(@"""\u2013 \u00E1 C:\users""")]
    public void Emoji_scan_ignores_vietnamese_text_punctuation_arrows_and_box_drawing(string line)
    {
        Assert.False(EmojiScanner.ContainsEmoji(line));
    }

    private static IEnumerable<string> EnumeratePetFiles(string repoRoot)
    {
        return Directory
            .EnumerateFiles(repoRoot, "*", SearchOption.AllDirectories)
            .Where(file => ScannedExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .Where(file => !Path.GetRelativePath(repoRoot, file)
                .Split(Path.DirectorySeparatorChar)
                .SkipLast(1)
                .Any(IsOutsidePetProject));
    }

    private static bool IsOutsidePetProject(string folder)
    {
        return folder is "bin" or "obj" or "docs" or "node_modules"
            || folder.StartsWith('.')
            || folder.StartsWith("XiaoheiPetStudio", StringComparison.Ordinal)
            || folder.EndsWith(".Tests", StringComparison.Ordinal);
    }
}
