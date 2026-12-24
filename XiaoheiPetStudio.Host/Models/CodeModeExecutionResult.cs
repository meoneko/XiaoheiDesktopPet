using System.Collections.Generic;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Structured execution outcome for <c>execute_code</c> across CLI and MCP.
/// </summary>
public sealed record CodeModeExecutionResult
{
    public required string Status { get; init; }
    public object? ReturnValue { get; init; }
    public IReadOnlyList<string> Logs { get; init; } = [];
    public long ElapsedMs { get; init; }
    public int TimeoutSeconds { get; init; }
    public bool TimedOut { get; init; }
    public int WarmProjects { get; init; }
    public int WarmBakes { get; init; }
    public string? Error { get; init; }
    public string? ExceptionType { get; init; }
    public IReadOnlyList<CodeModeCompileDiagnostic> Diagnostics { get; init; } = [];
    public IReadOnlyList<string> Violations { get; init; } = [];
}
