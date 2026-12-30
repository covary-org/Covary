using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Statistics;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Regression;

/// <summary>
/// The survival function $S(t) = P(T > t)$ that a model predicts for one subject: the probability that the event comes
/// later than t. It falls at the times of the events that the model was fitted to. <see cref="KaplanMeier"/> gives the
/// one of a whole group.
/// </summary>
public sealed class SurvivalCurve
{
    // the times of the events in increasing order, and the log of the cumulative hazard from each to the next
    private readonly double[] _times;
    private readonly double[] _logHazards;
    private readonly double _logRisk; // of the subject, which is added to all of them

    internal SurvivalCurve(double[] times, double[] logHazards, double logRisk, double lastTime)
    {
        _times = times;
        _logHazards = logHazards;
        _logRisk = logRisk;
        LastTime = lastTime;
    }

    /// <summary>The longest time of any subject in the fit. The curve is not known after it.</summary>
    public double LastTime { get; }

    /// <summary>
    /// S(t), the probability that the event comes after this time. It is 1 before the first event, and at the time of
    /// an event it has fallen already.
    /// </summary>
    /// <param name="time">At most <see cref="LastTime"/>.</param>
    public double ProbabilityAbove(double time)
    {
        CheckNotNaN(time, nameof(time));
        if (time > LastTime)
            throw new ArgumentOutOfRangeException(
                nameof(time), time, $"time must be at most {LastTime}, because nobody was followed for longer");

        // if the time is not one of these, this is ~(the place of the next one)
        var place = Array.BinarySearch(_times, time);
        if (place < 0) place = ~place - 1;

        return place < 0 ? 1 : ProbabilityAt(place);
    }

    /// <summary>
    /// The first time by which the event has come with this probability, where $S(t) \le 1 - p$. The median is
    /// <c>Quantile(0.5)</c>.
    /// </summary>
    /// <param name="probability">Above 0 and below 1.</param>
    /// <exception cref="CalculationException">The curve does not fall that far by the last time.</exception>
    public double Quantile(double probability)
    {
        CheckInsideZeroToOne(probability, nameof(probability));

        for (var i = 0; i < _times.Length; i++)
        {
            if (ProbabilityAt(i) <= 1 - probability) return _times[i];
        }

        throw new CalculationException(
            $"The curve only falls to {ProbabilityAbove(LastTime):G3} by the last time, {LastTime}, so the time " +
            $"where it reaches {1 - probability:G3} is not known");
    }

    private double ProbabilityAt(int place) => Math.Exp(-Math.Exp(_logHazards[place] + _logRisk));
}
