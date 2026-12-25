namespace XiaoheiDesktopPet.Models;

// IsPassword is null when the app did not say. Field tells the focused field apart from the others.
public readonly record struct FieldAnswer(bool? IsPassword, string? Field);
