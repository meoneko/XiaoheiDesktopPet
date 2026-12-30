using System;
using System.Collections.Generic;
using System.Windows;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeDesktopStage : IDesktopStage
{
    public bool ShowsCompanion { get; set; } = true;

    private Action? _onReady;

    public event Action? OrderDisturbed;

    public StageCover Cover { get; set; } = new(Array.Empty<Rect>(), Array.Empty<WindowShape>());
    public int CoverReadCount { get; private set; }
    public bool IsVisible { get; private set; }
    private Point _cursorPosition;

    public Point CursorPosition
    {
        get
        {
            CursorReadCount++;
            return _cursorPosition;
        }
        set => _cursorPosition = value;
    }

    public int CursorReadCount { get; private set; }

    public Point ToScreen(Point stagePoint) => stagePoint;
    public int OpenCount { get; private set; }
    public bool FailOnShow { get; set; }
    public bool DeferReady { get; set; }
    public int CloseCount { get; private set; }
    public int KeepOnTopCount { get; private set; }
    public int RedrawCount { get; private set; }
    public List<Point> PolledCursors { get; } = new();

    public void Open(Action onReady)
    {
        OpenCount++;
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

    public void DisturbOrder() => OrderDisturbed?.Invoke();

    public void KeepOnTop() => KeepOnTopCount++;

    public StageCover ReadCover()
    {
        CoverReadCount++;
        return Cover;
    }

    public void HandlePolledInput(Point cursor) => PolledCursors.Add(cursor);

    public void Redraw() => RedrawCount++;
}
