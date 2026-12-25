using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public interface IDesktopStage
{
    // The window wants its place back; only Game Guard decides whether it may have it.
    event Action? OrderDisturbed;

    bool IsVisible { get; }

    Point CursorPosition { get; }

    void Open(Action onReady);

    void Show();

    void Hide();

    void Close();

    void KeepOnTop();

    StageCover ReadCover();

    void HandlePolledInput(Point cursor);

    void Redraw();
}
