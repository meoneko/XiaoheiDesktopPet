using System;

namespace XiaoheiDesktopPet.DeskStage;

public interface IDeskStage
{
    // JSON from the page of the stage, and no other.
    event Action<string>? MessageReceived;

    void Open(Action onOpened, Action<DeskStageFailure> onFailed);

    // Window order belongs to one owner: the stage never raises itself.
    void KeepOnTop();

    void Post(string json);

    void Close();
}
