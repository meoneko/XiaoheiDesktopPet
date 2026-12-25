using System;
using System.Collections.Generic;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeForegroundApp : IForegroundAppSource
{
    public const int FirstWindow = 1;

    private readonly Dictionary<nint, ForegroundApp> _windows = new()
    {
        [FirstWindow] = new ForegroundApp("notepad", IsClassicConsole: false)
    };

    private readonly Dictionary<nint, WindowShape> _shapes = new();

    public nint Window { get; private set; } = FirstWindow;
    public int StartCount { get; private set; }
    public int DisposeCount { get; private set; }

    public event Action? Changed;

    public nint Open(string? processName, bool isClassicConsole = false)
    {
        nint window = _windows.Count + 1;
        _windows[window] = new ForegroundApp(processName, isClassicConsole);
        return window;
    }

    public void BringToFront(nint window)
    {
        Window = window;
        Changed?.Invoke();
    }

    // Windows can report the new window late: it is already in front, but no event has arrived.
    public void SwitchSilently(nint window) => Window = window;

    public ForegroundApp Describe(nint window) => _windows.GetValueOrDefault(window);

    public void Resize(nint window, WindowShape shape) => _shapes[window] = shape;

    public WindowShape Shape(nint window) => _shapes.GetValueOrDefault(window);

    public void Start() => StartCount++;

    public void Dispose() => DisposeCount++;
}
