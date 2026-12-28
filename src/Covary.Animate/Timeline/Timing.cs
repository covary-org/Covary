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
    /// Whether it cannot be told which of two that take no time comes first, as they are at the same moment of a Play.
    /// </summary>
    public bool IsTogetherWith(Timing other) =>
        Start == End && (other.Start, other.End) == (Start, End)
        && Turn is { } mine && other.Turn is { } its && !mine.IsApartFrom(its);

    /// <summary>For messages: from 1 s to 3 s, or at 1 s.</summary>
    public override string ToString() => Start == End ? $"at {Start}" : $"from {Start} to {End}";
}
