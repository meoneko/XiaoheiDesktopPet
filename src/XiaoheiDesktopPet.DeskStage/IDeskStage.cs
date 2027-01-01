using System;
using System.Drawing;

namespace XiaoheiDesktopPet.DeskStage;

public interface IDeskStage
{
    // JSON from the page of the stage, and no other.
    event Action<string>? MessageReceived;

    // The user finished dragging the window.
    event Action<DeskPlace>? Moved;

    event Action? LockShortcutPressed;

    // Zero while there is no window.
    nint Handle { get; }

    // Where the window is, in the coordinates of the calling thread; null until it shows its page.
    Rectangle? Bounds { get; }

    // Known once the stage has opened.
    bool IsLockShortcutTaken { get; }

    void Open(Action onOpened, Action<DeskStageFailure> onFailed);

    void Place(DeskPlace? place, int zoom, DeskLayout layout);

    // Grows the window for an activity, to a size at 100% zoom and scale; null takes it back.
    void Resize(Size? size);

    // While held, a click gives the window the keyboard, and with takeNow it is also brought to the front at
    // once. Letting go returns the keyboard to the app that had it, if the window still has it.
    void HoldKeyboard(bool isHeld, bool takeNow);

    // A game of the teaser wand on the screen the window stands on: it may move over that screen, and a wand
    // hangs from the pointer.
    void StartWand();

    // Called every frame of a game. With the scene stopped, the wand is hidden and the pointer is not told.
    WandView? UpdateWand(bool isPlaying);

    // Moves the window inside the work area; nothing without a game. The place is never the user's.
    void MoveWand(PointF place);

    // Takes the wand away and puts the window back where it was.
    void EndWand();

    // Where the cursor is as fractions of the window, or null while it is outside.
    PointF? ReadPointer();

    void SetClickThrough(bool isClickThrough);

    void OpenMenu();

    // Window order belongs to one owner: the stage never raises itself.
    void KeepOnTop();

    void Post(string json);

    void Close();
}
