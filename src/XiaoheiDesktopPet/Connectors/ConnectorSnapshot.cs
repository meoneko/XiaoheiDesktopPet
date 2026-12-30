namespace XiaoheiDesktopPet.Connectors;

public sealed record ConnectorSnapshot(ConnectorState State)
{
    public ConfigOutcome? Problem { get; init; }
    public Version? Version { get; init; }
    public bool HasOwnEntries { get; init; }
    // Connected, and connecting again would still add something.
    public bool IsOutdated { get; init; }
    public bool HooksDisabled { get; init; }
    // False when this pet runs as something a hook cannot be told to start.
    public bool CanBeCommand { get; init; } = true;
    // Why not, when it is the path: a shell would rewrite it.
    public bool HasUnsafePath { get; init; }
    // The command needs quotes, which not every version of a tool may get right.
    public bool HasQuotedPath { get; init; }
    public string? OtherExe { get; init; }
    public bool HasOtherToken { get; init; }
}
