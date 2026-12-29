namespace XiaoheiDesktopPet.Services;

public sealed record ConfigWrite(ConfigOutcome Outcome, string? BackupPath = null);
