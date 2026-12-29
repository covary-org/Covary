using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// What a script has taken for granted about a later time, such as where a thing will be when the camera gets there.
/// It is looked at again once the script is that far, as something else may have been told to change it.
/// </summary>
internal sealed class Expectations(Clock clock, Animator animator)
{
    // checks that have to wait until nothing before that time can change any more
    private readonly List<(Moment Time, Action Check)> _later = [];

    private readonly Lock _lock = new();

    // how many changes the script had made when all was as expected. Until there is another one, it still is
    private int _checkedAt = -1;

    /// <summary>
    /// Checks something once the script has got to a time, or before a picture if that is earlier. If it is there
    /// already, nothing can come before that any more, and what is set at this moment is written after it.
    /// </summary>
    public void CheckWhenReached(Moment time, Action check)
    {
        if (time > clock.Reached) _later.Add((time, check));
    }

    /// <summary>Checks something once the script has got to a time, or at once if it is there already.</summary>
    public void CheckOnceReached(Moment time, Action check)
    {
        if (time > clock.Reached) CheckWhenReached(time, check);
        else check();
    }

    /// <summary>
    /// Reads a place or a size that is worked out from many things. For a change that starts later, the place is
    /// compared again at that time, and not everything that it was worked out from: a new colour makes no difference.
    /// </summary>
    /// <param name="read">Gives it now.</param>
    /// <param name="isSame">Whether two of them are the same, but for rounding.</param>
    /// <param name="what">What it is, for the message.</param>
    public T Read<T>(Func<T> read, Func<T, T, bool> isSame, Func<string> what)
    {
        if (!clock.IsHolding) return read();

        if (clock.Now is var start && start > clock.Reached)
        {
            // what the change itself sets can make a difference to this. So it is compared without that: once all of it
            // is written, and at the last moment before it happens
            animator.AfterPlay(() => Expect(
                start.JustBefore, clock.At(start.JustBefore, read), read, isSame, () => Changed(what(), start)));
        }

        return clock.LetGo(read);
    }

    /// <summary>Throws an error, once the script is there, if something is not what it was expected to be.</summary>
    public void Expect<T>(
        Moment time,
        T expected,
        Func<T> read,
        Func<T, T, bool> isSame,
        Func<InvalidOperationException> error) =>
        CheckWhenReached(time, () =>
        {
            if (!isSame(expected, clock.At(time, read))) throw error();
        });

    /// <summary>Checks what has been waiting for a time or for an earlier one.</summary>
    public void CheckUntil(Moment time)
    {
        var due = _later.Where(it => it.Time <= time).ToArray();
        _later.RemoveAll(it => it.Time <= time);
        foreach (var (_, check) in due) check();
    }

    /// <summary>Checks everything that is still waiting. Pictures ask for it from several threads.</summary>
    public void CheckAll()
    {
        lock (_lock)
        {
            if (_checkedAt == clock.Changes) return;

            foreach (var (_, check) in _later) check();
            _checkedAt = clock.Changes;
        }
    }

    private static InvalidOperationException Changed(string what, Moment time) => new(
        $"Something that starts at {time} was worked out from {what} at that time, and that has been changed since. "
        + "Write what happens first before the rest");
}
