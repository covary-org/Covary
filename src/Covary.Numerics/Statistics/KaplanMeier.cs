using Covary.Numerics.Distributions;
using Covary.Numerics.HypothesisTests;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Statistics;

/// <summary>
/// The Kaplan-Meier estimate of the survival function $S(t) = P(T > t)$: the probability that an event, such as a
/// failure, comes later than t, from subjects of whom some have not had it yet. It is a curve that falls at each event.
/// </summary>
/// <remarks>
/// Assumes that the subjects are independent, and that being censored says nothing about when the event would have
/// come. A loan that is repaid early can never default, so it breaks this: if it counts as censored, the curve
/// overstates how many default. To compare several groups, use <see cref="HypothesisTest.LogRank"/>.
/// <para>
/// Events count as simultaneous only if their times are exactly equal, so round times that come from a calculation.
/// </para>
/// </remarks>
public sealed class KaplanMeier
{
    private readonly double[] _times;
    private readonly KaplanMeierStep[] _steps;

    private KaplanMeier(double[] times, KaplanMeierStep[] steps)
    {
        _times = times;
        _steps = steps;
        Steps = _steps.AsReadOnly();
    }

    /// <summary>
    /// The times of the events in increasing order, each with the curve from there to the next. To draw it, start at a
    /// probability of 1 at time 0, go across to each step and then down, and at the end across to
    /// <see cref="LastTime"/>.
    /// </summary>
    public IReadOnlyList<KaplanMeierStep> Steps { get; }

    /// <summary>The longest time of any subject. The curve is not known after it, unless it is 0 by then.</summary>
    public double LastTime => _times[^1];

    /// <summary>Estimates the curve from one time for each subject, in any order.</summary>
    public static KaplanMeier Fit(ReadOnlySpan<SurvivalTime> times)
    {
        if (times.IsEmpty) throw new ArgumentException("At least one time is required", nameof(times));

        var subjects = times.ToArray();
        double[] all = [.. subjects.Select(subject => subject.Time).Order()];
        double[] events = [.. subjects.Where(subject => subject.IsEvent).Select(subject => subject.Time).Order()];

        // to get past time t, a subject has to get past each event time up to t. Of the n still at risk at one of them,
        // d have the event, so a share of 1 - d / n gets past it, and S(t) is the product of those shares
        // a subject censored at 5 was at risk until 5, so it counts for an event at 5, and for none after that
        //
        // for the times 1, 2+, 3 and 4+, where + is censored, S falls to 3/4 at 1 and to 3/4 * 1/2 = 3/8 at 3
        var steps = new List<KaplanMeierStep>();
        var probability = 1.0;
        var relativeVariance = 0.0;
        var before = 0;
        for (var i = 0; i < events.Length;)
        {
            var time = events[i];
            var first = i;
            while (i < events.Length && events[i] == time) i++;
            while (all[before] < time) before++;

            double d = i - first;
            double n = all.Length - before;
            probability *= (n - d) / n;

            // the log of S is a sum, so the variances of its terms add up. A share p of n has a variance of
            // p * (1 - p) / n, and its log has that over p^2, which is d / (n * (n - d)). This is Greenwood's formula
            // if d = n, S is 0 from here on, and so is the standard error
            relativeVariance += d / (n * (n - d));
            var standardError = d == n ? 0 : probability * Math.Sqrt(relativeVariance);
            steps.Add(new KaplanMeierStep(time, (int)n, (int)d, probability, standardError));
        }

        return new KaplanMeier(all, [.. steps]);
    }

    /// <summary>
    /// S(t), the probability that the event comes after this time. It is 1 before the first event, and at the time of
    /// an event it has fallen already.
    /// </summary>
    /// <param name="time">At most <see cref="LastTime"/>, unless the curve is 0 there.</param>
    public double ProbabilityAbove(double time) => StepAt(time)?.ProbabilityAbove ?? 1;

    /// <summary>
    /// The standard error of <see cref="ProbabilityAbove"/>, by Greenwood's formula. It is 0 where the curve is 1 or 0,
    /// although that is no more certain than the rest.
    /// </summary>
    /// <param name="time">At most <see cref="LastTime"/>, unless the curve is 0 there.</param>
    public double StandardErrorAt(double time) => StepAt(time)?.StandardError ?? 0;

    /// <summary>How many subjects had neither had the event nor been censored before this time.</summary>
    public int AtRisk(double time)
    {
        CheckNotNaN(time, nameof(time));

        return _times.Length - CountFirst(_times, other => other < time);
    }

    /// <summary>
    /// The first time by which this share of the subjects has had the event, where $S(t) \le 1 - p$. The median is
    /// <c>Quantile(0.5)</c>.
    /// </summary>
    /// <param name="probability">Above 0 and below 1.</param>
    /// <exception cref="CalculationException">The curve does not fall that far by the last time.</exception>
    public double Quantile(double probability)
    {
        CheckInsideZeroToOne(probability, nameof(probability));

        // 3/4 * 2/3 should be 1/2, and may round to just above it. Every step rounds twice, by half a gap at 1 or less
        for (var i = 0; i < _steps.Length; i++)
        {
            var rounding = (i + 1) * Rounding.MachineEpsilon<double>();
            if (_steps[i].ProbabilityAbove <= 1 - probability + rounding) return _steps[i].Time;
        }

        throw new CalculationException(
            $"The curve only falls to {ProbabilityAbove(LastTime):G3} by the last time, {LastTime}, so the time " +
            $"where it reaches {1 - probability:G3} is not known");
    }

