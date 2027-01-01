using System;
using System.Collections.Generic;
using System.Drawing;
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
    public List<(DeskPlace? Place, int Zoom)> Placements { get; } = new();
    public DeskLayout Layout { get; private set; }
    public PointF? Pointer { get; set; }
    // A real window starts click-through too.
    public bool IsClickThrough { get; private set; } = true;
    public bool IsLockShortcutTaken { get; set; }
    public const int WindowHandle = 900;
    public nint Handle => IsOpen ? WindowHandle : 0;
    public Rectangle? Area { get; set; }
    public Rectangle? Bounds => IsOpen ? Area : null;
    public int MenuCount { get; private set; }

    public event Action<string>? MessageReceived;
    public event Action<DeskPlace>? Moved;
    public event Action? LockShortcutPressed;

    public void Receive(string json) => MessageReceived?.Invoke(json);

    public void Post(string json) => Posted.Add(json);

    public void Drag(DeskPlace place) => Moved?.Invoke(place);

    public void PressShortcut() => LockShortcutPressed?.Invoke();

    public void Place(DeskPlace? place, int zoom, DeskLayout layout)
    {
        Placements.Add((place, zoom));
        Layout = layout;
    }

    // Every size asked for, null for the usual one.
    public List<Size?> Sizes { get; } = new();

    public void Resize(Size? size) => Sizes.Add(size);

    public bool HasKeyboard { get; private set; }

    // Whether the window was also brought to the front.
    public bool TookKeyboard { get; private set; }

    public void HoldKeyboard(bool isHeld, bool takeNow)
    {
        HasKeyboard = isHeld;
        TookKeyboard = isHeld && takeNow;
    }

    public bool HasWand { get; private set; }
    public WandView? Wand { get; set; }
    public List<PointF> WandPlaces { get; } = new();

    public void StartWand() => HasWand = true;

    public WandView? UpdateWand(bool isPlaying) => HasWand ? Wand : null;

    public void MoveWand(PointF place) => WandPlaces.Add(place);

    public void EndWand() => HasWand = false;

    public PointF? ReadPointer() => Pointer;

    public void SetClickThrough(bool isClickThrough) => IsClickThrough = isClickThrough;

    public void OpenMenu() => MenuCount++;

    public void Open(Action onOpened, Action<DeskStageFailure> onFailed)
    {
        IsOpen = true;
        _onOpened = onOpened;
        _onFailed = onFailed;
    }

    public void LoadPage() => _onOpened!();

    public void FinishOpening()
    {
        LoadPage();
        Receive("""{"version":1,"type":"desk_ready","payload":{}}""");
    }

    public void Fail(DeskStageFailure failure) => _onFailed!(failure);

    public void KeepOnTop() => KeepOnTopCount++;

    public void Close()
    {
        IsOpen = false;
        CloseCount++;
    }
}
