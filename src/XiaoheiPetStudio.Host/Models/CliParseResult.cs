namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Parsed CLI invocation parameters for <see cref="XiaoheiPetStudio.Host"/>.
/// </summary>
public sealed class CliParseResult
{
    public const string DefaultPipeName = "xiaohei-pet-studio-host";
    public const int DefaultIdleSeconds = 900;

    public HostExecutionMode Mode { get; init; } = HostExecutionMode.Cli;
    public bool NoDaemon { get; init; }
    public string PipeName { get; init; } = DefaultPipeName;
    public int IdleSeconds { get; init; } = DefaultIdleSeconds;
    public HostCommandRequest? Request { get; init; }
    public string? Error { get; init; }
}