    /// <summary>
    /// A confidence interval for S at this one time. It is the log-log interval: symmetric for $\log(-\log S)$, which
    /// keeps S between 0 and 1.
    /// </summary>
    /// <param name="time">At most <see cref="LastTime"/>, unless the curve is 0 there.</param>
    /// <param name="confidence">How often such an interval contains the true value, such as 0.95.</param>
    /// <remarks>
    /// Where few are left at risk it holds less often than it says. For 20 subjects of whom 60% are censored, a 95%
    /// interval where S is 0.2 contains it in about 86% of the samples that last that long.
    /// </remarks>
    /// <exception cref="CalculationException">
    /// The curve is still 1 at this time, or already 0, where Greenwood's formula gives no width.
    /// </exception>
    public ConfidenceInterval ConfidenceIntervalAt(double time, double confidence)
    {
        CheckInsideZeroToOne(confidence, nameof(confidence));
        if (StepAt(time) is not { } step)
        {
            var left = AtRisk(time);
            throw new CalculationException(
                $"No event has happened by {time}, so the standard error is 0 and gives no interval. For the {left} " +
                $"still at risk there is ConfidenceInterval.ForProportion({left}, {left}, {confidence})");
        }

        if (step.ProbabilityAbove == 0)
            throw new CalculationException(
                $"The curve is 0 from {step.Time} on, so the standard error is 0 and gives no interval");

        return IntervalAt(step, confidence);
    }

    /// <summary>
    /// A confidence interval for <see cref="Quantile"/>, by Brookmeyer and Crowley: the times at which the interval for
    /// S contains $1 - p$. The upper end is infinite if the times are too short to limit it.
    /// </summary>
    /// <param name="probability">Above 0 and below 1. The median has 0.5.</param>
    /// <param name="confidence">How often such an interval contains the true value, such as 0.95.</param>
    /// <exception cref="CalculationException">The times are too few or too short to limit the lower end.</exception>
    public ConfidenceInterval ConfidenceIntervalForQuantile(double probability, double confidence)
    {
        CheckInsideZeroToOne(probability, nameof(probability));
        CheckInsideZeroToOne(confidence, nameof(confidence));

        double? lower = null;
        foreach (var step in _steps.Where(step => step.ProbabilityAbove > 0))
        {
            var interval = IntervalAt(step, confidence);
            if (interval.Lower <= 1 - probability) lower ??= step.Time;
            if (interval.Upper <= 1 - probability) return new ConfidenceInterval(lower!.Value, step.Time, confidence);
        }

        return new ConfidenceInterval(
            lower ?? throw new CalculationException(
                $"Even the lower end of the interval for the curve stays above {1 - probability:G3}, so the times do " +
                "not limit this quantile"),
            double.PositiveInfinity,
            confidence);
    }

    private static ConfidenceInterval IntervalAt(KaplanMeierStep step, double confidence)
    {
        // S +- z * error can end below 0 or above 1, but log(-log(S)) can be any number. Its derivative is
        // 1 / (S * log(S)), so that is what the standard error is multiplied by
        // log(-log(S)) + shift becomes S^exp(shift). As S is below 1, the larger power is the lower end
        var s = step.ProbabilityAbove;
        var shift = Normal.Standard.Quantile((1 + confidence) / 2) * step.StandardError / (s * -Math.Log(s));

        return new ConfidenceInterval(Math.Pow(s, Math.Exp(shift)), Math.Pow(s, Math.Exp(-shift)), confidence);
    }

    /// <summary>The last step at or before this time, or null before the first event.</summary>
    private KaplanMeierStep? StepAt(double time)
    {
        CheckNotNaN(time, nameof(time));
        if (time > LastTime && (_steps.Length == 0 || _steps[^1].ProbabilityAbove > 0))
            throw new ArgumentOutOfRangeException(
                nameof(time), time, $"time must be at most {LastTime}, where the last subject was censored");

        var steps = CountFirst(_steps, step => step.Time <= time);

        return steps == 0 ? null : _steps[steps - 1];
    }

    /// <summary>How many of the items pass, if those that do all come first. This is a binary search.</summary>
    private static int CountFirst<T>(T[] items, Func<T, bool> passes)
    {
        var (low, high) = (0, items.Length);
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (passes(items[middle])) low = middle + 1;
            else high = middle;
        }

        return low;
    }
}

/// <summary>One fall of a <see cref="KaplanMeier"/> curve. Together they are the life table.</summary>
/// <param name="Time">The time of one or more events.</param>
/// <param name="AtRisk">How many had neither had the event nor been censored before this time.</param>
/// <param name="Events">How many of them had the event at this time.</param>
/// <param name="ProbabilityAbove">The curve from this time to the next step.</param>
/// <param name="StandardError">The standard error of ProbabilityAbove, by Greenwood's formula.</param>
public readonly record struct KaplanMeierStep(
    double Time, int AtRisk, int Events, double ProbabilityAbove, double StandardError);
