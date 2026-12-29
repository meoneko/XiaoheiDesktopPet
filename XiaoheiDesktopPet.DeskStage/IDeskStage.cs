using System;

namespace XiaoheiDesktopPet.DeskStage;

public interface IDeskStage
{
    void Open(Action onOpened, Action<DeskStageFailure> onFailed);

    // Window order belongs to one owner: the stage never raises itself.
    void KeepOnTop();

    void Close();
}
