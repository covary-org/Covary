using Covary.Numerics.LinearAlgebra;
using static Covary.Numerics.LinearAlgebra.NumberSize;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>
/// How likely the values y are, where each depends on a line at its own point and on nothing else, such as a yes or no
/// with the probability that a curve gives to its line.
/// </summary>
internal sealed class LineLikelihood<T> : ILikelihood
{
    // a move of the line this much smaller than at another point is only the rounding of the move that was given
    private const double OnlyRounding = 1e-12;

    // and one this much smaller than the lengths of the row and the move is only the rounding of their product here
    private const double RoundingOfProduct = 1e-14;

    // the points along the axes, and how many of the axes move the line at a point that holds it
    private readonly Matrix<double> _design;
    private readonly int _held;

    // 1 / the largest value along each axis, which takes out its unit, and the length of each row after that
    private readonly Vector<double> _scales;
    private readonly Vector<double> _lengths;

    private readonly T[] _y;
    private readonly Func<double, T, double> _logLikelihood;
    private readonly Func<double, T, (double Residual, double Weight)> _derivatives;

    /// <param name="rows">One row for each point: a one for the constant, and then the inputs.</param>
    /// <param name="y">One value for each point.</param>
    /// <param name="logLikelihood">
    /// The log of the probability of one y, for the line at its point. At an infinite line where y cannot happen, it is
    /// minus infinity or NaN.
    /// </param>
    /// <param name="derivatives">
    /// How that changes with the line: the residual is its first derivative, and -weight the second.
    /// </param>
    public LineLikelihood(
        Matrix<double> rows,
        T[] y,
        Func<double, T, double> logLikelihood,
        Func<double, T, (double Residual, double Weight)> derivatives)
    {
        _y = y;
        _logLikelihood = logLikelihood;
        _derivatives = derivatives;

        // a count above 0 holds the line, because at infinity and at minus infinity it cannot happen. A count of 0, a
        // yes and a no each allow one of the two
        var isHeld = Array.ConvertAll(y, value =>
            !IsPossible(double.NegativeInfinity, value) && !IsPossible(double.PositiveInfinity, value));
        (Axes, _design, _held) = SplitAxes(rows, isHeld);

        var units = Qr<double>.DivideByLargest(_design.Transpose());
        _scales = Vector<double>.Create(units.Length, j => 1 / units[j]);
        _lengths = Vector<double>.Create(y.Length, i => ScaledRow(i).Norm);
    }

    /// <summary>
    /// The axes that the coefficients here go along, one in each column. Mostly they are the inputs themselves.
    /// </summary>
    public Matrix<double> Axes { get; }

    public Vector<double> LinesAt(Vector<double> coefficients) => _design * coefficients;

    public double[] LogLikelihoods(Vector<double> lines) =>
        [.. _y.Select((value, i) => _logLikelihood(lines[i], value))];

    public IEnumerable<LeastSquares> LeastSquaresAt(Vector<double> lines)
    {
        // if the line at a point moves by m, the log likelihood there grows by about
        //   residual * m - weight * m^2 / 2 = -weight / 2 * (residual / weight - m)^2 + a constant
        // so the best moves make sum_i(weight_i * (residual_i / weight_i - m_i)^2) smallest: weighted least squares
        // multiply each row by root(weight), and it is a plain one
        // for a count of 6 where the mean is 4, residual = 2 and weight = 4, so m = 0.5 and the mean becomes 6.6
        (double Residual, double Weight)[] points = [.. _y.Select((value, i) => _derivatives(lines[i], value))];

        // where the curve is sure, residual and weight both round to 0. The floor avoids 0 / 0, and the point has no
        // say
        var roots = Vector<double>.Create(points.Length, i => Math.Sqrt(Math.Max(points[i].Weight, 1e-300)));
        var target = Vector<double>.Create(points.Length, i => points[i].Residual / roots[i]);

        return [new LeastSquares(_design.ScaleRows(roots), target)];
    }

    public Vector<double>? EndlessPartOf(Vector<double> move)
    {
        // repeated for ever, a move takes the line at a point to infinity or minus infinity. The log likelihood bends
        // down everywhere, so if it is finite even at that end, it never falls on the way. If that holds at every
        // point, each repeat makes y more likely, and no line is the most likely
        //
        // Newton's move is close to such a move, if there is one, but also takes other points a little the wrong way.
        // So find a point that goes wrong, take out the part of the move along its row, which leaves the line there
        // alone, and look again. Only the inputs decide what is left, and no rounding of large counts
        // for a no at 0, and a yes and a no at 1, the move (-2, 4) changes the lines by -2, 2 and 2. The last goes
        // wrong, so take out 1 times its row (1, 1). The rest, (-3, 3), changes them by -3, 0 and 0, for ever
        //
        // the directions taken out are orthonormal, so there is at most one for each axis. The first are the axes that
        // move the line at the points that hold it
        var takenOut = Enumerable.Range(0, _held)
            .Select(held => Vector<double>.Create(move.Length, j => j == held ? 1 : 0)).ToList();
        var left = TakeOut(Vector<double>.Create(move.Length, j => move[j] / _scales[j]));
        var rounding = OnlyRounding * left.Norm;

        while (left.Norm > rounding)
        {
            var part = left.PointwiseMultiply(_scales);
            var moves = LinesAt(part);
            var largest = LargestMagnitude(moves);
            var wrong = Enumerable.Range(0, _y.Length).FirstOrDefault(
                i => Math.Abs(moves[i]) > OnlyRounding * largest
                    && Math.Abs(moves[i]) > RoundingOfProduct * _lengths[i] * left.Norm
                    && !IsPossible(moves[i] > 0 ? double.PositiveInfinity : double.NegativeInfinity, _y[i]),
                defaultValue: -1);
            if (wrong < 0) return part;

            // what is left is at right angles to all that was taken out, so a row that it moves along is not made of
            // that alone, and gives a direction of its own
            var direction = TakeOut(ScaledRow(wrong));
            takenOut.Add(direction / direction.Norm);
            left = TakeOut(left);
        }

        return null;

        // twice, because what the first time leaves can be small beside its rounding
        Vector<double> TakeOut(Vector<double> from) => takenOut.Concat(takenOut)
            .Aggregate(from, (rest, direction) => rest - rest.Dot(direction) * direction);
    }

    private Vector<double> ScaledRow(int point) => Vector<double>.From(_design.Row(point)).PointwiseMultiply(_scales);

    private bool IsPossible(double line, T value) => double.IsFinite(_logLikelihood(line, value));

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

        // the inputs can have any units, so divide each by its largest value first. A penalty allows fewer points than
        // inputs, and then rows of 0 make up the number, as Svd gives no more axes than there are rows
        var units = Qr<double>.DivideByLargest(rows.Transpose());
        var holding = Matrix<double>.Create(
            Math.Max(rows.Rows, rows.Columns),
            rows.Columns,
            (i, j) => i < rows.Rows && isHeld[i] ? rows[i, j] / units[j] : 0);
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
            var largest = LargestMagnitude(design.Column(k));
            for (var i = 0; i < design.Rows; i++)
            {
                if (Math.Abs(design[i, k]) <= OnlyRounding * largest) design[i, k] = 0;
            }
        }

        return (axes, design, held);
    }
}
