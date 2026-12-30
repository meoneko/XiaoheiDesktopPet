using System.Threading;
using System.Threading.Tasks;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

// Either the UI thread takes the cue or the waiting request gives it up, never both, so an answer is never wrong
// about what is on screen.
internal sealed class PendingCue
{
    private readonly TaskCompletionSource<CompanionCueOutcome> _outcome =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _isTaken;

    public void Answer(Func<CompanionCueOutcome> show)
    {
        if (Take())
        {
            _outcome.SetResult(show());
        }
    }

    public async Task<CompanionCueOutcome> WaitAsync(TimeSpan deadline)
    {
        try
        {
            return await _outcome.Task.WaitAsync(deadline).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return Take() ? CompanionCueOutcome.Busy : await _outcome.Task.ConfigureAwait(false);
        }
    }

    private bool Take() => Interlocked.Exchange(ref _isTaken, 1) == 0;
}
