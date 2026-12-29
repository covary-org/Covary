namespace Covary.Animate.Timeline;

/// <summary>One property over time: a first value, and changes that never overlap.</summary>
/// <remarks>
/// Each change starts from whatever the one before it left behind. This is worked out here and not by the caller, so
/// moving by 1 after moving to 5 ends at 6, whichever of the two was added first.
/// </remarks>
/// <param name="name">For messages, such as Dot.Center.</param>
/// <param name="initial">The value until the first change.</param>
/// <param name="clock">Says when now is.</param>
/// <param name="memory">Has what has been worked out from it.</param>
/// <param name="mix">Gives the first value at 0, exactly the second at 1, and something in between elsewhere.</param>
/// <param name="check">Takes a value and the name, and throws an ArgumentException if the value is not allowed.</param>
internal sealed class Track<T>(
    string name,
    T initial,
    Clock clock,
    ShortMemory memory,
    Func<T, T, double, T> mix,
    Action<T, string>? check = null) : IDraftable
{
    // in the order of time
    private readonly List<Step> _steps = [];

    // the function that draws in which it was made, or null if the script itself made it
    private readonly Run? _madeIn = clock.Run;

    private T _initial = initial;

    // no change may start before this, as something has been worked out from the value until then
    private Moment _knownUntil;

    // the same for the latest change that goes by the value at its start
    private Moment _readAt;

    // the changes that take no time and go by the value, of the last moment that has any
    private readonly List<Timing> _readers = [];

    // what has been set while a draft is being written, and null at any other time
    private Draft? _draft;

    /// <summary>
    /// The value now. Setting it is a change that takes no time, or goes into the draft if one is being written. In the
    /// function that draws in which it was made, it is the first value.
    /// </summary>
    public T Now
    {
        get
        {
            if (_draft is { IsSet: true } draft) return draft.Value;
            if (clock.Run is { Change: { } change } run) NoteReader(change, run);

            return At(clock.Now);
        }
        set
        {
            check?.Invoke(value, name);
            if (_draft is not null)
            {
                _draft = new Draft(IsSet: true, value);
                return;
            }

            if (_madeIn is not null && _madeIn == clock.Run)
            {
                StartAt(value);
                memory.Forget();
                return;
            }

            clock.RefuseWhileDrawing($"Setting {name}");
            clock.PrepareJump();
            ChangeTo(value, Timing.Jump(clock.Now));
        }
    }

    public T At(Moment time)
    {
        var last = FindLastStep(time);

        return last < 0 ? _initial : InRange(_steps[last].At(time), time);
    }

    public void StartDraft() => _draft = new Draft(IsSet: false, _initial);

    public Action<Timing>? EndDraft()
    {
        var draft = _draft;
        _draft = null;

        return draft is { IsSet: true } set ? timing => ChangeTo(set.Value, timing) : null;
    }

    /// <summary>Gives the first value of something that has just been made.</summary>
    public void StartAt(T value) => _initial = value;

    /// <summary>
    /// For something that has been worked out from the value, and is right only if that does not change in this time.
    /// Throws if it does, or as soon as it is told to. If the time is a jump, only what comes before it matters.
    /// </summary>
    public void KeepStill(Timing timing)
    {
        var inTheWay = _steps.Find(step => step.Timing.Start < timing.End && step.Timing.End > timing.Start);
        if (inTheWay is not null && timing.End > timing.Start) throw NotStill($"{timing}", inTheWay.Timing);
        if (timing.End > _knownUntil) _knownUntil = timing.End;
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
        if (timing.Start < _knownUntil) throw NotStill($"until {_knownUntil}", timing);
        if (timing.Start < _readAt) throw ReadBefore(timing);
        if (_readers.Exists(reader => reader.IsTogetherWith(timing))) throw ReadTogether(timing);

        // after a jump at the same time, so that something can be put in its place and move off at once
        var place = FindLastStep(timing.Start) + 1;

        // no two steps overlap, so only the ones on either side can be in the way
        if (place > 0 && _steps[place - 1].Timing is var before
            && (before.End > timing.Start || before.IsTogetherWith(timing)))
        {
            throw Overlap(before, timing);
        }

        if (place < _steps.Count && _steps[place].Timing is var after && after.Start < timing.End)
            throw Overlap(after, timing);

        _steps.Insert(place, new Step(_initial, change, timing));
        for (var i = place; i < _steps.Count; i++)
            _steps[i] = _steps[i] with { From = i == 0 ? _initial : _steps[i - 1].Last };
        clock.NoteChange();
    }

    /// <summary>
    /// Notes that a change goes by the value now. Throws if nobody knows whether that has been set already.
    /// </summary>
    private void NoteReader(Timing change, Run run)
    {
        if (run.Holds && run.Time > _readAt) _readAt = run.Time;

        if (change.End > change.Start) return; // it comes after all that take no time
        var last = FindLastStep(run.Time);
        if (last >= 0 && _steps[last].Timing.IsTogetherWith(change)) throw ReadTogether(change);

        _readers.RemoveAll(reader => reader.Start != change.Start);
        if (!_readers.Contains(change)) _readers.Add(change);
    }

    /// <summary>
    /// The place of the last step that has started by a time, or -1. It halves what is left each time, because a curve
    /// that follows a Number reads it at each of its points.
    /// </summary>
    private int FindLastStep(Moment time)
    {
        var (started, later) = (-1, _steps.Count);
        while (later - started > 1)
        {
            var middle = (started + later) / 2;
            if (_steps[middle].Timing.Start <= time) started = middle;
            else later = middle;
        }

        return started;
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

    private InvalidOperationException NotStill(string time, Timing change) => new(
        $"Something goes to a fixed place or size, for which {name} has to stand still {time}, but it changes "
        + $"{change}. Let one wait for the other, or use MoveBy, which goes along with a group");

    private InvalidOperationException ReadBefore(Timing change) => new(
        $"{name} cannot change {change}, as something that starts at {_readAt} has been worked out from it already. "
        + "Write what happens first before the rest");

    private InvalidOperationException ReadTogether(Timing change) => new(
        $"{name} changes {change}, and something else that happens at that moment goes by it. Put them in the order "
        + "you mean with InTurn");

    private readonly record struct Draft(bool IsSet, T Value);

    private sealed record Step(T From, Func<T, double, T> Change, Timing Timing)
    {
        public T Last => At(Timing.End);

        public T At(Moment time) => Change(From, Timing.FractionAt(time));
    }
}
