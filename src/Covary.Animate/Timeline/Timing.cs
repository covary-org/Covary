using System.Globalization;

namespace Covary.Animate.Timeline;

/// <summary>
/// When a change starts and ends, and how it is spread over the time in between: Ease turns the fraction of the time
/// into the fraction of the change. This is all that an animation tells whoever makes the change.
/// </summary>
internal readonly record struct Timing(Moment Start, Moment End, Func<double, double> Ease)
{
    /// <summary>Its turn among all that is played, or null if the script has set something at once.</summary>
    public Turn? Turn { get; init; }

    /// <summary>For a property that is bound to a function, and could change at any time from then on.</summary>
    public static Timing Since(Moment time) => new(time, Moment.Never, Easing.Linear);

    /// <summary>A change that takes no time.</summary>
    public static Timing Jump(Moment time) => new(time, time, Easing.Linear);

    /// <summary>How much of the change has happened at a time from Start on. After End it stays the same.</summary>
    public double FractionAt(Moment time)
    {
        var elapsed = time >= End ? 1 : time.Since(Start) / End.Since(Start);
        var fraction = Ease(elapsed);
        if (!double.IsFinite(fraction))
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture, $"The easing gives {fraction} at {elapsed}, and must be finite there"));
        }

        // an easing has to give 0 or 1 at both ends, but sin(pi t) is 1e-16 at 1, and a switch would stay on with that
        return elapsed is 0 or 1 ? Math.Round(fraction) : fraction;
    }

    /// <summary>
    /// Whether two changes take no time and are at one moment of the same Play, so that nobody knows which comes first.
    /// </summary>
    public bool IsTogetherWith(Timing other) =>
        Start == End && (other.Start, other.End) == (Start, End)
        && Turn is { } mine && other.Turn is { } its && mine != its && !mine.IsApartFrom(its);

    /// <summary>Whether two changes have been handed to the same Play, and are so written side by side.</summary>
    public bool IsInPlayOf(Timing other) => Turn is { } mine && mine.OfPlay == other.Turn?.OfPlay;

    /// <summary>For messages: from 1 s to 3 s, from 1 s on, or at 1 s.</summary>
    public override string ToString() => Start == End ? $"at {Start}"
        : End == Moment.Never ? $"from {Start} on"
        : $"from {Start} to {End}";
}
