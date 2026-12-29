using System;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using PointF = System.Drawing.PointF;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeMouseInput : IMouseInput
{
    public bool IsRegistered { get; private set; }
    public int PointerReadCount { get; private set; }
    public PointF Pointer { get; set; } = new(0.5f, 0.5f);

    public event Action<MouseStroke>? Stroked;

    public void Start() => IsRegistered = true;

    public void Stop() => IsRegistered = false;

    public PointF? ReadPointer()
    {
        PointerReadCount++;
        return Pointer;
    }

    public void Click(string button, bool isDown) => Stroked?.Invoke(new MouseStroke(button, isDown, 0));

    public void Wheel(int delta) => Stroked?.Invoke(new MouseStroke(null, false, delta));

    public void Dispose() => Stop();
}
