using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// A change that takes time. Making one does nothing: hand it to Play or Start, once. It takes 1 second, and starts and
/// stops gently, unless you say otherwise.
/// </summary>
/// <remarks>Over, After and With give a new one, and leave the old one as it was.</remarks>
public sealed class Animation
{
    // far more than rounding, and far less than anybody could see
    private const double EasingTolerance = 1e-9;

    private readonly AnimationContent _content;

    internal Animation(string name, AnimationContent content, Animator? animator)
    {
        Name = name;
        _content = content;
        Animator = animator;
    }

    private Animation(Animation original) : this(original.Name, original._content, original.Animator)
    {
        Delay = original.Delay;
        Stretch = original.Stretch;
        Ease = original.Ease;
    }

    /// <summary>For messages, such as Dot.MoveTo.</summary>
    internal string Name { get; }

    /// <summary>The one of its scene. Null if there is nothing in it.</summary>
    internal Animator? Animator { get; }

    /// <summary>In seconds and with its delay, unless it is part of something that is stretched.</summary>
    internal double Length => Delay + Stretch * _content.Length;

    /// <summary>When it is over, or null while it has not been played.</summary>
    internal Moment? End { get; private set; }

    private double Delay { get; init; }

    // Over is kept as a factor, so one change and several animations are timed in the same way
    private double Stretch { get; init; } = 1;

    private Func<double, double>? Ease { get; init; }

    /// <summary>
    /// How long it takes, without the wait of After. For several together this is the whole of it, and the parts keep
    /// their proportions. Throws if the parts take no time, as they cannot be stretched.
    /// </summary>
    public Animation Over(double seconds)
    {
        ValueChecks.CheckNotNegative(seconds, nameof(seconds));
        if (_content.Length == 0 && seconds > 0)
            throw new InvalidOperationException($"Nothing in {Name} takes any time, so it cannot be stretched");

        return InPlaceOfThis(new Animation(this) { Stretch = _content.Length == 0 ? 1 : seconds / _content.Length });
    }

    /// <summary>Waits before it starts. If it waits already, it waits for both.</summary>
    public Animation After(double seconds)
    {
        ValueChecks.CheckNotNegative(seconds, nameof(seconds));

        return InPlaceOfThis(new Animation(this) { Delay = Delay + seconds });
    }

    /// <summary>
    /// How the change is spread over the time: one from <see cref="Easing"/>, or a function of your own that
    /// gives 0 at 0, and 1 or 0 at 1. For several together, each part that has none yet takes it.
    /// </summary>
    public Animation With(Func<double, double> easing)
    {
        ArgumentNullException.ThrowIfNull(easing);
        var (first, last) = Animator?.FindEnds(easing) ?? (easing(0), easing(1));
        if (!IsNear(first, 0))
            throw new ArgumentException($"The easing gives {first} at 0, but must give 0", nameof(easing));
        if (!IsNear(last, 1) && !IsNear(last, 0))
            throw new ArgumentException($"The easing gives {last} at 1, but must give 1 or 0", nameof(easing));

        return InPlaceOfThis(new Animation(this) { Ease = easing });

        static bool IsNear(double value, double target) => Math.Abs(value - target) <= EasingTolerance;
    }

    /// <summary>All start at the same time.</summary>
    public static Animation Together(params IEnumerable<Animation> animations) =>
        Arrange(nameof(Together), animations, (start, _, _) => start, isInOrder: false);

    /// <summary>Each starts when the one before it is over.</summary>
    public static Animation InTurn(params IEnumerable<Animation> animations) =>
        Arrange(nameof(InTurn), animations, (_, end, _) => end, isInOrder: true);

    /// <summary>Each starts this many seconds after the one before it started.</summary>
    public static Animation Staggered(double secondsApart, params IEnumerable<Animation> animations)
    {
        ValueChecks.CheckNotNegative(secondsApart, nameof(secondsApart));

        return Arrange(
            nameof(Staggered),
            animations,
            (start, _, stretch) => start + stretch * secondsApart,
            isInOrder: secondsApart > 0);
    }

    /// <summary>The changes in it and when they happen, if it starts at a time. Throws the second time.</summary>
    internal IReadOnlyList<TimedChange> Schedule(Moment start, Turn turn)
    {
        var changes = new List<TimedChange>();
        Place(start.Seconds, stretch: 1, easing: null, turn, changes);

        return changes;
    }

    /// <summary>Adds its changes to those of a larger animation, and gives the time when it ends, in seconds.</summary>
    internal double Place(
        double start,
        double stretch,
        Func<double, double>? easing,
        Turn turn,
        ICollection<TimedChange> changes)
    {
        if (End is not null)
            throw new InvalidOperationException($"{Name} is played twice. Make a new one for each time");

        var end = _content.Place(start + stretch * Delay, stretch * Stretch, Ease ?? easing, turn, changes);
        End = Moment.FromSeconds(end);

        return end;
    }

    private static Animation Arrange(
        string name,
        IEnumerable<Animation> animations,
        Arrangement.StartOfNext startOfNext,
        bool isInOrder)
    {
        ArgumentNullException.ThrowIfNull(animations);
        Animation[] parts = [.. animations];
        var missing = Array.IndexOf(parts, null);
        if (missing >= 0) throw new ArgumentException($"animations[{missing}] is null", nameof(animations));
        var animators = parts.Select(part => part.Animator).OfType<Animator>().Distinct().ToArray();
        if (animators.Length > 1)
            throw new ArgumentException("The animations belong to different scenes", nameof(animations));

        var whole = new Animation(name, new Arrangement(parts, startOfNext, isInOrder), animators.SingleOrDefault());
        whole.Animator?.Replace(parts, whole);

        return whole;
    }

    private Animation InPlaceOfThis(Animation changed)
    {
        Animator?.Replace([this], changed);

        return changed;
    }
}
