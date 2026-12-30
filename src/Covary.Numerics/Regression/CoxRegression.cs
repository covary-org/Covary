using Covary.Numerics.Distributions;
using Covary.Numerics.HypothesisTests;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression.Likelihoods;
using Covary.Numerics.Statistics;
using static Covary.Numerics.LinearAlgebra.MatrixChecks;
using static Covary.Numerics.Regression.RegressionChecks;
using static Covary.Numerics.Regression.Repeats;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Regression;

/// <summary>
/// How inputs change the time until an event, such as a failure, when it has not happened to everybody yet. The hazard,
/// the rate of events among those who are left, is $h(t) = h_0(t) e^{b_1 x_1 + b_2 x_2 + \dots}$, where $h_0$ can have
/// any shape. This is Cox's proportional hazards model, fitted by partial likelihood. Events at the same time are
/// counted by Efron's method.
/// </summary>
/// <remarks>
/// When an input goes up by 1, the hazard is multiplied by $e^b$, where b is its slope, and by the same at all times.
/// To check that, fit once with everybody who lasts longer than some t censored at t, and once to those with a longer
/// time than t alone. The two should have about the same slopes.
/// <para>
/// The subjects must be independent, and being censored must say nothing about when the event would have come. Events
/// count as simultaneous only if their times are exactly equal, so round times that come from a calculation.
/// </para>
/// </remarks>
public sealed class CoxRegression
{
    private readonly Matrix<double> _x;
    private readonly (SurvivalTime Time, int Repeats)[] _subjects;
    private readonly Scaling[] _scalings;
    private readonly MaximumLikelihood _fit; // for standardised inputs

    // the times of the events in increasing order, and the log of the cumulative hazard for the mean of every input
    private readonly double[] _times;
    private readonly double[] _logHazards;
    private readonly double _lastTime;

    private CoxRegression(
        Matrix<double> x, (SurvivalTime Time, int Repeats)[] subjects, Scaling[] scalings, CoxLikelihood likelihood,
        MaximumLikelihood fit)
    {
        _x = x.Copy();
        _subjects = subjects;
        _scalings = scalings;
        _fit = fit;
        _times = [.. subjects.Where(one => one.Time.IsEvent).Select(one => one.Time.Time).Distinct().Order()];
        _lastTime = subjects.Max(one => one.Time.Time);

        var lines = likelihood.LinesAt(fit.Coefficients);
        _logHazards = likelihood.LogHazards(lines);
        Array.Reverse(_logHazards); // it has the latest first
        Slopes = Vector<double>.Create(x.Columns, SlopeOf);
        LogLikelihood = likelihood.LogLikelihoods(lines).Sum();
    }

    /// <summary>How much the log of the hazard changes when one input goes up by 1 and the others stay.</summary>
    public Vector<double> Slopes { get; }

    /// <summary>
    /// The log of the partial likelihood: how likely it was that the events came to these subjects in this order.
    /// </summary>
    /// <remarks>It never falls when an input is added. <see cref="TestSlopes"/> says if it rose by enough.</remarks>
    public double LogLikelihood { get; }

