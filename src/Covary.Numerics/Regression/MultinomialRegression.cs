using Covary.Numerics.Distributions;
using Covary.Numerics.HypothesisTests;
using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression.Likelihoods;
using Covary.Numerics.Statistics;
using static Covary.Numerics.LinearAlgebra.MatrixChecks;
using static Covary.Numerics.Regression.RegressionChecks;
using static Covary.Numerics.Regression.Repeats;
using static Covary.Numerics.Statistics.CategoryNames;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Regression;

/// <summary>
/// The probability of each of several outcomes without an order at each x, such as walking, cycling or driving to work.
/// Outcome k has a line $z_k = b_{k0} + b_{k1} x_1 + b_{k2} x_2 + \dots$ and the probability
/// $p_k = e^{z_k} / \sum_m e^{z_m}$, fitted by maximum likelihood. One outcome is the reference, whose line is 0. This
/// is multinomial logistic regression, also called softmax regression.
/// </summary>
/// <remarks>
/// When an input goes up by 1, the odds $p_k / p_{ref}$ of an outcome against the reference are multiplied by $e^b$,
/// where b is its slope for that outcome. The points must be independent. The model assumes that the odds between two
/// outcomes stay the same when another one is added or taken away (independence of irrelevant alternatives).
/// <para>
/// With two outcomes it is <see cref="LogisticRegression"/>. For a number of events, use
/// <see cref="PoissonRegression"/>.
/// </para>
/// </remarks>
public sealed class MultinomialRegression
{
    private readonly string[] _outcomes;
    private readonly Matrix<double> _x;
    private readonly (int Outcome, int Repeats)[] _y;

    // for each outcome but the reference, the constant and then the slopes, for standardised inputs
    private readonly Scaling[] _scalings;
    private readonly MaximumLikelihood _fit;

    private MultinomialRegression(
        string[] outcomes,
        Matrix<double> x,
        (int Outcome, int Repeats)[] y,
        Scaling[] scalings,
        MaximumLikelihood fit,
        double logLikelihood)
    {
        _outcomes = outcomes;
        _x = x.Copy();
        _y = y;
        _scalings = scalings;
        _fit = fit;
        LogLikelihood = logLikelihood;
    }

    /// <summary>The names of the outcomes, in the order that was given. The first is the reference.</summary>
    public string[] Outcomes => [.. _outcomes];

    /// <summary>The log of the probability that the model gives to all the outcomes in y together.</summary>
    /// <remarks>It never falls when an input is added. <see cref="TestSlopes"/> says if it rose by enough.</remarks>
    public double LogLikelihood { get; }

