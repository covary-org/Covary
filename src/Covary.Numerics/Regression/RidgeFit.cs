using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.LinearAlgebra.Factorizations;
using static Covary.Numerics.Regression.RegressionChecks;
using static Covary.Numerics.Regression.Repeats;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Regression;

/// <summary>
/// A regression whose slopes are pulled towards 0 (ridge, or L2 regularisation). It is the line that makes the log
/// likelihood, less $\frac{\lambda}{2} \sum_j (s_j b_j)^2$, as large as possible, where $\lambda$ is the penalty and
/// $b_j$ a slope. For <see cref="LinearRegression"/> that is the smallest sum of squared residuals plus
/// $\lambda \sum_j (s_j b_j)^2$.
/// </summary>
/// <remarks>
/// If the inputs are standardised, $s_j$ is the sample standard deviation of input j, or 1 if it does not vary.
/// Otherwise it is 1, and a change of units changes the pull. The intercept is never pulled. In a line with one
/// standardised input and n points, the slope is $(n - 1) / (n - 1 + \lambda)$ of the plain one.
/// <para>
/// To choose the penalty, try several, such as 0.1, 1, 10 and 100, each with <see cref="CrossValidation"/>. There are
/// no standard errors or p-values, because the slopes are too small on purpose. For a line with an interval for each
/// slope, use <see cref="BayesianLinearRegression"/>.
/// </para>
/// </remarks>
public sealed class RidgeFit
{
    // the line is slopes * (x - meanX) + atMean, which keeps the digits of a large x
    private readonly Vector<double> _meanX;
    private readonly double _atMean;
    private readonly Vector<double> _slopes;
    private readonly Func<double, double> _curve;

    /// <param name="meanX">The place that x is measured from.</param>
    /// <param name="atMean">The value of the line there.</param>
    /// <param name="slopes">The slopes of the line.</param>
    /// <param name="curve">The mean of y for a value of the line.</param>
    internal RidgeFit(Vector<double> meanX, double atMean, Vector<double> slopes, Func<double, double> curve)
    {
        _meanX = meanX;
        _atMean = atMean;
        _slopes = slopes;
        _curve = curve;
        Slopes = slopes[..]; // a copy, because the caller may change it
        Intercept = atMean - slopes.Dot(meanX);
    }

    /// <summary>The value of the line where every input is 0, which may be far from the points.</summary>
    /// <inheritdoc cref="Slopes" path="/remarks" />
    public double Intercept { get; }

    /// <summary>How much the line changes when one input goes up by 1 and the others stay the same.</summary>
    /// <remarks>
    /// The line is that of the model: y itself in <see cref="LinearRegression"/>, the log of the odds in
    /// <see cref="LogisticRegression"/>, and the log of the mean in <see cref="PoissonRegression"/>.
    /// </remarks>
    public Vector<double> Slopes { get; }

    /// <summary>
    /// The mean of y at x: the value of the line, the probability of true, or the mean count for an exposure of 1.
    /// </summary>
    public double Predict(double x) => Predict([x]);

    /// <inheritdoc cref="Predict(double)" />
    public double Predict(ReadOnlySpan<double> x)
    {
        CheckInputCount(x, _meanX.Length);
        CheckFinite(x, nameof(x));

        return _curve(_atMean + _slopes.Dot(Vector<double>.From(x) - _meanX));
    }

    /// <summary>Checks what every model asks for. A single point is enough, because the slopes are then 0.</summary>
    internal static void CheckArguments<T>(
        Matrix<double> x, ReadOnlySpan<T> y, double penalty, ReadOnlySpan<int> repeats)
    {
        CheckSameCount(x, y);
        CheckPositive(penalty, nameof(penalty));
        if (CountPoints(repeats, y.Length) == 0)
            throw new ArgumentException("At least one point is required", nameof(x));
    }

    /// <summary>The fit where the mean of y is a curve of the line, for rows that are already checked.</summary>
    /// <inheritdoc cref="MaximumLikelihoodLine.TryFit" path="/param" />
    internal static RidgeFit Fit<T>(
        Matrix<double> x,
        T[] y,
        int[] repeats,
        double penalty,
        bool standardize,
        double start,
        Func<double, T, double> logLikelihood,
        Func<double, T, (double Residual, double Weight)> derivatives,
        Func<double, double> curve)
    {
        // the penalty holds every slope, so there is always a line
        var rows = PenaltyRows(x, repeats, penalty, standardize);
        var line = MaximumLikelihoodLine.TryFit(x, y, start, logLikelihood, derivatives, rows, out _)!;
        var weights = Vector<double>.Create(y.Length, i => derivatives(line.At(x.Row(i)), y[i]).Weight);
        CheckIsHeld(x, line.MeanX, weights, j => Math.Pow(line.StandardErrorOfSlope(j), 2), penalty);

        return new RidgeFit(line.MeanX, line.AtMean, line.Slopes, curve);
    }

    /// <summary>Checks that the penalty, or the points, hold each slope where rounding cannot move it much.</summary>
    internal static void CheckIsHeld(
        Matrix<double> x, Vector<double> meanX, Vector<double> weights, Func<int, double> variance, double penalty)
    {
        // if two inputs depend on each other, only the penalty and the rounding of x say how they share the slope
        // the variance inflation factor is the variance of a slope times the sum of squares of its input. It is at most
        // 1 for an input on its own, and about n / (2 * penalty) for each of two copies
        // rounding moves the slope by about epsilon times that, and by more if x is far from 0
        for (var j = 0; j < x.Columns; j++)
        {
            var (size, spread) = (0.0, 0.0);
            for (var i = 0; i < x.Rows; i++)
            {
                size += weights[i] * x[i, j] * x[i, j];
                spread += weights[i] * (x[i, j] - meanX[j]) * (x[i, j] - meanX[j]);
            }

            var error = Rounding.MachineEpsilon<double>() * variance(j) * Math.Sqrt(size) * Math.Sqrt(spread);
            if (Conditioning.IsTooUncertain(error, 1.0)) throw NotHeld(penalty);
        }
    }

    internal static CalculationException NotHeld(double penalty) => new(
        $"Some inputs are almost linearly dependent, and a penalty of {penalty} is too small to share the slope out " +
        "among them. Try a larger one, or leave an input out");

    /// <summary>
    /// The matrix P whose $\lVert Pb \rVert^2$ is $\lambda \sum_j (s_j b_j)^2$, for coefficients b that start with the
    /// constant.
    /// </summary>
    internal static Matrix<double> PenaltyRows(Matrix<double> x, int[] repeats, double penalty, bool standardize)
    {
        // a slope of 2 for an input with a deviation of 3 is one of 6 for the standardised input. So pull 6, and x
        // itself can keep its units
        var pulls = Vector<double>.Create(x.Columns, j =>
        {
            if (!standardize) return Math.Sqrt(penalty);

            var (mean, deviation) = MeanAndDeviation(x.Column(j), repeats);
            return Math.Sqrt(penalty) * (Rounding.IsOnlyRounding(deviation, mean) ? 1 : deviation);
        });

        return Matrix<double>.Create(x.Columns, x.Columns + 1, (i, j) => j == i + 1 ? pulls[i] : 0);
    }
}
