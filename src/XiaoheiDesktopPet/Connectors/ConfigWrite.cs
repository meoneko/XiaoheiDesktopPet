namespace XiaoheiDesktopPet.Connectors;

public sealed record ConfigWrite(ConfigOutcome Outcome, string? BackupPath = null);
