using System;
using System.Collections.Generic;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Parses startup CLI arguments passed to XiaoheiPetStudio (such as <c>--character-dir &lt;path&gt;</c>
/// or a positional character pack folder path).
/// </summary>
public static class StudioStartupArgumentParser
{
    private const string CharacterDirFlag = "--character-dir";
    private const string CharacterDirShortFlag = "-c";
    private const string CharacterDirEqualsPrefix = "--character-dir=";

    public static StudioStartupOptions Parse(IReadOnlyList<string>? args)
    {
        if ((args == null) || (args.Count == 0))
        {
            return new StudioStartupOptions();
        }

        string? characterDir = null;

        for (int i = 0; i < args.Count; i++)
        {
            string current = args[i]?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(current))
            {
                continue;
            }

            if (current.StartsWith(CharacterDirEqualsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                characterDir = Unquote(current.Substring(CharacterDirEqualsPrefix.Length));
                continue;
            }

            if (string.Equals(current, CharacterDirFlag, StringComparison.OrdinalIgnoreCase)
                || string.Equals(current, CharacterDirShortFlag, StringComparison.OrdinalIgnoreCase))
            {
                if ((i + 1) < args.Count)
                {
                    characterDir = Unquote(args[i + 1]);
                    i++;
                }

                continue;
            }

            if (!current.StartsWith("-", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(characterDir))
            {
                characterDir = Unquote(current);
            }
        }

        return new StudioStartupOptions
        {
            CharacterDirectory = string.IsNullOrWhiteSpace(characterDir) ? null : characterDir
        };
    }

    private static string Unquote(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim().Trim('"');
    }
}
