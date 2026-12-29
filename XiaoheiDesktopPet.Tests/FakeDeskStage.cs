using System;
using XiaoheiDesktopPet.DeskStage;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeDeskStage : IDeskStage
{
    private Action? _onOpened;
    private Action<DeskStageFailure>? _onFailed;

    public bool IsOpen { get; private set; }
    public int CloseCount { get; private set; }
    public int KeepOnTopCount { get; private set; }

    public void Open(Action onOpened, Action<DeskStageFailure> onFailed)
    {
        IsOpen = true;
        _onOpened = onOpened;
        _onFailed = onFailed;
    }

    public void FinishOpening() => _onOpened!();

    public void Fail(DeskStageFailure failure) => _onFailed!(failure);

    public void KeepOnTop() => KeepOnTopCount++;

    public void Close()
    {
        IsOpen = false;
        CloseCount++;
    }
}
