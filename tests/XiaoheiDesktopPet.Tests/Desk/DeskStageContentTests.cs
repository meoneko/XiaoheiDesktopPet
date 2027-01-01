using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskStageContentTests
{
    private static readonly string[] AssetsNeverBundled =
        { ".mp3", ".wav", ".ogg", ".m4a", ".glb", ".gltf", ".webp" };

    // The one exception: the Salamander piano samples (CC BY 3.0), by the names they have and are built under.
    private static readonly Regex PianoSample = new(
        @"^(([cfad]s?[1-7])|damper_rel)(-[\w-]{8})?\.mp3$", RegexOptions.Compiled);

    // The engine still compares skin ids with the excluded characters, so only their files are matched.
    private static readonly Regex ExcludedContent = new(
        @"@tauri-apps|localStorage|naiwa[\w-]*\.(glb|webp|mp3|json)|eyeShell|notail_|bigfish|keys hidden|(?-i:MAGURO|SASAMI|SALMON|KATSUO|LOBSTER)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ChineseText = new(@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]", RegexOptions.Compiled);

    private static readonly Regex Comments = new(@"/\*.*?\*/|(?<![:\\'""])//[^\n]*", RegexOptions.Singleline);

    [Fact]
    public void The_page_sources_hold_nothing_that_must_not_be_bundled()
    {
        string[] files = DeskStageFiles.Under("src/DeskStage.Web")
            .Where(file => !file.StartsWith("src/DeskStage.Web/dist/", StringComparison.Ordinal))
            .Where(file => !file.EndsWith(".md", StringComparison.Ordinal))
            .ToArray();

        Assert.Contains("src/DeskStage.Web/kurocat/src/catEngine3d.ts", files);
        AssertClean(files, text => Comments.Replace(text, string.Empty));
    }

    [BuiltPageFact]
    public void The_built_page_holds_nothing_that_must_not_be_bundled()
    {
        AssertClean(DeskStageFiles.Under("src/DeskStage.Web/dist").ToArray(), text => text);
    }

    private static void AssertClean(IReadOnlyCollection<string> files, Func<string, string> withoutComments)
    {
        var offenders = new List<string>();
        foreach (string file in files)
        {
            if (PianoSample.IsMatch(Path.GetFileName(file)))
            {
                continue;
            }

            if (AssetsNeverBundled.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)
                || Regex.IsMatch(Path.GetFileName(file), "naiwa|dafeiyu|bigfish", RegexOptions.IgnoreCase))
            {
                offenders.Add($"{file}: a file that is never bundled");
                continue;
            }

            string text = File.ReadAllText(Path.Combine(DeskStageFiles.Root, file));
            Match excluded = ExcludedContent.Match(text);
            if (excluded.Success)
            {
                offenders.Add($"{file}: {excluded.Value}");
            }

            if (ChineseText.IsMatch(withoutComments(text)))
            {
                offenders.Add($"{file}: Chinese text");
            }

            if (text.Split('\n').Any(EmojiScanner.ContainsEmoji))
            {
                offenders.Add($"{file}: emoji");
            }
        }

        Assert.True(offenders.Count == 0, string.Join("\n", offenders));
    }
}
