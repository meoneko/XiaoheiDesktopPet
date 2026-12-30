using System.IO;

namespace XiaoheiDesktopPet.Models;

public sealed class AppList : IEquatable<AppList>
{
    private const string Extension = ".exe";

    public IReadOnlyList<string> Names { get; }

    public AppList(IEnumerable<string> names)
    {
        Names = names
            .Select(Normalize)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public bool Contains(string? processName)
        => (processName != null) && Names.Contains(Normalize(processName), StringComparer.OrdinalIgnoreCase);

    public AppList Add(string name) => new(Names.Append(name));

    public AppList Remove(string name)
        => new(Names.Where(kept => !string.Equals(kept, Normalize(name), StringComparison.OrdinalIgnoreCase)));

    public bool Equals(AppList? other)
        => (other != null) && Names.SequenceEqual(other.Names, StringComparer.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as AppList);

    public override int GetHashCode() => Names.Count;

    // People paste "C:\...\app.exe" with its quotes from Explorer.
    private static string Normalize(string name)
    {
        string bare = Path.GetFileName(name.Trim().Trim('"')).Trim();
        return bare.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)
            ? bare[..^Extension.Length].TrimEnd()
            : bare;
    }
}
