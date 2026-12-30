using System;
using System.Collections.Generic;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Result summary produced after an atomic character pack export succeeds.
/// </summary>
public sealed class CharacterPackExportResult
{
    public string CharacterDirectory { get; init; } = string.Empty;
    public IReadOnlyList<string> ExportedFiles { get; init; } = Array.Empty<string>();
    public CharacterRigConfig RigConfig { get; init; } = new();
    public CharacterAnimationConfig AnimationConfig { get; init; } = new();
}
