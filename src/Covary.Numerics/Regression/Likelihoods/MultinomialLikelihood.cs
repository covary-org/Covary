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
        // each point has a row for every outcome. A block has at least twice as many rows as columns, so that putting
        // the blocks together costs little more than all rows at once
        var columns = (outcomes - 1) * rows.Columns;
        var points = Math.Max(512, 2 * columns) / outcomes + 1;
        for (var first = 0; first < rows.Rows; first += points)
            yield return BlockAt(lines, first, Math.Min(points, rows.Rows - first));
    }

    /// <summary>The part of that least squares for some of the points.</summary>
    private LeastSquares BlockAt(Vector<double> lines, int first, int points)
    {
        // the first derivative of log(p_y) for the lines is e_y - p, where e_k is 1 at outcome k and 0 elsewhere. The
        // second is -(diag(p) - p * p^T), and that is minus the covariance of an outcome drawn with these p:
        //   diag(p) - p * p^T = sum_k(p_k * (e_k - p) * (e_k - p)^T)
        // so the rows root(p_k) * (e_k - p), one for each k, have the second derivative in A^T * A. With the target
        // (e_y - p)_k / root(p_k) = 1 / root(p_y) at y and 0 elsewhere, minus root(p_k), A^T * t is the first
        var a = new Matrix<double>(points * outcomes, (outcomes - 1) * rows.Columns);
        var target = new Vector<double>(a.Rows);
        for (var i = 0; i < points; i++)
        {
            var x = rows.Row(first + i);
            var (outcome, repeats) = y[first + i];
            var p = Probabilities(AtPoint(lines, first + i));
            for (var k = 0; k < outcomes; k++)
            {
                // 1 - p_k from the others keeps its digits where p_k is almost 1
                var others = p.Where((_, m) => m != k).Sum();

                // where p_k rounds to 0, the floor avoids 0 / 0, and the row has no say
                var root = Math.Sqrt(repeats * Math.Max(p[k], 1e-300));
                var row = i * outcomes + k;
                target[row] = repeats * (k == outcome ? others : -p[k]) / root;
                for (var m = 1; m < outcomes; m++)
                {
                    var factor = root * (m == k ? others : -p[m]);
                    Entries.Multiply(x, factor, CoefficientsOf(m, a.WritableRow(row)));
                }
            }
        }

        return new LeastSquares(a, target);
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
