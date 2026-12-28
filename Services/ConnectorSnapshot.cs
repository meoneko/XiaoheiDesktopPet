namespace XiaoheiDesktopPet.Services;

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
    public string? OtherExe { get; init; }
}
