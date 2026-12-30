using System.IO;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Settings;

public sealed class ProgressStore : IDisposable
{
    private const int SchemaVersion = 1;
    private const string FileName = "progress.json";
    private const string RevisionProperty = "revision";

    private readonly PortableJsonFile _file;
    private readonly JsonObject _sections;

    public FileLoadOutcome LoadOutcome { get; }

    public ProgressStore(string dataRoot, IDebounceScheduler scheduler)
    {
        // Unknown sections are written back as they are, so they must be writable.
        _file = new PortableJsonFile(Path.Combine(dataRoot, FileName), SchemaVersion, scheduler, keepsUnknownContent: true);
        LoadOutcome = _file.Load(out JsonObject? document);
        _sections = document ?? new JsonObject();
        _sections.Remove(PortableJsonFile.VersionProperty);
    }

    public ProgressSection Read(string name)
    {
        JsonObject data = _sections[name] is JsonObject section ? (JsonObject)section.DeepClone() : new JsonObject();
        long revision = ReadCount(data[RevisionProperty]);
        data.Remove(RevisionProperty);
        return new ProgressSection(revision, data);
    }

    public bool TrySave(string name, long baseRevision, JsonObject data, out ProgressSection current)
    {
        current = Read(name);
        if (baseRevision != current.Revision)
        {
            return false;
        }

        var section = (JsonObject)data.DeepClone();
        section.Remove(RevisionProperty);
        section.Insert(0, RevisionProperty, Increment(current.Revision));
        _sections[name] = section;
        _file.Save((JsonObject)_sections.DeepClone());
        current = Read(name);
        return true;
    }

    public void Dispose() => _file.Dispose();

    // The file can be edited by hand, so anything that is not a whole number of zero or more counts as none.
    public static long ReadCount(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue(out long count) && (count > 0) ? count : 0;
    }

    public static long Increment(long count) => count == long.MaxValue ? count : count + 1;
}
