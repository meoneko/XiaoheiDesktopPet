namespace XiaoheiDesktopPet.Services;

public interface IDesktopStage
{
    bool IsVisible { get; }

    Point CursorPosition { get; }

    void Open(Action onReady);

    void Show();

    void Hide();

    void Close();

    void KeepOnTop();

    void HandlePolledInput(Point cursor);

    void Redraw();
}
