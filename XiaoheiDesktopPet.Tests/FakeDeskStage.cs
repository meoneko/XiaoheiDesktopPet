using System;
using System.Collections.Generic;
using XiaoheiDesktopPet.DeskStage;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeDeskStage : IDeskStage
{
    private Action? _onOpened;
    private Action<DeskStageFailure>? _onFailed;

    public bool IsOpen { get; private set; }
    public int CloseCount { get; private set; }
    public int KeepOnTopCount { get; private set; }
    public List<string> Posted { get; } = new();

    public event Action<string>? MessageReceived;

    public void Receive(string json) => MessageReceived?.Invoke(json);

    public void Post(string json) => Posted.Add(json);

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
