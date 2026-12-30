namespace XiaoheiDesktopPet.Companion;

// What one tool call asks to put on screen: a mood or a note, never both.
public sealed record CompanionCue(CompanionMood? Mood, CompanionNote? Note);
