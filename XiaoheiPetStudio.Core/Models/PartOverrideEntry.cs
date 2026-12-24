namespace XiaoheiPetStudio.Models;

/// <summary>
/// Read-only display summary of an active pre-split PNG part override in the Studio session.
/// </summary>
public sealed class PartOverrideEntry
{
    public PartOverrideEntry(
        CharacterPartKind kind,
        string sourceFilePath,
        bool requiresBackgroundRemoval)
    {
        Kind = kind;
        DisplayLabel = CharacterPartCatalog.GetDisplayLabel(kind);
        FileName = CharacterPartCatalog.GetFileName(kind);
        SourceFilePath = sourceFilePath;
        RequiresBackgroundRemoval = requiresBackgroundRemoval;
    }

    public CharacterPartKind Kind { get; }
    public string DisplayLabel { get; }
    public string FileName { get; }
    public string SourceFilePath { get; }
    public bool RequiresBackgroundRemoval { get; }
}
