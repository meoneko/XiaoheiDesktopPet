using System.Drawing;
using XiaoheiDesktopPet.DeskStage;

namespace XiaoheiDesktopPet.Services;

// Decides when the window takes clicks: only while the page has said that something of the desk is under
// the cursor. Whenever that is not known, clicks pass through.
public sealed class DeskHitTest
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(30);
    // The cat moves under a resting cursor.
    private static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMilliseconds(500);

    private readonly IDeskStage _desk;
    private readonly TimeProvider _time;
    private readonly Action<int, PointF> _ask;
    private long? _lastPoll;
    private long? _lastQuestion;
    private PointF _askedAt;
    private int _question;
    private bool _isAwaitingAnswer;

    public DeskHitTest(IDeskStage desk, TimeProvider time, Action<int, PointF> ask)
    {
        _desk = desk;
        _time = time;
        _ask = ask;
    }

    public void Tick(bool isLocked)
    {
        if (!HasPassed(_lastPoll, PollInterval))
        {
            return;
        }

        _lastPoll = _time.GetTimestamp();
        if (isLocked || (_desk.ReadPointer() is not PointF pointer))
        {
            LetClicksThrough();
            return;
        }

        if (_isAwaitingAnswer)
        {
            if (!HasPassed(_lastQuestion, AnswerTimeout))
            {
                return;
            }

            _desk.SetClickThrough(true);
        }
        else if ((pointer == _askedAt) && !HasPassed(_lastQuestion, RepeatInterval))
        {
            return;
        }

        _question++;
        _askedAt = pointer;
        _lastQuestion = _lastPoll;
        _isAwaitingAnswer = true;
        _ask(_question, pointer);
    }

    public void Answer(int question, bool isSolid)
    {
        if (_isAwaitingAnswer && (question == _question))
        {
            _isAwaitingAnswer = false;
            _desk.SetClickThrough(!isSolid);
        }
    }

    public void LetClicksThrough()
    {
        _isAwaitingAnswer = false;
        _lastQuestion = null;
        _desk.SetClickThrough(true);
    }

    private bool HasPassed(long? since, TimeSpan interval)
        => (since is not long timestamp) || (_time.GetElapsedTime(timestamp) >= interval);
}
