using System;
using System.Collections.Generic;
using System.Windows;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeDesktopStage : IDesktopStage
{
    private Action? _onReady;

    public bool IsVisible { get; private set; }
    public Point CursorPosition { get; set; }
    public bool FailOnShow { get; set; }
    public bool DeferReady { get; set; }
    public int CloseCount { get; private set; }
    public int KeepOnTopCount { get; private set; }
    public int RedrawCount { get; private set; }
    public List<Point> PolledCursors { get; } = new();

    public void Open(Action onReady)
    {
        _onReady = onReady;
        Show();
        if (!DeferReady)
        {
            BecomeReady();
        }
    }

    public void BecomeReady() => _onReady?.Invoke();

    public void Show()
    {
        if (FailOnShow)
        {
            throw new InvalidOperationException("Window failed to show.");
        }

        IsVisible = true;
    }

    public void Hide() => IsVisible = false;

    public void Close()
    {
        CloseCount++;
        IsVisible = false;
    }

    public void KeepOnTop() => KeepOnTopCount++;

    public void HandlePolledInput(Point cursor) => PolledCursors.Add(cursor);

    public void Redraw() => RedrawCount++;
}
