using System.IO;
using System.Text.Json;

namespace XiaoheiDesktopPet.Connectors;

// Where one value of a JSON text stands, in bytes.
internal sealed class JsonSpan
{
    public required JsonValueKind Kind { get; init; }
    public required int Start { get; init; }
    public int End { get; set; }
    // For a member of an object, its name and where the name starts; otherwise empty and Start.
    public required string Name { get; init; }
    public required int ItemStart { get; init; }
    public List<JsonSpan> Items { get; } = new();

    public int MemberIndex(string name)
    {
        int found = -1;
        for (int index = 0; index < Items.Count; index++)
        {
            if (Items[index].Name == name)
            {
                if (found >= 0)
                {
                    throw new InvalidDataException($"\"{name}\" is there twice.");
                }

                found = index;
            }
        }

        return found;
    }

    public JsonSpan? Member(string name)
    {
        int index = MemberIndex(name);
        return index < 0 ? null : Items[index];
    }
}
