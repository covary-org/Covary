using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// What an animation consists of: one change, or several animations. Times are in seconds, and only rounded for the
/// changes themselves.
/// </summary>
internal abstract class AnimationContent
{
    /// <summary>How long it takes if nobody says.</summary>
    public abstract double Length { get; }

    /// <summary>Adds each change with its time to a list, and gives the time when the last one ends.</summary>
    /// <param name="start">When this content starts.</param>
    /// <param name="stretch">How many times longer than Length it takes.</param>
    /// <param name="easing">For the changes that have none of their own.</param>
    /// <param name="turn">Where it is among all that is played.</param>
    /// <param name="changes">The list to add to.</param>
    public abstract double Place(
        double start,
        double stretch,
        Func<double, double>? easing,
        Turn turn,
        ICollection<TimedChange> changes);
}

/// <summary>A change, when it happens, and what it takes off the scene, if anything.</summary>
internal readonly record struct TimedChange(
    string Name, Timing Timing, Action<Timing> Change, IReadOnlyList<Drawable>? Leaving);

/// <summary>One change. Only whoever made it knows what it does.</summary>
internal sealed class SingleChange(string name, Action<Timing> change, IReadOnlyList<Drawable>? leaving)
    : AnimationContent
{
    public override double Length => 1;

    public override double Place(
        double start,
        double stretch,
        Func<double, double>? easing,
        Turn turn,
        ICollection<TimedChange> changes)
    {
        var end = start + stretch * Length;
        var timing = new Timing(Moment.FromSeconds(start), Moment.FromSeconds(end), easing ?? Easing.Smooth)
        {
            Turn = new Turn(this, Number: 0, turn), // so that no other change has the same
        };
        changes.Add(new TimedChange(name, timing, change, leaving));

        return end;
    }
}

/// <summary>Several animations, where each start follows from the one before.</summary>
internal sealed class Arrangement : AnimationContent
{
    private readonly IReadOnlyList<Animation> _parts;
    private readonly StartOfNext _startOfNext;
    private readonly bool _isInOrder;

    /// <param name="parts">The animations.</param>
    /// <param name="startOfNext">Gives the start of each but the first.</param>
    /// <param name="isInOrder">Whether each is before the next one, also if no time is between them.</param>
    public Arrangement(IReadOnlyList<Animation> parts, StartOfNext startOfNext, bool isInOrder)
    {
        _parts = parts;
        _startOfNext = startOfNext;
        _isInOrder = isInOrder;
        Length = Arrange(start: 0, stretch: 1, (k, start) => start + parts[k].Length);
    }

    /// <summary>When a part starts, from the start and the end of the one before it.</summary>
    public delegate double StartOfNext(double previousStart, double previousEnd, double stretch);

    public override double Length { get; }

    public override double Place(
        double start,
        double stretch,
        Func<double, double>? easing,
        Turn turn,
        ICollection<TimedChange> changes) =>
        Arrange(start, stretch, (k, partStart) => _parts[k].Place(
            partStart, stretch, easing, _isInOrder ? new Turn(this, k, turn) : turn, changes));

    /// <summary>Goes through the parts in order, and gives the time when the last one ends.</summary>
    /// <param name="start">When the first part starts.</param>
    /// <param name="stretch">How many times longer than usual everything takes.</param>
    /// <param name="place">Takes the number of a part and its start, and gives its end.</param>
    private double Arrange(double start, double stretch, Func<int, double, double> place)
    {
        var (previousStart, previousEnd, last) = (start, start, start);
        for (var i = 0; i < _parts.Count; i++)
        {
            // the end of a part is handed on as it is, because working it out again could round to another microsecond
            var partStart = i == 0 ? start : _startOfNext(previousStart, previousEnd, stretch);
            (previousStart, previousEnd) = (partStart, place(i, partStart));
            last = Math.Max(last, previousEnd);
        }

        return last;
    }
}
