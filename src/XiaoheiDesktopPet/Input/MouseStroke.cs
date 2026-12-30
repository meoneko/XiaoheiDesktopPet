namespace XiaoheiDesktopPet.Input;

// A button that went down or up, or with no button a turn of the wheel.
public readonly record struct MouseStroke(string? Button, bool IsDown, int Wheel);
