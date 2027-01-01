using XiaoheiDesktopPet.Input;
using XiaoheiDesktopPet.Runtime;
using PointF = System.Drawing.PointF;

namespace XiaoheiDesktopPet.Desk;

// What an open Desk Stage is told of the user's input and of Game Guard.
public sealed class DeskInput : IDisposable
{
    private readonly InputWatch _input;
    private readonly GameGuard _guard;
    private readonly HostBridge _bridge;
    // The code the page was given for each held key, so that its release names the same one.
    private readonly Dictionary<int, int> _held = new();
    private PointF? _pointer;
    private bool _isShielded;
    private (bool IsOn, bool IsCovered) _game;

    public DeskInput(InputWatch input, GameGuard guard, HostBridge bridge)
    {
        _input = input;
        _guard = guard;
        _bridge = bridge;
        input.KeySeen += OnKey;
        input.KeyTyped += _bridge.SendTyped;
        input.MouseSeen += OnMouse;
        input.HeldForgotten += OnHeldForgotten;
        bridge.PageReady += OnPageReady;
    }

    public void Dispose()
    {
        _input.KeySeen -= OnKey;
        _input.KeyTyped -= _bridge.SendTyped;
        _input.MouseSeen -= OnMouse;
        _input.HeldForgotten -= OnHeldForgotten;
        _bridge.PageReady -= OnPageReady;
    }

    // Whether a game that follows the pointer may run: not behind the Privacy Shield, under a fullscreen app
    // or wherever the pointer is not read.
    public bool MayPlay
        => (_input.ReadPointer() != null) && (_input.Level < InputLevel.Shield) && !_guard.IsOn && !_guard.IsDeskCovered;

    public bool MayTakeKeyboard => (_input.Level < InputLevel.Shield) && !_guard.IsOn && !_guard.IsDeskCovered;

    public void Tick()
    {
        PointF? pointer = _input.ReadPointer();
        if ((pointer is PointF at) && (pointer != _pointer))
        {
            _bridge.SendPointer(at);
        }

        _pointer = pointer;
        if ((_guard.IsOn, _guard.IsDeskCovered) != _game)
        {
            SendGame();
        }
    }

    private void OnKey(KeyStroke stroke, InputLevel level)
    {
        if (!stroke.IsDown)
        {
            if (_held.Remove(stroke.Key, out int released))
            {
                _bridge.SendKey(released, isDown: false);
            }

            return;
        }

        int code = level == InputLevel.Normal ? stroke.Key : KeyFilter.NeutralKey;
        // Auto-repeat is not a new press.
        if (_held.TryAdd(stroke.Key, code))
        {
            _bridge.SendKey(code, isDown: true);
        }
    }

    private void OnMouse(MouseStroke stroke)
    {
        if (stroke.Button == null)
        {
            _bridge.SendWheel(stroke.Wheel);
        }
        else
        {
            _bridge.SendButton(stroke.Button, stroke.IsDown);
        }
    }

    private void OnHeldForgotten()
    {
        _held.Clear();
        _pointer = null;
        _bridge.ResetInput();
        if (_isShielded != (_input.Level == InputLevel.Shield))
        {
            SendShield();
        }
    }

    // A new page knows nothing yet.
    private void OnPageReady()
    {
        _held.Clear();
        _pointer = null;
        SendShield();
        SendGame();
    }

    private void SendShield()
    {
        _isShielded = _input.Level == InputLevel.Shield;
        _bridge.SendShield(_isShielded);
    }

    private void SendGame()
    {
        _game = (_guard.IsOn, _guard.IsDeskCovered);
        _bridge.SendGameGuard(_game.IsOn, _game.IsCovered);
    }
}
