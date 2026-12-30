using System;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Summary of a warm in-memory <see cref="XiaoheiPetStudio.Models.WalkBakeResult"/> held by handle ID.
/// </summary>
public sealed record WarmBakeHandleSummary
{
    public required string BakeId { get; init; }
    public required string ProjectHandleId { get; init; }
    public required WalkSheetConfig Config { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
}
