using System;
using System.Collections.Generic;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeFocusSource : IFocusSource
{
    public const int TextBox = 100;
    public const int PasswordBox = 101;
    public const int OtherPasswordBox = 102;
    public const int OtherTextBox = 103;

    private readonly List<(bool StyleOnly, int Field, Action<FieldAnswer> Answer)> _checks = new();
    private nint _control = TextBox;
    private int _field = TextBox;

    // As a quick app does; off, the test answers each check itself, in any order it likes.
    public bool AnswersAtOnce { get; set; } = true;
    public int CheckCount => _checks.Count;
    public bool LastCheckWasStyleOnly => _checks[^1].StyleOnly;
    public int StartCount { get; private set; }
    public int StopCount { get; private set; }

    public event Action? Moved;

    public bool IsWatched => Moved != null;
    public int ControlReadCount { get; private set; }

    public void MoveTo(int field)
    {
        MoveSilently(field);
        Moved?.Invoke();
    }

    // Focus has moved, but the event has not arrived yet.
    public void MoveSilently(int field)
    {
        _control = field;
        _field = field;
    }

    // As in a browser page or a WPF window, where every field shares one control of Windows.
    public void MoveWithinControlSilently(int field) => _field = field;

    public nint FocusedControl(nint window)
    {
        ControlReadCount++;
        return _control;
    }

    public void Check(nint window, bool styleOnly, Action<FieldAnswer> answer)
    {
        _checks.Add((styleOnly, _field, answer));
        if (AnswersAtOnce)
        {
            Answer(_checks.Count - 1);
        }
    }

    // What a truthful app says about the field that was focused when the check was asked for.
    public void Answer(int check)
    {
        Answer(check, _checks[check].Field is PasswordBox or OtherPasswordBox);
    }

    public void Answer(int check, bool? isPassword)
    {
        _checks[check].Answer(new FieldAnswer(isPassword, $"{_checks[check].Field}"));
    }

    public void AnswerLast(bool? isPassword) => Answer(_checks.Count - 1, isPassword);

    // As a failed read of a browser or WPF field: not even which field it was.
    public void FailLast() => _checks[^1].Answer(new FieldAnswer(null, null));

    public void Start() => StartCount++;

    public void Stop() => StopCount++;
}
