namespace XiaoheiDesktopPet.Services;

// Whether the open Desk Stage could not take its lock shortcut, for Settings to say so.
public sealed class DeskShortcut
{
    public const string Keys = "Ctrl+Alt+Shift+K";

    public bool IsTaken { get; private set; }

    public event Action? Changed;

    public void Report(bool isTaken)
    {
        if (isTaken != IsTaken)
        {
            IsTaken = isTaken;
            Changed?.Invoke();
        }
    }
}
