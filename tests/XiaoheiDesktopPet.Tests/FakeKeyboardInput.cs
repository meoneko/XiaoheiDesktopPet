using System;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeKeyboardInput : IKeyboardInput
{
    public const int LetterA = 0x41;

    public bool IsHooked { get; private set; }
    public bool IsSubscribed => Stroked != null;
    public bool FailOnStart { get; set; }
    public int StartCount { get; private set; }
    public int DisposeCount { get; private set; }
    public nint Window { get; set; } = FakeForegroundApp.FirstWindow;

    public event Action<KeyStroke>? Stroked;

    public void Start()
    {
        StartCount++;
        if (FailOnStart)
        {
            throw new InvalidOperationException("Keyboard hook failed.");
        }

        IsHooked = true;
    }

    public void Stop() => IsHooked = false;

    public void Down(int key = LetterA) => Stroked?.Invoke(new KeyStroke(key, IsDown: true, Window));

    public void Up(int key = LetterA) => Stroked?.Invoke(new KeyStroke(key, IsDown: false, Window));

    public void Press(int key = LetterA)
    {
        Down(key);
        Up(key);
    }

    public void Dispose() => DisposeCount++;
}
