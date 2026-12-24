using System.Text.Json;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Unified compact JSON response returned by Studio Host command handlers.
/// </summary>
public sealed class HostCommandResponse
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public JsonElement? Payload { get; init; }
    public string? InlineImagePath { get; init; }
}
