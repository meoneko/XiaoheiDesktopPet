using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Runtime;

public interface IDesktopStage
{
    // The window wants its place back; only Game Guard decides whether it may have it.
    event Action? OrderDisturbed;

    bool IsVisible { get; }

    Point CursorPosition { get; }

    // False while the badges and the note are on the Desk Stage.
    bool ShowsCompanion { set; }

    // In physical pixels, as StageCover is.
    Point ToScreen(Point stagePoint);

    void Open(Action onReady);

    void Show();

    void Hide();

    void Close();

    void KeepOnTop();

    StageCover ReadCover();

    void HandlePolledInput(Point cursor);

    void Redraw();
}
