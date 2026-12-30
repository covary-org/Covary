using System.Numerics.Tensors;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>
/// How likely the outcomes y are, where each outcome k has a line of its own at each point and the probability
/// $p_k = e^{z_k} / \sum_m e^{z_m}$. Only the differences between lines count, so that of outcome 0, the reference, is
/// always 0. The coefficients are those of outcome 1, then those of outcome 2, and so on.
/// </summary>
/// <param name="rows">
/// One row for each point: a one for the constant, and then the inputs, standardised so that all are of a size.
/// </param>
/// <param name="y">The number of the outcome of each row, and how many points it stands for.</param>
/// <param name="outcomes">How many outcomes there are.</param>
internal sealed class MultinomialLikelihood(Matrix<double> rows, (int Outcome, int Repeats)[] y, int outcomes)
    : ILikelihood
{
    /// <summary>The lines of all outcomes at point 0, then those at point 1, and so on.</summary>
    public Vector<double> LinesAt(Vector<double> coefficients)
    {
        var lines = new double[rows.Rows * outcomes];
        for (var i = 0; i < rows.Rows; i++) LinesAt(i, coefficients).CopyTo(lines, i * outcomes);

        return Vector<double>.From(lines);
    }

    /// <summary>The line of each outcome at one point.</summary>
    private double[] LinesAt(int point, Vector<double> coefficients)
    {
        var lines = new double[outcomes]; // the first is the reference, and stays 0
        for (var k = 1; k < outcomes; k++)
            lines[k] = TensorPrimitives.Dot(rows.Row(point), CoefficientsOf(k, coefficients.AsSpan()));

        return lines;
    }

    public double[] LogLikelihoods(Vector<double> lines) =>
        [.. y.Select((value, i) => value.Repeats * LogProbability(AtPoint(lines, i), value.Outcome))];

    /// <summary>The probability of each outcome, from their lines at one point.</summary>
    public static double[] Probabilities(ReadOnlySpan<double> lines)
    {
        // measured from the largest line, no exp is above 1
        var p = new double[lines.Length];
        var largest = TensorPrimitives.Max(lines);
        for (var k = 0; k < p.Length; k++) p[k] = Math.Exp(lines[k] - largest);

        var sum = p.Sum();
        for (var k = 0; k < p.Length; k++) p[k] /= sum;

        return p;
    }

    public IEnumerable<LeastSquares> LeastSquaresAt(Vector<double> lines)
    {
        // at one point, the first derivative of log(p_y) for the lines is e_y - p, where e_k is 1 at outcome k and 0
        // elsewhere. The second is -(diag(p) - p * p^T), minus the covariance of an outcome drawn with these p. As p
        // adds up to 1, both are sums over pairs of outcomes:
        //   e_y - p = sum_m(p_m * (e_y - e_m))
        //   diag(p) - p * p^T = sum_{k < m}(p_k * p_m * (e_m - e_k) * (e_m - e_k)^T)
        // so each pair is a small least squares of its own, for how a move changes line m - line k
        var roots = new Matrix<double>(outcomes, rows.Rows);
        for (var i = 0; i < rows.Rows; i++)
        {
            // where p_k rounds to 0, the floor avoids 0 / 0, and the point has no say
            var p = Probabilities(AtPoint(lines, i));
            for (var k = 0; k < outcomes; k++) roots[k, i] = Math.Sqrt(Math.Max(p[k], 1e-300));
        }

        for (var k = 0; k < outcomes - 1; k++) yield return PairsOf(k, roots);
    }

    /// <summary>The pairs of outcome k with each later one, on top of each other, for all the coefficients.</summary>
    private LeastSquares PairsOf(int k, Matrix<double> roots)
    {
        LeastSquares[] pairs = [.. Enumerable.Range(k + 1, outcomes - 1 - k).Select(m => PairOf(k, m, roots))];
        var height = pairs[0].Rows.Rows;
        var a = new Matrix<double>(pairs.Length * height, (outcomes - 1) * rows.Columns);
        var target = new Vector<double>(a.Rows);
        for (var i = 0; i < a.Rows; i++)
        {
            // line m - line k has the coefficients of m, less those of k. The reference has none
            var (pair, m) = (pairs[i / height], k + 1 + i / height);
            var row = pair.Rows.Row(i % height);
            row.CopyTo(CoefficientsOf(m, a.WritableRow(i)));
            if (k > 0) Entries.Multiply(row, -1, CoefficientsOf(k, a.WritableRow(i)));
            target[i] = pair.Target[i % height];
        }

        return new LeastSquares(a, target);
    }

    /// <summary>
    /// The least squares of one pair, whose unknowns are the coefficients of line m - line k. The roots are those of
    /// the probabilities, with a row for each outcome.
    /// </summary>
    private LeastSquares PairOf(int k, int m, Matrix<double> roots)
    {
        // a point has the row root(p_k * p_m) * x. The target is root(p_k / p_m) where y is m and -root(p_m / p_k)
        // where y is k, so that row * target is the p_k * x or -p_m * x of the first derivative
        //
        // with many more points in a block than columns, folding the blocks costs little more than all points at once
        var size = 8 * rows.Columns;
        LeastSquares? pair = null;
        for (var first = 0; first < rows.Rows; first += size)
        {
            var a = new Matrix<double>(Math.Min(size, rows.Rows - first), rows.Columns);
            var target = new Vector<double>(a.Rows);
            for (var i = 0; i < a.Rows; i++)
            {
                var (rootK, rootM) = (roots[k, first + i], roots[m, first + i]);
                var (outcome, repeats) = y[first + i];
                var times = Math.Sqrt(repeats);
                Entries.Multiply(rows.Row(first + i), times * rootK * rootM, a.WritableRow(i));
                target[i] = outcome == m ? times * rootK / rootM : outcome == k ? -times * rootM / rootK : 0;
            }

            var block = new LeastSquares(a, target);
            pair = pair?.And(block) ?? block;
        }

        return pair!; // there is at least one point
    }

    public Vector<double>? EndlessPartOf(Vector<double> move)
    {
        // repeated for ever, a move takes p_y at a point to 0 if another line rises above that of y, and else never
        // lowers it. If that holds at every point and some line moves, no coefficients are the most likely
        return EndlessMove.PartOf(move, LinesAt, RiseAboveY);
    }

    /// <summary>
    /// The row whose dot product with a move is how far another line rises above that of y at a point, for the first
    /// point where one does, or null.
    /// </summary>
    private Vector<double>? RiseAboveY(
        Vector<double> move, Vector<double> moves, Func<double, double, bool> isMoreThanRounding)
    {
        for (var i = 0; i < y.Length; i++)
        {
            var highest = TensorPrimitives.IndexOfMax(AtPoint(moves, i));
            if (AtPoint(moves, i)[highest] <= AtPoint(moves, i)[y[i].Outcome]) continue;

            // line k has the coefficients of outcome k, and the reference has none
            var rise = new Vector<double>(move.Length);
            for (var j = 0; j < rows.Columns; j++)
            {
                if (highest > 0) rise[(highest - 1) * rows.Columns + j] = rows[i, j];
                if (y[i].Outcome > 0) rise[(y[i].Outcome - 1) * rows.Columns + j] = -rows[i, j];
            }

            if (isMoreThanRounding(rise.Dot(move), rise.Norm * move.Norm)) return rise;
        }

        return null;
    }

    private static double LogProbability(ReadOnlySpan<double> lines, int outcome)
    {
        // -log(sum_k(exp(z_k - z_y))), with the largest term taken out of the sum
        var largest = TensorPrimitives.IndexOfMax(lines);
        var others = 0.0;
        for (var k = 0; k < lines.Length; k++)
        {
            if (k != largest) others += Math.Exp(lines[k] - lines[largest]);
        }

        return lines[outcome] - lines[largest] - Math.Log(1 + others);
    }

    /// <summary>The entries of outcome k, which is not the reference, among those of all coefficients.</summary>
    private Span<double> CoefficientsOf(int k, Span<double> all) => all.Slice((k - 1) * rows.Columns, rows.Columns);

    private ReadOnlySpan<double> CoefficientsOf(int k, ReadOnlySpan<double> all) =>
        all.Slice((k - 1) * rows.Columns, rows.Columns);

    private ReadOnlySpan<double> AtPoint(Vector<double> lines, int i) => lines.AsSpan().Slice(i * outcomes, outcomes);
}
