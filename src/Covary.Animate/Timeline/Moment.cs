using System.Globalization;

namespace Covary.Animate.Timeline;

/// <summary>A time in the film, in whole microseconds from its start.</summary>
/// <remarks>
/// In a double, 0.1 + 0.2 is a little more than 0.3, so a change that ends there would seem to overlap one that starts
/// at 0.3.
/// </remarks>
internal readonly record struct Moment(long Microseconds) : IComparable<Moment>
{
    /// <summary>The latest there is, in seconds: 30 years. A double still has every microsecond then.</summary>
    public const double Latest = 1e9;

    /// <summary>For what has no end yet.</summary>
    public static Moment Never { get; } = new(long.MaxValue);

    private const double MicrosecondsPerSecond = 1e6;

    public double Seconds => Microseconds / MicrosecondsPerSecond;

    /// <summary>The nearest microsecond. Throws if it is after Latest.</summary>
    public static Moment FromSeconds(double seconds)
    {
        if (seconds > Latest)
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, $"A film can go on until {Latest} s");

        return new Moment((long)Math.Round(seconds * MicrosecondsPerSecond));
    }

    /// <summary>The last moment before this one, when nothing that starts here has begun.</summary>
    public Moment JustBefore => new(Microseconds - 1);

    /// <summary>The seconds between two times, rounded only once.</summary>
    public double Since(Moment earlier) => new Moment(Microseconds - earlier.Microseconds).Seconds;

    public int CompareTo(Moment other) => Microseconds.CompareTo(other.Microseconds);

    public static bool operator <(Moment a, Moment b) => a.Microseconds < b.Microseconds;

    public static bool operator >(Moment a, Moment b) => a.Microseconds > b.Microseconds;

    public static bool operator <=(Moment a, Moment b) => a.Microseconds <= b.Microseconds;

    public static bool operator >=(Moment a, Moment b) => a.Microseconds >= b.Microseconds;

    /// <summary>For messages, such as 2.5 s.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Seconds} s");
}