    /// <summary>Fits the model to one input. It needs at least one point more than there are outcomes.</summary>
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{string}, ReadOnlySpan{string})" path="/param" />
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{string}, ReadOnlySpan{string})" path="/exception" />
    public static MultinomialRegression Fit(
        ReadOnlySpan<double> x, ReadOnlySpan<string> y, ReadOnlySpan<string> outcomes)
    {
        CheckFinite(x, nameof(x));

        return Fit(Matrix<double>.FromColumns(x.ToArray()), y, outcomes);
    }

    /// <summary>
    /// Fits the model to a table that was already counted, where a row stands for several equal points (frequency
    /// weights). Every answer is that of the rows written out.
    /// </summary>
    /// <param name="x">Where each row was measured.</param>
    /// <param name="y">The outcome there, in the same order as x. Give a row for each outcome that a place had.</param>
    /// <param name="outcomes">The name of every outcome, once each. The others are compared with the first.</param>
    /// <param name="repeats">
    /// How often each row was seen. A row with 0 is left out, and may hold anything. Beside rows that were seen 1,000
    /// times or more, single ones can be too light for the search to end, and then this throws.
    /// </param>
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{string}, ReadOnlySpan{string})" path="/exception" />
    public static MultinomialRegression Fit(
        ReadOnlySpan<double> x, ReadOnlySpan<string> y, ReadOnlySpan<string> outcomes, ReadOnlySpan<int> repeats)
    {
        CheckFinite(Blank(x, repeats, 0), nameof(x));

        return Fit(Matrix<double>.FromColumns(x.ToArray()), y, outcomes, repeats);
    }

    /// <summary>
    /// Fits several inputs at once, with one row in x for each point and one column for each input. Do not add a
    /// column of ones, because the intercepts are fitted for you. The number of points must be at least that of the
    /// inputs and the outcomes together.
    /// </summary>
    /// <param name="x">Where each point was measured. In a matrix, a row is a point and a column is an input.</param>
    /// <param name="y">The outcome there, in the same order as x.</param>
    /// <param name="outcomes">The name of every outcome, once each. The others are compared with the first.</param>
    /// <remarks>
    /// Each must occur in y. The order changes the slopes, but no prediction. The time grows with the number of points
    /// and the squares of the numbers of outcomes and inputs.
    /// </remarks>
    /// <exception cref="CalculationException">
    /// The inputs separate an outcome from others, so steeper lines are always more likely, and none are the most
    /// likely. An overlap of less than about 1e-12 of the spread of the inputs counts as none. Or an input does not
    /// vary, or is a linear combination of the others, to within about 1e-14 of its size. Or the search does not end,
    /// which can happen if two inputs are almost equal, or one point is very far from the others.
    /// </exception>
    public static MultinomialRegression Fit(
        Matrix<double> x, ReadOnlySpan<string> y, ReadOnlySpan<string> outcomes) =>
        Fit(x, y, outcomes, SeenOnce(y.Length));

    /// <summary>
    /// Fits several inputs at once to a table that was already counted, where a row stands for several equal points
    /// (frequency weights). Every answer is that of the rows written out.
    /// </summary>
    /// <inheritdoc cref="Fit(ReadOnlySpan{double}, ReadOnlySpan{string}, ReadOnlySpan{string}, ReadOnlySpan{int})"
    /// path="/param" />
    /// <inheritdoc cref="Fit(Matrix{double}, ReadOnlySpan{string}, ReadOnlySpan{string})" path="/exception" />
    public static MultinomialRegression Fit(
        Matrix<double> x, ReadOnlySpan<string> y, ReadOnlySpan<string> outcomes, ReadOnlySpan<int> repeats)
    {
        CheckOutcomes(outcomes);
        CheckSameCount(x, y);
        var points = CountPoints(repeats, y.Length);
        if (points < x.Columns + outcomes.Length)
            throw new ArgumentException(
                $"At least {x.Columns + outcomes.Length} points are required, but there are {points}. With fewer, " +
                "some lines separate the outcomes whatever y is", nameof(x));
        var seen = NumbersOfSeen(repeats);
        CheckFinite(Blank(x, seen), nameof(x));

        var names = outcomes.ToArray();
        var values = new (int Outcome, int Repeats)[seen.Length];
        for (var row = 0; row < seen.Length; row++)
        {
            var i = seen[row];
            values[row] = (Array.IndexOf(names, y[i]), repeats[i]);
            if (values[row].Outcome < 0)
                throw new ArgumentException(
                    $"y[{i}] is {(y[i] is null ? "missing" : $"'{y[i]}'")}, which is not one of the outcomes: " +
                    string.Join(", ", names), nameof(y));
        }

        for (var k = 0; k < names.Length; k++)
        {
            if (!values.Any(value => value.Outcome == k))
                throw new ArgumentException(
                    $"'{names[k]}' is never the outcome in y, so its probability cannot be fitted. Leave it out of " +
                    "the outcomes", nameof(outcomes));
        }

        return FitRows(Pick(x, seen), values, names);
    }

    private static void CheckOutcomes(ReadOnlySpan<string> outcomes)
    {
        if (outcomes.Length < 2)
            throw new ArgumentException(
                $"At least two outcomes are required, but there are {outcomes.Length}", nameof(outcomes));

        for (var k = 0; k < outcomes.Length; k++)
        {
            if (string.IsNullOrWhiteSpace(outcomes[k]))
                throw new ArgumentException($"outcomes[{k}] is missing", nameof(outcomes));
        }

        CheckNoneAlike(outcomes.ToArray(), nameof(outcomes), nameof(outcomes));
    }

    /// <summary>The fit to rows that were each seen at least once.</summary>
    private static MultinomialRegression FitRows(
        Matrix<double> x, (int Outcome, int Repeats)[] y, string[] outcomes)
    {
        CheckIndependent(x);

        // standardised, large inputs such as timestamps keep their digits, and no unit counts for more than another
        Scaling[] scalings = [.. Enumerable.Range(0, x.Columns).Select(j => Scaling.Fit(x.Column(j).AsSpan()))];
        var width = x.Columns + 1;
        var rows = Matrix<double>.Create(x.Rows, width, (i, j) => j == 0 ? 1 : scalings[j - 1].Apply(x[i, j - 1]));
        var likelihood = new MultinomialLikelihood(rows, y, outcomes.Length);

        // start with the share of each outcome at every point: with slopes of 0, p_k / p_0 = e^constant
        double[] counts = [.. outcomes.Select((_, k) => y.Sum(value => value.Outcome == k ? value.Repeats : 0.0))];
        var start = Vector<double>.Create((outcomes.Length - 1) * width, c =>
            c % width == 0 ? Math.Log(counts[c / width + 1] / counts[0]) : 0);

        if (MaximumLikelihood.TryFit(likelihood, start, penalty: null, out var endless) is not { } fit)
        {
            var (outcome, input) = MostMoved(endless!, outcomes.Length, width);
            throw new CalculationException(
                $"Input {input} separates '{outcomes[outcome]}' from another outcome, alone or with other inputs, so " +
                "no slopes are the most likely. Leave the input out, or merge the outcomes");
        }

        var logLikelihood = likelihood.LogLikelihoods(likelihood.LinesAt(fit.Coefficients)).Sum();

        return new MultinomialRegression(outcomes, x, y, scalings, fit, logLikelihood);
    }

    /// <summary>
    /// The outcome and the input whose slope a move changes most, compared with the mean of all outcomes, so that it
    /// can be the reference too.
    /// </summary>
    private static (int Outcome, int Input) MostMoved(Vector<double> move, int outcomes, int width)
    {
        var slopes = Matrix<double>.Create(outcomes, width - 1, (k, j) => k == 0 ? 0 : move[(k - 1) * width + j + 1]);

        return Enumerable.Range(0, outcomes)
            .SelectMany(k => Enumerable.Range(0, width - 1).Select(j => (Outcome: k, Input: j)))
            .MaxBy(at => Math.Abs(slopes[at.Outcome, at.Input] - slopes.Column(at.Input).AsSpan().Mean()));
    }

    /// <summary>
    /// The log of the odds of an outcome against the reference where every input is 0, which may be far from the
    /// points.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such outcome, or it is the reference.</exception>
    public double Intercept(string outcome)
    {
        var constant = _fit.Coefficients[FirstOf(outcome)];

        return constant - Slopes(outcome).Dot(Vector<double>.Create(_x.Columns, j => _scalings[j].Offset));
    }

    /// <summary>
    /// How much the log of the odds of an outcome against the reference changes when one input goes up by 1 and the
    /// others stay. For two other outcomes, take the difference of their slopes.
    /// </summary>
    /// <inheritdoc cref="Intercept" path="/exception" />
    public Vector<double> Slopes(string outcome)
    {
        var first = FirstOf(outcome);

        return Vector<double>.Create(_x.Columns, j => _fit.Coefficients[first + 1 + j] / _scalings[j].Scale);
    }

    /// <summary>
    /// The probability of each outcome at x, in the order of <see cref="Outcomes"/>. They add up to 1.
    /// </summary>
    /// <remarks>Far from the points they are a guess, because nothing there shows how the lines go on.</remarks>
    public Vector<double> Predict(double x) => Predict([x]);

    /// <summary>
    /// The probability of each outcome at one point, which has a value for each input. They are in the order of
    /// <see cref="Outcomes"/>, and add up to 1.
    /// </summary>
    /// <inheritdoc cref="Predict(double)" path="/remarks" />
    public Vector<double> Predict(ReadOnlySpan<double> x)
    {
        CheckInputCount(x, _x.Columns);
        CheckFinite(x, nameof(x));

        var lines = new double[_outcomes.Length]; // the first is the reference, and stays 0
        for (var k = 1; k < lines.Length; k++)
        {
            var first = FirstOf(_outcomes[k]);
            lines[k] = _fit.Coefficients[first];
            for (var j = 0; j < x.Length; j++) lines[k] += _fit.Coefficients[first + 1 + j] * _scalings[j].Apply(x[j]);
        }

        return Vector<double>.From(MultinomialLikelihood.Probabilities(lines));
    }

    // ----- how sure we are of the slopes ------

    /// <summary>
    /// How far the slope of an input for an outcome is likely to be from the true one: about the standard deviation it
    /// would have if we could draw y again many times. Inputs are counted from 0.
    /// </summary>
    /// <inheritdoc cref="Intercept" path="/exception" />
    public double StandardErrorOfSlope(string outcome, int input)
    {
        var slope = FirstOf(outcome) + 1 + input;
        CheckInput(input, _x.Columns);

        return _fit.StandardErrorOf(
            Vector<double>.Create(_fit.Coefficients.Length, c => c == slope ? 1 / _scalings[input].Scale : 0));
    }

    /// <summary>
    /// A confidence interval for the true slope of an input for an outcome. <c>Math.Exp</c> of both ends gives one for
    /// the number that multiplies the odds against the reference. Inputs are counted from 0.
    /// </summary>
    /// <inheritdoc cref="Intercept" path="/exception" />
    public ConfidenceInterval ConfidenceIntervalForSlope(string outcome, int input, double confidence)
    {
        var standardError = StandardErrorOfSlope(outcome, input);
        CheckInsideZeroToOne(confidence, nameof(confidence));

        var slope = Slopes(outcome)[input];
        var margin = Normal.Standard.Quantile((1 + confidence) / 2) * standardError;

        return new ConfidenceInterval(slope - margin, slope + margin, confidence);
    }

    /// <summary>
    /// Wald's test of whether an input matters for an outcome against the reference, while the others stay in: the null
    /// hypothesis is that this slope is 0. Inputs are counted from 0.
    /// </summary>
    /// <remarks>
    /// Another reference gives another answer. To ask whether an input matters at all, use <see cref="TestSlopes"/>,
    /// with <c>2..3</c> for input 2. That one also finds the steepest slopes, which this one can miss, because their
    /// standard errors are large too (the Hauck-Donner effect).
    /// </remarks>
    /// <inheritdoc cref="Intercept" path="/exception" />
    public HypothesisTestResult<Normal> TestSlope(string outcome, int input)
    {
        var standardError = StandardErrorOfSlope(outcome, input);
        var z = Slopes(outcome)[input] / standardError;

        return new(z, 2 * Normal.Standard.ProbabilityAbove(Math.Abs(z)), Normal.Standard);
    }

    /// <summary>
    /// The likelihood ratio test of whether one or more inputs matter for any outcome, while the others stay in: the
    /// null hypothesis is that all their slopes are 0, for every outcome. Inputs are counted from 0.
    /// </summary>
    /// <inheritdoc cref="LinearRegression.TestSlopes" path="/param" />
    /// <returns>Twice what the log likelihood loses without the inputs, and its p-value.</returns>
    /// <remarks>
    /// The answer is the same for every reference. With few points the p-value is a little too small, as in
    /// <see cref="LogisticRegression.TestSlopes"/>.
    /// </remarks>
    public HypothesisTestResult<ChiSquared> TestSlopes(Range inputs)
    {
        var (first, count) = CheckInputs(inputs, _x.Columns);

        // each input has a slope for every outcome but the reference, and if the true ones are 0, each of those adds
        // about the square of a standard normal (Wilks 1938). Rounding could take the sum below 0
        var without = FitRows(WithoutInputs(_x, first, count), _y, _outcomes);
        var chiSquared = Math.Max(2 * (LogLikelihood - without.LogLikelihood), 0);

        return HypothesisTest.AboveChiSquared(chiSquared, count * (_outcomes.Length - 1));
    }

    /// <summary>Where the coefficients of an outcome start: its constant, and then its slopes.</summary>
    private int FirstOf(string outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        var number = Array.IndexOf(_outcomes, outcome);
        if (number < 0)
            throw new ArgumentException(
                $"There is no outcome '{outcome}'. The outcomes are {string.Join(", ", _outcomes)}", nameof(outcome));
        if (number == 0)
            throw new ArgumentException(
                $"'{outcome}' is the reference, so it has no slopes of its own. To compare it with another outcome, " +
                "take that one's slopes, or fit with another outcome first", nameof(outcome));

        return (number - 1) * (_x.Columns + 1);
    }
}
