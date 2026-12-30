using System.Diagnostics.CodeAnalysis;

namespace Covary.Animate.Timeline;

/// <summary>One property over time: a first value, and steps that never overlap.</summary>
/// <remarks>
/// A step is a change, or a time in which the property is bound to a function. Each change starts from whatever the one
/// before it left behind. This is worked out here and not by the caller, so moving by 1 after moving to 5 ends at 6,
/// whichever of the two was added first.
/// </remarks>
/// <param name="name">For messages, such as Dot.Center.</param>
/// <param name="initial">The value until the first change.</param>
/// <param name="clock">Says when now is.</param>
/// <param name="memory">Has what has been worked out from it.</param>
/// <param name="mix">Gives the first value at 0, exactly the second at 1, and something in between elsewhere.</param>
/// <param name="check">Takes a value and the name, and throws an ArgumentException if the value is not allowed.</param>
/// <param name="owner">All properties of the same thing, if there are others.</param>
internal sealed class Track<T>(
    string name,
    T initial,
    Clock clock,
    ShortMemory memory,
    Func<T, T, double, T> mix,
    Action<T, string>? check = null,
    Properties? owner = null) : IProperty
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

    /// <summary>
    /// The value now. Setting it is a change that takes no time, or goes into a draft in a function that was given the
    /// thing to set. In the function that draws in which it was made, it is the first value.
    /// </summary>
    public T Now
    {
        get
        {
            var run = clock.Run;
            if (run?.FindDraft(owner) is { } draft && TryRead(draft, out var value)) return value;
            if (run is { Change: { } change }) NoteReader(change, run);

            return At(clock.Now);
        }
        set
        {
            check?.Invoke(value, name);
            if (owner?.Draft is { } draft)
            {
                draft.Set(this, value);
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
            owner?.NoteSet(name);
        }
    }

    public string Name => name;

    public T At(Moment time)
    {
        if (FindStep(time) is not { } step) return _initial;

        return step.Binding is { } binding ? binding.Find(this, time) : InRange(step.At(time), time);
    }

    /// <summary>Whether a function says what it is at a time.</summary>
    public bool IsBoundAt(Moment time) => FindStep(time) is { Binding: not null };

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

    public void ChangeTo(Draft draft, Timing timing)
    {
        if (draft.Has(this)) ChangeTo(draft.Get(this), timing);
    }

    /// <summary>Goes to a value, through those in between.</summary>
    public void ChangeTo(T value, Timing timing) => Change((from, fraction) => mix(from, value, fraction), timing);

    /// <summary>
    /// Changes in any other way, such as by an amount. Throws if the property is changing already in that time.
    /// </summary>
    /// <param name="change">Gives the value from the one at the start, and the fraction of the change so far.</param>
    /// <param name="timing">When it happens.</param>
    public void Change(Func<T, double, T> change, Timing timing) =>
        Insert(new Step(_initial, (from, fraction, _) => change(from, fraction), timing));

    /// <summary>
    /// Changes by a function that also goes by what else is on the scene, at the time that it gets. Afterwards the
    /// property has the value of the end.
    /// </summary>
    public void Change(Func<T, double, Moment, T> change, Timing timing) => Insert(new Step(_initial, change, timing));

    /// <summary>
    /// Works out again what each step starts from. For a change that goes by other things, once those can no longer be
    /// told to change before its end.
    /// </summary>
    public void Refresh() => RefreshFrom(0);

    public void Bind(Binding binding)
    {
        if (!binding.Sets(this)) return;

        Insert(new Step(_initial, (from, _, _) => from, Timing.Since(binding.Start), binding));
        owner?.NoteSet(name);
    }

    public void Unbind(Binding binding, Draft last)
    {
        if (!binding.Sets(this)) return;

        var end = clock.Now;
        var place = FindLastStep(end); // nothing can come after it as long as it goes on
        _steps[place] = _steps[place] with { Timing = _steps[place].Timing with { End = end } };
        ChangeTo(last.Get(this), Timing.Jump(end));
    }

    private void Insert(Step step)
    {
        var timing = step.Timing;
        if (timing.Start < _knownUntil) throw NotStill($"until {_knownUntil}", timing);
        if (timing.Start < _readAt) throw ReadBefore(timing);
        if (_readers.Exists(reader => reader.IsTogetherWith(timing))) throw ReadTogether(timing);

        // after a jump at the same time, so that something can be put in its place and move off at once
        var place = FindLastStep(timing.Start) + 1;

        // no two steps overlap, so only the ones on either side can be in the way
        if (place > 0 && _steps[place - 1] is var before
            && (before.Timing.End > timing.Start || before.Timing.IsTogetherWith(timing)))
        {
            throw Overlap(before, step);
        }

        if (place < _steps.Count && _steps[place] is var after && after.Timing.Start < timing.End)
            throw Overlap(after, step);

        _steps.Insert(place, step);
        RefreshFrom(place);
        clock.NoteChange();
    }

    private void RefreshFrom(int place)
    {
        for (var i = place; i < _steps.Count; i++)
            _steps[i] = _steps[i] with { From = i == 0 ? _initial : _steps[i - 1].Last };
    }

    /// <summary>
    /// What a function reads that is setting the thing: what it has set itself or, underneath, what the property was
    /// when the function was bound. False if it is neither, and then the function gets what everybody does.
    /// </summary>
    private bool TryRead(Draft draft, [MaybeNullWhen(false)] out T value)
    {
        if (draft.Has(this))
        {
            value = draft.Get(this);
        }
        else if (draft.ReadsBeforeBinding && FindStep(clock.Now) is { } step && step.Binding == draft.Binding)
        {
            value = step.From;
        }
        else
        {
            value = default;
            return false;
        }

        draft.Binding?.NoteReadOf(draft);

        return true;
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

    private Step? FindStep(Moment time) => FindLastStep(time) is var last and >= 0 ? _steps[last] : null;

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
                $"The easing takes {error.ParamName} out of its range at {time}. {error.Message}", error);
        }
    }

    private InvalidOperationException Overlap(Step existing, Step added)
    {
        var happens = existing.Binding is null
            ? $"already changes {existing.Timing}"
            : $"goes by the function given to Bind {existing.Timing}";
        var other = added.Binding is null
            ? $"so it cannot also change {added.Timing}"
            : $"so it cannot also be bound {added.Timing}";

        var advice = existing.Binding is null
            ? "Let one wait for the other, such as in a Play of its own"
            : "Call Unbind first";

        return new($"{name} {happens}, {other}. {advice}");
    }

    private InvalidOperationException NotStill(string time, Timing change) => new(
        $"Something goes to a fixed place or size, for which {name} has to stand still {time}, but it changes "
        + $"{change}. Let one wait for the other, or use MoveBy, which goes along with a group");

    private InvalidOperationException ReadBefore(Timing change) => new(
        $"{name} cannot change {change}, as something that starts at {_readAt} has been worked out from it already. "
        + "Write what happens first before the rest");

    private InvalidOperationException ReadTogether(Timing change) => new(
        $"{name} changes {change}, and something else that happens at that moment goes by it. Put them in the order "
        + "you mean with InTurn");

    /// <summary>
    /// A change from a value to others, or a binding, before which the property had that value. What comes after a
    /// binding is the jump that ends it, and that does not go by what was before.
    /// </summary>
    private sealed record Step(T From, Func<T, double, Moment, T> Change, Timing Timing, Binding? Binding = null)
    {
        public T Last => At(Timing.End);

        public T At(Moment time) =>
            Change(From, Timing.FractionAt(time), time < Timing.End ? time : Timing.End);
    }
}
