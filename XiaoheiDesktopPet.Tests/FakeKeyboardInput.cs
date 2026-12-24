using System;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeKeyboardInput : IKeyboardInput
{
    public bool IsEnabled { get; set; } = true;
    public bool FailOnStart { get; set; }
    public int StartCount { get; private set; }
    public int DisposeCount { get; private set; }

    public event Action? KeyPressed;

    public void Start()
    {
        StartCount++;
        if (FailOnStart)
        {
            throw new InvalidOperationException("Keyboard hook failed.");
        }
    }

    public void Press() => KeyPressed?.Invoke();

    public void Dispose() => DisposeCount++;
}
