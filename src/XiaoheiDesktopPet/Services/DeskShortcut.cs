namespace XiaoheiDesktopPet.Services;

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
