using System.Text.Json;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Unified request payload shared by CLI, Named Pipe daemon, and MCP tool dispatch.
/// </summary>
public sealed class HostCommandRequest
{
    public string Command { get; init; } = string.Empty;
    public JsonElement? Arguments { get; init; }
}