    /// <summary>Fits the model to one input, which has to vary.</summary>
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{SurvivalTime})" path="/param" />
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{SurvivalTime})" path="/exception" />
    public static CoxRegression Fit(ReadOnlySpan<double> x, ReadOnlySpan<SurvivalTime> times)
    {
        CheckFinite(x, nameof(x));

        return Fit(Matrix<double>.FromColumns(x.ToArray()), times);
    }

    /// <summary>
    /// Fits the model to a table that was already counted, where a row stands for several equal subjects (frequency
    /// weights). Every answer is that of the rows written out.
    /// </summary>
    /// <param name="x">The input of each row.</param>
    /// <param name="times">The time of each row, in the same order as x.</param>
    /// <param name="repeats">
    /// How often each row was seen. A row with 0 is left out, and may hold anything. Beside rows that were seen 1,000
    /// times or more, single ones can be too light for the search to end, and then this throws.
    /// </param>
    /// <remarks>
    /// A row with an event that was seen 3 times is 3 events at the same time, and the time that the fit takes grows
    /// with the number of events.
    /// </remarks>
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{SurvivalTime})" path="/exception" />
    public static CoxRegression Fit(
        ReadOnlySpan<double> x, ReadOnlySpan<SurvivalTime> times, ReadOnlySpan<int> repeats)
    {
        CheckFinite(Blank(x, repeats, 0), nameof(x));

        return Fit(Matrix<double>.FromColumns(x.ToArray()), times, repeats);
    }

    /// <summary>
    /// Fits several inputs at once, with one row in x for each subject and one column for each input. Do not add a
    /// column of ones: it would raise the hazard of everybody, and only differences between subjects count here.
    /// </summary>
    /// <param name="x">The inputs of each subject, as they were at time 0. In a matrix, a row is a subject.</param>
    /// <param name="times">How long each subject was followed, and whether the event happened then.</param>
    /// <exception cref="CalculationException">
    /// The inputs put the events in order: at each one, nobody still at risk has a higher hazard than the subject who
    /// has it. So steeper slopes are always more likely, and none are the most likely (a monotone likelihood). Or among
    /// those at risk at the first event an input does not vary, or is a linear combination of the others, to within
    /// about 1e-14 of its size. Or the search does not end, which can happen if two inputs are almost equal.
    /// </exception>
    public static CoxRegression Fit(Matrix<double> x, ReadOnlySpan<SurvivalTime> times) =>
        Fit(x, times, SeenOnce(times.Length));

    /// <inheritdoc cref="Fit(ReadOnlySpan{double}, ReadOnlySpan{SurvivalTime}, ReadOnlySpan{int})" />
    public static CoxRegression Fit(
        Matrix<double> x, ReadOnlySpan<SurvivalTime> times, ReadOnlySpan<int> repeats)
    {
        if (x.Columns == 0)
            throw new ArgumentException(
                "At least one input is required. Without one, KaplanMeier gives the curve of the group", nameof(x));
        if (x.Rows != times.Length)
            throw new ArgumentException($"x has {x.Rows} subjects, but times has {times.Length}", nameof(times));
        var subjects = CountPoints(repeats, times.Length, nameof(times));
        if (subjects < x.Columns + 1)
            throw new ArgumentException(
                $"At least {x.Columns + 1} subjects are required, but there are {subjects}", nameof(x));
        var seen = NumbersOfSeen(repeats);
        CheckFinite(Blank(x, seen), nameof(x));

        (SurvivalTime Time, int Repeats)[] rows = [.. Pick(times, seen).Zip(Pick(repeats, seen))];
        if (!rows.Any(row => row.Time.IsEvent))
            throw new ArgumentException("Every time is censored, but at least one event is required", nameof(times));

        return FitRows(Pick(x, seen), rows);
    }

    /// <summary>The fit to rows that were each seen at least once.</summary>
    private static CoxRegression FitRows(Matrix<double> x, (SurvivalTime Time, int Repeats)[] subjects)
    {
        (x, subjects) = AtRiskAtFirstEvent(x, subjects);

        var (likelihood, scalings) = LikelihoodOf(x, subjects);
        var fit = MaximumLikelihood.TryFit(likelihood, new Vector<double>(x.Columns), penalty: null, out var endless)
            ?? throw new CalculationException(
                $"Input {MostMoved(endless!)} puts the events in order without a mistake, alone or with others: at " +
                "each one, nobody still at risk has a higher hazard. So no slope is the most likely. Leave it out");

        return new CoxRegression(x, subjects, scalings, likelihood, fit);

        // in units of the spread of each input
        static int MostMoved(Vector<double> move) => Enumerable.Range(0, move.Length).MaxBy(j => Math.Abs(move[j]));
    }

    private static (CoxLikelihood Likelihood, Scaling[] Scalings) LikelihoodOf(
        Matrix<double> x, (SurvivalTime Time, int Repeats)[] subjects)
    {
        // measured from their means, large inputs such as timestamps keep their digits
        Scaling[] scalings = [.. Enumerable.Range(0, x.Columns).Select(j => Scaling.Fit(x.Column(j).AsSpan()))];
        var standardised = Matrix<double>.Create(x.Rows, x.Columns, (i, j) => scalings[j].Apply(x[i, j]));

        return (new CoxLikelihood(standardised, subjects), scalings);
    }

    /// <summary>
    /// The subjects without those who were censored before the first event. They have no say, so not in the scale of an
    /// input either.
    /// </summary>
    private static (Matrix<double> X, (SurvivalTime Time, int Repeats)[] Subjects) AtRiskAtFirstEvent(
        Matrix<double> x, (SurvivalTime Time, int Repeats)[] subjects)
    {
        var first = subjects.Where(one => one.Time.IsEvent).Min(one => one.Time.Time);
        int[] atRisk = [.. Enumerable.Range(0, subjects.Length).Where(i => subjects[i].Time.Time >= first)];
        x = Pick(x, atRisk);
        try
        {
            CheckIndependent(x);
        }
        catch (CalculationException error) when (atRisk.Length < subjects.Length)
        {
            throw new CalculationException(
                $"Only those still at risk at the first event, at {first}, say something about a slope. Among them: " +
                error.Message, error);
        }

        return (x, Pick<(SurvivalTime Time, int Repeats)>(subjects, atRisk));
    }

    /// <summary>
    /// How many times the hazard of one subject is that of another, at any time: $e^{b \cdot (x - r)}$ for the inputs x
    /// and those of the reference, r.
    /// </summary>
    public double HazardRatio(double x, double reference) => HazardRatio([x], [reference]);

    /// <inheritdoc cref="HazardRatio(double, double)" />
    public double HazardRatio(ReadOnlySpan<double> x, ReadOnlySpan<double> reference)
    {
        CheckInputCount(x, Slopes.Length);
        CheckFinite(x, nameof(x));
        if (reference.Length != x.Length)
            throw new ArgumentException(
                $"x has {x.Length} inputs, but reference has {reference.Length}", nameof(reference));
        CheckFinite(reference, nameof(reference));

        var log = 0.0;
        for (var j = 0; j < x.Length; j++) log += SlopeOf(j) * (x[j] - reference[j]);

        return Math.Exp(log);
    }

    /// <summary>
    /// The survival curve of a subject with this input. For the probability that the event comes by time 12, take
    /// <c>1 - fit.Predict(x).ProbabilityAbove(12)</c>.
    /// </summary>
    /// <remarks>
    /// It is $S(t) = e^{-H(t)}$, with Efron's estimate of the cumulative hazard H. Far from the subjects of the fit it
    /// is a guess, because nothing there shows how the hazard goes on.
    /// </remarks>
    public SurvivalCurve Predict(double x) => Predict([x]);

    /// <summary>
    /// The survival curve of a subject, who has a value for each input. For the probability that the event comes by
    /// time 12, take <c>1 - fit.Predict(x).ProbabilityAbove(12)</c>.
    /// </summary>
    /// <inheritdoc cref="Predict(double)" path="/remarks" />
    public SurvivalCurve Predict(ReadOnlySpan<double> x)
    {
        CheckInputCount(x, _scalings.Length);
        CheckFinite(x, nameof(x));

        var line = 0.0;
        for (var j = 0; j < x.Length; j++) line += _fit.Coefficients[j] * _scalings[j].Apply(x[j]);

        return new SurvivalCurve(_times, _logHazards, line, _lastTime);
    }

    // ----- how sure we are of the slopes ------

    /// <summary>
    /// How far the slope of an input is likely to be from the true one: about the standard deviation it would have if
    /// we could draw the times again many times. Inputs are counted from 0.
    /// </summary>
    public double StandardErrorOfSlope(int input)
    {
        CheckInput(input, _scalings.Length);

        return _fit.StandardErrorOf(
            Vector<double>.Create(_scalings.Length, j => j == input ? 1 / _scalings[input].Scale : 0));
    }

    /// <summary>
    /// A confidence interval for the true slope of an input. <c>Math.Exp</c> of both ends gives one for the number that
    /// multiplies the hazard. Inputs are counted from 0.
    /// </summary>
    public ConfidenceInterval ConfidenceIntervalForSlope(int input, double confidence)
    {
        var standardError = StandardErrorOfSlope(input);
        CheckInsideZeroToOne(confidence, nameof(confidence));

        var margin = Normal.Standard.Quantile((1 + confidence) / 2) * standardError;

        return new ConfidenceInterval(SlopeOf(input) - margin, SlopeOf(input) + margin, confidence);
    }

    /// <summary>
    /// Wald's test of whether an input matters while the others stay in: the null hypothesis is that its slope is 0.
    /// Inputs are counted from 0.
    /// </summary>
    /// <remarks>
    /// It can miss even the steepest slopes, because their standard errors are large too (the Hauck-Donner effect). Use
    /// <see cref="TestSlopes"/> then, with <c>2..3</c> for input 2.
    /// </remarks>
    public HypothesisTestResult<Normal> TestSlope(int input)
    {
        var standardError = StandardErrorOfSlope(input);
        var z = SlopeOf(input) / standardError;

        return new(z, 2 * Normal.Standard.ProbabilityAbove(Math.Abs(z)), Normal.Standard);
    }

    /// <summary>
    /// The likelihood ratio test of whether one or more inputs matter, while the others stay in: the null hypothesis is
    /// that all their slopes are 0. Inputs are counted from 0.
    /// </summary>
    /// <inheritdoc cref="LinearRegression.TestSlopes" path="/param" />
    /// <returns>Twice what the log likelihood loses without the inputs, and its p-value.</returns>
    /// <remarks>
    /// Use it for a category, which has several columns. For one category alone it asks what
    /// <see cref="HypothesisTest.LogRank"/> asks. With few events the p-value is a little too small: with 7 of them, it
    /// is 0.05 or less in about 7% of samples where the input does not matter.
    /// </remarks>
    public HypothesisTestResult<ChiSquared> TestSlopes(Range inputs)
    {
        var (first, count) = CheckInputs(inputs, _x.Columns);

        // Wilks (1938), as in LogisticRegression. Rounding could take it below 0
        var chiSquared = Math.Max(2 * (LogLikelihood - LogLikelihoodWithout()), 0);

        return HypothesisTest.AboveChiSquared(chiSquared, count);

        double LogLikelihoodWithout()
        {
            var x = WithoutInputs(_x, first, count);
            if (x.Columns > 0) return FitRows(x, _subjects).LogLikelihood;

            // without any input, everybody at risk is equally likely to have the event, and there is nothing to fit
            var likelihood = new CoxLikelihood(x, _subjects);

            return likelihood.LogLikelihoods(new Vector<double>(_subjects.Length)).Sum();
        }
    }

    // from the fit and not from Slopes, which the caller may change
    private double SlopeOf(int input) => _fit.Coefficients[input] / _scalings[input].Scale;
}
