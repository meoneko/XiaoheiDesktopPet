namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Structured Roslyn compiler diagnostic returned when an <c>execute_code</c> script fails to compile.
/// </summary>
public sealed record CodeModeCompileDiagnostic
{
    public required string Id { get; init; }
    public required string Severity { get; init; }
    public required string Message { get; init; }
    public int Line { get; init; }
    public int Column { get; init; }
}
