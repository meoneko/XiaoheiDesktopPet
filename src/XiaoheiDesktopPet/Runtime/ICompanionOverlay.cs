using Rectangle = System.Drawing.Rectangle;

namespace XiaoheiDesktopPet.Runtime;

public interface ICompanionOverlay
{
    // The bounds of the Desk Stage window, in the coordinates of the calling thread.
    void Follow(Rectangle desk);

    void Hide();

    // Window order belongs to Game Guard.
    void KeepOnTop();

    void Close();
}
