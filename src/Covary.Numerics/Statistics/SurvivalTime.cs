using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Statistics;

/// <summary>
/// How long one subject was followed, and whether the event happened then: a death, a machine that fails, a loan that
/// defaults. If it had not happened yet, the time is censored, and the event comes later, if ever.
/// </summary>
/// <remarks>
/// Measure every time from the subject's own start, such as the day of the loan, in one unit. Leaving out the censored
/// ones makes the times look too short, because the longest are censored most often.
/// </remarks>
public readonly record struct SurvivalTime
{
    private SurvivalTime(double time, bool isEvent)
    {
        CheckNotNegative(time, nameof(time));

        Time = time;
        IsEvent = isEvent;
    }

    /// <summary>The time of the event, or the last time at which it had not happened yet.</summary>
    public double Time { get; }

    /// <summary>True if the event happened at this time, and false if the time is censored.</summary>
    public bool IsEvent { get; }

    /// <summary>The event happened at this time.</summary>
    /// <param name="time">Finite, and at least 0.</param>
    public static SurvivalTime EventAt(double time) => new(time, isEvent: true);

    /// <summary>The event had not happened yet at this time, and nothing is known after it.</summary>
    /// <param name="time">Finite, and at least 0.</param>
    public static SurvivalTime CensoredAt(double time) => new(time, isEvent: false);
}
