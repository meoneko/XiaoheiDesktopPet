using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Services;

public sealed record ProgressSection(long Revision, JsonObject Data);
