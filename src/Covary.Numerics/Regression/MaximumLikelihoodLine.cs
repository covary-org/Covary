using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression.Likelihoods;
using Covary.Numerics.Statistics;
using static Covary.Numerics.Regression.RegressionChecks;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Regression;

/// <summary>
/// The line = Intercept + Slopes[0] * x0 + Slopes[1] * x1 + ... that makes the values y the most likely, where each y
/// has a probability that depends on the line at its point. A curve turns the line into that probability, or a mean.
/// This is a generalised linear model, and the curve is the inverse of its link.
/// </summary>
internal sealed class MaximumLikelihoodLine
{
    // the constant and then the slopes, for inputs measured from their means
    private readonly Vector<double> _coefficients;

    // the fit goes along axes of its own, which are the columns of this
    private readonly MaximumLikelihood _fit;
    private readonly Matrix<double> _axes;

    private MaximumLikelihoodLine(Vector<double> meanX, MaximumLikelihood fit, Matrix<double> axes)
    {
        MeanX = meanX;
        _fit = fit;
        _axes = axes;
        _coefficients = axes * fit.Coefficients;

        Slopes = _coefficients[1..];
        Intercept = _coefficients[0] - Slopes.Dot(meanX);
    }

    public double Intercept { get; }
    public Vector<double> Slopes { get; }

    /// <summary>The mean of each input, and the value of the line there.</summary>
    public Vector<double> MeanX { get; }
    public double AtMean => _coefficients[0];

    /// <summary>
    /// Finds the line. It gives null if an input separates the points, so that no line is the most likely, and says
    /// which one.
    /// </summary>
    /// <param name="x">One row for each point and one column for each input, which must be independent.</param>
    /// <param name="y">One value for each point.</param>
    /// <param name="start">The line to start from, the same at every point.</param>
    /// <param name="logLikelihood">The log of the probability of one y, as in <see cref="LineLikelihood{T}"/>.</param>
    /// <param name="derivatives">Its first derivative for the line, and minus the second.</param>
    /// <param name="penalty">
    /// Null, or a matrix P that takes |P * b|^2 / 2 from the log likelihood, where b is the constant and then the
    /// slopes. If it pulls every slope, no input can separate the points.
    /// </param>
    /// <param name="separating">The input that separates the points, or -1.</param>
    public static MaximumLikelihoodLine? TryFit<T>(
        Matrix<double> x,
        T[] y,
        double start,
        Func<double, T, double> logLikelihood,
        Func<double, T, (double Residual, double Weight)> derivatives,
        Matrix<double>? penalty,
        out int separating)
    {
        // measured from their means, large inputs such as timestamps keep their digits
        var meanX = Vector<double>.Create(x.Columns, j => x.Column(j).AsSpan().Mean());
        var rows = Matrix<double>.Create(
            x.Rows, x.Columns + 1, (i, j) => j == 0 ? 1 : x[i, j - 1] - meanX[j - 1]);
        var likelihood = new LineLikelihood<T>(rows, y, logLikelihood, derivatives);

        // start with the constant alone: it goes as far along each axis as that axis goes along the constant
        var constant = Vector<double>.Create(rows.Columns, k => start * likelihood.Axes[0, k]);
        var alongAxes = penalty is null ? null : penalty * likelihood.Axes;
        var fit = MaximumLikelihood.TryFit(likelihood, constant, alongAxes, out var endless);

        separating = endless is null ? -1 : InputThatMoves(rows, likelihood.Axes * endless);

        return fit is null ? null : new MaximumLikelihoodLine(meanX, fit, likelihood.Axes);
    }

    /// <summary>The line at a point with one value for each input.</summary>
    public double At(ReadOnlySpan<double> x) => _coefficients.Dot(FromMean(x));

    // ----- how sure we are of the line, if the variance of each y is its weight ------

    public double StandardErrorAt(ReadOnlySpan<double> x) => StandardErrorOf(FromMean(x));

    public double StandardErrorOfSlope(int input)
    {
        CheckInput(input, Slopes.Length);

        var onlyThisSlope = Vector<double>.Create(_coefficients.Length, j => j == input + 1 ? 1 : 0);

        return StandardErrorOf(onlyThisSlope);
    }

    /// <summary>The standard error of a sum of the constant and the slopes, each times its entry in row.</summary>
    private double StandardErrorOf(Vector<double> row) => _fit.StandardErrorOf(_axes.Transpose() * row);

    /// <summary>A row like those of the design: a one for the constant, and then the inputs from their means.</summary>
    private Vector<double> FromMean(ReadOnlySpan<double> x)
    {
        CheckInputCount(x, MeanX.Length);
        CheckFinite(x, nameof(x));

        return Vector<double>.Concat(Vector<double>.From([1]), Vector<double>.From(x) - MeanX);
    }

    /// <summary>The input that moves the line most over its own spread.</summary>
    private static int InputThatMoves(Matrix<double> design, Vector<double> move) =>
        Enumerable.Range(0, design.Columns - 1)
            .MaxBy(j => Math.Abs(move[j + 1]) * design.Column(j + 1).AsSpan().SampleStandardDeviation());
}
