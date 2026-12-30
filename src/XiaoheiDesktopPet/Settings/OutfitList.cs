using System.Collections.Immutable;

namespace XiaoheiDesktopPet.Settings;

public sealed class OutfitList : IEquatable<OutfitList>
{
    public static OutfitList Empty { get; } =
        new(ImmutableDictionary.Create<string, Outfit>(StringComparer.OrdinalIgnoreCase));

    private readonly ImmutableDictionary<string, Outfit> _outfits;

    public IEnumerable<KeyValuePair<string, Outfit>> BySkin
        => _outfits.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase);

    private OutfitList(ImmutableDictionary<string, Outfit> outfits)
    {
        _outfits = outfits;
    }

    public Outfit For(string skinId) => _outfits.GetValueOrDefault(skinId) ?? new Outfit();

    public OutfitList With(string skinId, Outfit outfit)
        => new(outfit == new Outfit() ? _outfits.Remove(skinId) : _outfits.SetItem(skinId, outfit));

    public bool Equals(OutfitList? other)
        => (other != null) && (other._outfits.Count == _outfits.Count)
            && _outfits.All(entry => other.For(entry.Key) == entry.Value);

    public override bool Equals(object? obj) => Equals(obj as OutfitList);

    public override int GetHashCode() => _outfits.Count;
}
