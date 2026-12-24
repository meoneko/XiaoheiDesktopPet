namespace XiaoheiPetStudio.Models;

/// <summary>
/// Combo-box display option pairing a canonical character part kind with its Vietnamese label.
/// </summary>
public sealed class PartKindChoice
{
    public PartKindChoice(CharacterPartKind kind)
    {
        Kind = kind;
        DisplayLabel = CharacterPartCatalog.GetDisplayLabel(kind);
    }

    public CharacterPartKind Kind { get; }
    public string DisplayLabel { get; }

    public override string ToString()
    {
        return DisplayLabel;
    }
}
