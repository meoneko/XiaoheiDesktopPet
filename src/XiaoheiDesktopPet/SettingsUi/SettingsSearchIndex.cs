using System.Globalization;
using System.Text;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class SettingsSearchIndex
{
    private const int DefaultMaxResults = 7;

    private readonly List<SettingsSearchEntry> _entries = new();

    public void Register(SettingsSearchEntry entry) => _entries.Add(entry);

    public IReadOnlyList<SettingsSearchEntry> Search(string query, int maxResults = DefaultMaxResults)
    {
        string normalizedQuery = Normalize(query);
        if (normalizedQuery.Length == 0 || maxResults <= 0)
        {
            return Array.Empty<SettingsSearchEntry>();
        }

        var hits = new List<SettingsSearchEntry>(Math.Min(maxResults, _entries.Count));
        foreach (SettingsSearchEntry entry in _entries)
        {
            string haystack = Normalize($"{entry.Title} {entry.CategoryLabel} {entry.Keywords}");
            if (haystack.Contains(normalizedQuery, StringComparison.Ordinal))
            {
                hits.Add(entry);
                if (hits.Count == maxResults)
                {
                    break;
                }
            }
        }

        return hits;
    }

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string lower = text.Trim()
            .Replace('đ', 'd')
            .Replace('Đ', 'd')
            .ToLowerInvariant();
        string decomposed = lower.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
