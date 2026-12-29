using Covary.Numerics.LinearAlgebra;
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
    // a move of the line this much smaller than at another point is only rounding
    private const double OnlyRounding = 1e-12;

    // the constant and then the slopes, for inputs measured from their means
    private readonly Vector<double> _meanX;
    private readonly Vector<double> _coefficients;

    // the points along the axes of the search, each multiplied by the root of its weight at this line
    private readonly Matrix<double> _axes;
    private readonly Qr<double> _weighted;

    private MaximumLikelihoodLine(
        Vector<double> meanX, Vector<double> coefficients, Matrix<double> axes, Qr<double> weighted)
    {
        _meanX = meanX;
        _coefficients = coefficients;
        _axes = axes;
        _weighted = weighted;

        Slopes = coefficients[1..];
        Intercept = coefficients[0] - Slopes.Dot(meanX);
    }

    public double Intercept { get; }
    public Vector<double> Slopes { get; }

    /// <summary>
    /// Newton's method, which solves a weighted least squares in each step (iteratively reweighted least squares). It
    /// gives null if an input separates the points, so that no line is the most likely, and says which one.
    /// </summary>
    /// <param name="x">One row for each point and one column for each input, which must be independent.</param>
    /// <param name="y">One value for each point.</param>
    /// <param name="start">The line to start from, the same at every point.</param>
    /// <param name="logLikelihood">
    /// The log of the probability of one y, for the line at its point. At an infinite line where y cannot happen, it is
    /// minus infinity or NaN.
    /// </param>
    /// <param name="derivatives">
    /// How that changes with the line: the residual is its first derivative, and -weight the second.
    /// </param>
    /// <param name="separating">The input that separates the points, or -1.</param>
    public static MaximumLikelihoodLine? TryFit<T>(
        Matrix<double> x,
        T[] y,
        double start,
        Func<double, T, double> logLikelihood,
        Func<double, T, (double Residual, double Weight)> derivatives,
        out int separating)
    {
        // measured from their means, large inputs such as timestamps keep their digits
        var meanX = Vector<double>.Create(x.Columns, j => x.Column(j).AsSpan().Mean());
        var rows = Matrix<double>.Create(
            x.Rows, x.Columns + 1, (i, j) => j == 0 ? 1 : x[i, j - 1] - meanX[j - 1]);
        var coefficients = Vector<double>.Create(rows.Columns, j => j == 0 ? start : 0);

        // a count above 0 holds the line, because at infinity and at minus infinity it cannot happen. A count of 0, a
        // yes and a no each allow one of the two
        var isHeld = Array.ConvertAll(y, value =>
            !IsPossible(double.NegativeInfinity, value) && !IsPossible(double.PositiveInfinity, value));
        var (axes, design, held) = SplitAxes(rows, isHeld);

        // samples that are hard but have an answer need up to about 30 steps
        for (var step = 0; step < 100; step++)
        {
            // if the line at a point moves by m, the log likelihood there grows by about
            //   residual * m - weight * m^2 / 2 = -weight / 2 * (residual / weight - m)^2 + a constant
            // so the best moves make sum_i(weight_i * (residual_i / weight_i - m_i)^2) smallest: weighted least squares
            // multiply each row by root(weight), and it is a plain one
            // for a count of 6 where the mean is 4, residual = 2 and weight = 4, so m = 0.5 and the mean becomes 6.6
            var line = rows * coefficients;
            var points = DerivativesAt(line);
            var roots = RootsOfWeights(points);
            if (Qr<double>.TryFactorize(design.ScaleRows(roots), out _) is not { } qr) break;

            var move = qr.SolveOnce(Vector<double>.Create(y.Length, i => points[i].Residual / roots[i]));
            var moves = design * move;
            var change = moves.AsSpan().ToArray().Max(Math.Abs);

            // each step about squares the error, so after this one it is far below 1e-5
            if (change < 1e-5)
            {
                // the standard errors need the weights at the answer, and not those of one step before it
                var answer = coefficients + axes * move;
                var weighted = design.ScaleRows(RootsOfWeights(DerivativesAt(rows * answer)));
                if (Qr<double>.TryFactorize(weighted, out _) is not { } atAnswer) break;

                separating = -1;
                return new MaximumLikelihoodLine(meanX, answer, axes, atAnswer);
            }

            // only a move that leaves the line at the points that hold it can go on for ever
            var free = Vector<double>.Create(move.Length, j => j < held ? 0 : move[j]);
            if (CanRepeatForEver(design * free))
            {
                separating = InputThatMoves(rows, axes * free);
                return null;
            }

            // the parabola is only close to the log likelihood near here, so halve a step that overshoots and makes y
            // less likely. By 1e-12 of it that may be only rounding
            var length = 1.0;
            var before = y.Select((value, i) => logLikelihood(line[i], value)).ToArray();
            var least = before.Sum() - 1e-12 * before.Sum(Math.Abs);
            while (y.Select((value, i) => logLikelihood(line[i] + length * moves[i], value)).Sum() < least) length /= 2;

            coefficients += length * (axes * move);
        }

        throw new CalculationException(
            "No answer was found. Two inputs may be almost equal, or one value very far from the others");

        (double Residual, double Weight)[] DerivativesAt(Vector<double> line) =>
            [.. y.Select((value, i) => derivatives(line[i], value))];

        // where the curve is sure, residual and weight both round to 0. The floor avoids 0 / 0, and the point has no
        // say
        static Vector<double> RootsOfWeights((double Residual, double Weight)[] points) =>
            Vector<double>.Create(points.Length, i => Math.Sqrt(Math.Max(points[i].Weight, 1e-300)));

        bool IsPossible(double line, T value) => double.IsFinite(logLikelihood(line, value));

        bool CanRepeatForEver(Vector<double> moves)
        {
            // repeated for ever, a move takes the line at a point to infinity or minus infinity. The log likelihood
            // bends down everywhere, so if it is finite even at that end, it never falls on the way. If that holds at
            // every point, each repeat makes y more likely, and no line is the most likely
            var largest = moves.AsSpan().ToArray().Max(Math.Abs);

            return largest > 0 && Enumerable.Range(0, y.Length).All(i =>
                Math.Abs(moves[i]) <= OnlyRounding * largest
                || IsPossible(moves[i] > 0 ? double.PositiveInfinity : double.NegativeInfinity, y[i]));
        }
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
    private double StandardErrorOf(Vector<double> row) => Math.Sqrt(_weighted.Leverage(_axes.Transpose() * row));

    /// <summary>
    /// Axes to search along, one in each column, and the points along them. Only the first axes, as many as Held, move
    /// the line at a point that holds it.
    /// </summary>
    private static (Matrix<double> Axes, Matrix<double> Design, int Held) SplitAxes(
        Matrix<double> rows, bool[] isHeld)
    {
        // mostly no point holds the line, or they hold it along every axis, and then the inputs themselves will do
        var inputs = Matrix<double>.Identity(rows.Columns);
        if (!isHeld.Contains(true)) return (inputs, rows, 0);
        if (!isHeld.Contains(false)) return (inputs, rows, rows.Columns);

        // the inputs can have any units, so divide each by its largest value first
        var units = Vector<double>.Create(rows.Columns, j => LargestIn(rows, j));
        var holding = Matrix<double>.Create(
            rows.Rows, rows.Columns, (i, j) => isHeld[i] ? rows[i, j] / units[j] : 0);
        if (Qr<double>.TryFactorize(holding, out _) is not null) return (inputs, rows, rows.Columns);

        // with those rows = U * S * V^T, a move along column k of V changes the line there by s_k * U_k, which is
        // nothing where s_k is 0
        var svd = Svd<double>.Factorize(holding);
        var held = svd.Values.ToArray().Count(value => value > OnlyRounding * svd.Values[0]);

        // what the other axes have there is rounding, so make it 0. Beside a count of a million, 1e-16 of its weight
        // is more than all the weight of a point where the mean is 1e-12
        var axes = Matrix<double>.Create(
            rows.Columns, rows.Columns, (j, k) => svd.RightVectors[j, k] / units[j]);
        var design = rows * axes;
        for (var k = held; k < axes.Columns; k++)
        {
            var largest = LargestIn(design, k);
            for (var i = 0; i < design.Rows; i++)
            {
                if (Math.Abs(design[i, k]) <= OnlyRounding * largest) design[i, k] = 0;
            }
        }

        return (axes, design, held);

        static double LargestIn(Matrix<double> matrix, int column) =>
            matrix.Column(column).AsSpan().ToArray().Max(Math.Abs);
    }

    /// <summary>A row like those of the design: a one for the constant, and then the inputs from their means.</summary>
    private Vector<double> FromMean(ReadOnlySpan<double> x)
    {
        CheckInputCount(x, _meanX.Length);
        CheckFinite(x, nameof(x));

        return Vector<double>.Concat(Vector<double>.From([1]), Vector<double>.From(x) - _meanX);
    }

    /// <summary>The input that moves the line most over its own spread.</summary>
    private static int InputThatMoves(Matrix<double> design, Vector<double> move) =>
        Enumerable.Range(0, design.Columns - 1)
            .MaxBy(j => Math.Abs(move[j + 1]) * design.Column(j + 1).AsSpan().SampleStandardDeviation());
}
