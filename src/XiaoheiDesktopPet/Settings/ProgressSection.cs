using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Settings;

public sealed record ProgressSection(long Revision, JsonObject Data);
