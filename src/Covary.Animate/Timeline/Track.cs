namespace Covary.Animate.Timeline;

/// <summary>One property over time: a first value, and changes that never overlap.</summary>
/// <remarks>
/// Each change starts from whatever the one before it left behind. This is worked out here and not by the caller, so
/// moving by 1 after moving to 5 ends at 6, whichever of the two was added first.
/// </remarks>
/// <param name="name">For messages, such as Dot.Center.</param>
/// <param name="initial">The value until the first change.</param>
/// <param name="clock">Says when now is.</param>
/// <param name="mix">Gives the first value at 0, exactly the second at 1, and something in between elsewhere.</param>
/// <param name="check">Takes a value and the name, and throws an ArgumentException if the value is not allowed.</param>
internal sealed class Track<T>(
    string name,
    T initial,
    Clock clock,
    Func<T, T, double, T> mix,
    Action<T, string>? check = null) : IDraftable
{
    // in the order of time
    private readonly List<Step> _steps = [];

    // what has been set while a draft is being written, and null at any other time
    private Draft? _draft;

    /// <summary>
    /// The value now. Setting it is a change that takes no time, or goes into the draft if one is being written.
    /// </summary>
    public T Now
    {
        get => _draft is { IsSet: true } draft ? draft.Value : At(clock.Now);
        set
        {
            check?.Invoke(value, name);
            if (_draft is not null)
            {
                _draft = new Draft(IsSet: true, value);
                return;
            }

            clock.RefuseWhileDrawing($"Setting {name}");
            ChangeTo(value, Timing.Jump(clock.Now));
        }
    }

    public T At(Moment time)
    {
        var last = _steps.FindLastIndex(step => step.Timing.Start <= time);

        return last < 0 ? initial : InRange(_steps[last].At(time), time);
    }

    public void StartDraft() => _draft = new Draft(IsSet: false, initial);

    public Action<Timing>? EndDraft()
    {
        var draft = _draft;
        _draft = null;

        return draft is { IsSet: true } set ? timing => ChangeTo(set.Value, timing) : null;
    }

    /// <summary>Goes to a value, through those in between.</summary>
    public void ChangeTo(T value, Timing timing) => Change((from, fraction) => mix(from, value, fraction), timing);

    /// <summary>
    /// Changes in any other way, such as by an amount. Throws if the property is changing already in that time.
    /// </summary>
    /// <param name="change">Gives the value from the one at the start, and the fraction of the change so far.</param>
    /// <param name="timing">When it happens.</param>
    public void Change(Func<T, double, T> change, Timing timing)
    {
        // after a jump at the same time, so that something can be put in its place and move off at once
        var place = _steps.FindLastIndex(step => step.Timing.Start <= timing.Start) + 1;

        // no two steps overlap, so only the ones on either side can be in the way
        if (place > 0 && _steps[place - 1].Timing is var before && before.End > timing.Start)
            throw Overlap(before, timing);
        if (place < _steps.Count && _steps[place].Timing is var after && after.Start < timing.End)
            throw Overlap(after, timing);

        _steps.Insert(place, new Step(initial, change, timing));
        for (var i = place; i < _steps.Count; i++)
            _steps[i] = _steps[i] with { From = i == 0 ? initial : _steps[i - 1].Last };
    }

    // the values at both ends were checked when they were given, so only an easing can go outside of the range
    private T InRange(T value, Moment time)
    {
        try
        {
            check?.Invoke(value, name);

            return value;
        }
        catch (ArgumentException error)
        {
            throw new InvalidOperationException(
                $"The easing takes {name} out of its range at {time}. {error.Message}", error);
        }
    }

    private InvalidOperationException Overlap(Timing existing, Timing added) =>
        new($"{name} already changes {existing}, so it cannot also change {added}");

    private readonly record struct Draft(bool IsSet, T Value);

    private sealed record Step(T From, Func<T, double, T> Change, Timing Timing)
    {
        public T Last => At(Timing.End);

        public T At(Moment time) => Change(From, Timing.FractionAt(time));
    }
}
