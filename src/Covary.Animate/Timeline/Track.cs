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
internal sealed class Track<T>(string name, T initial, Clock clock, Func<T, T, double, T> mix)
{
    // in the order of time
    private readonly List<Step> _steps = [];

    /// <summary>The value now. Setting it is a change that takes no time.</summary>
    public T Now
    {
        get => At(clock.Now);
        set
        {
            clock.RefuseWhileDrawing($"Setting {name}");
            ChangeTo(value, Timing.Jump(clock.Now));
        }
    }

    public T At(Moment time)
    {
        var last = _steps.FindLastIndex(step => step.Timing.Start <= time);

        return last < 0 ? initial : _steps[last].At(time);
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

    private InvalidOperationException Overlap(Timing existing, Timing added) =>
        new($"{name} already changes {existing}, so it cannot also change {added}");

    private sealed record Step(T From, Func<T, double, T> Change, Timing Timing)
    {
        public T Last => At(Timing.End);

        public T At(Moment time) => Change(From, Timing.FractionAt(time));
    }
}
