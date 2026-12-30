using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression.Likelihoods;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression.Likelihoods;

public class MultinomialLikelihoodTests
{
    [Theory]
    [InlineData(2, 10)]
    [InlineData(4, 10)]
    [InlineData(2, 1000)] // many blocks, and the last is smaller
    [InlineData(5, 1000)]
    public void LeastSquaresAt_WhenAddedUp_IsTheDerivativesOfTheLogLikelihood(int outcomes, int points)
    {
        var random = new Random(1);
        var x = Matrix<double>.Create(points, 3, (_, j) => j == 0 ? 1 : random.NextDouble() - 0.5);
        (int Outcome, int Repeats)[] y =
            [.. Enumerable.Range(0, points).Select(_ => (random.Next(outcomes), random.Next(1, 100)))];
        var likelihood = new MultinomialLikelihood(x, y, outcomes);
        var size = 3 * (outcomes - 1);
        var lines = likelihood.LinesAt(Vector<double>.Create(size, _ => 4 * random.NextDouble() - 2));

        // coefficient c belongs to outcome 1 + c / 3 and input c % 3. The textbook derivatives are
        //   sum_i(((1 if y_i = k, or 0) - p_ik) * x_ij) and -sum_i(p_ik * ((1 if k = m, or 0) - p_im) * x_ij * x_il)
        var first = new Vector<double>(size);
        var second = new Matrix<double>(size, size);
        for (var i = 0; i < points; i++)
        {
            var p = MultinomialLikelihood.Probabilities(lines.AsSpan().Slice(i * outcomes, outcomes));
            for (var c = 0; c < size; c++)
            {
                var (k, times) = (1 + c / 3, y[i].Repeats * x[i, c % 3]);
                first[c] += times * ((y[i].Outcome == k ? 1 : 0) - p[k]);
                for (var d = 0; d < size; d++)
                    second[c, d] -= times * p[k] * ((c / 3 == d / 3 ? 1 : 0) - p[1 + d / 3]) * x[i, d % 3];
            }
        }

        // the least squares with the rows A and the target t has the derivatives A^T * t and -A^T * A
        var step = likelihood.LeastSquaresAt(lines).Aggregate((sofar, block) => sofar.And(block));
        var transposed = step.Rows.Transpose();
        AssertClose(first.ToArray(), transposed * step.Target, 1e-13 * 100 * points);
        AssertClose(second, -1 * (transposed * step.Rows), 1e-13 * 100 * points);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1e-6, 1)]
    [InlineData(1, 1_000_000)]
    [InlineData(1e-4, 1_000_000)]
    public void LeastSquaresAt_WhenDigitsAreAtRisk_AgreesWithARowForEveryOutcomeOfAPoint(double apart, int often)
    {
        // diag(p) - p * p^T is also sum_k(p_k * (e_k - p) * (e_k - p)^T), so the rows root(p_k) * (e_k - p) at each
        // point ask the same question, with the target 1 / root(p_y) at y less root(p_k). There are many more of them
        // one outcome is almost sure at most points, two inputs differ by little, and some points are seen often
        const int Outcomes = 4;
        const int Points = 200;
        var random = new Random(2);
        var x = new Matrix<double>(Points, 3);
        for (var i = 0; i < Points; i++)
        {
            (x[i, 0], x[i, 1]) = (1, 2 * random.NextDouble() - 1);
            x[i, 2] = x[i, 1] + apart * (random.NextDouble() - 0.5);
        }

        (int Outcome, int Repeats)[] y = [.. Enumerable.Range(0, Points)
            .Select(_ => (random.Next(Outcomes), random.Next(3) == 0 ? often : 1))];
        var likelihood = new MultinomialLikelihood(x, y, Outcomes);
        var lines = likelihood.LinesAt(Vector<double>.From([1, 5, 1, -2, 10, 0, -3, -5, 2]));

        var plain = new Matrix<double>(Points * Outcomes, 9);
        var target = new Vector<double>(plain.Rows);
        for (var row = 0; row < plain.Rows; row++)
        {
            var (i, k) = (row / Outcomes, row % Outcomes);
            var p = MultinomialLikelihood.Probabilities(lines.AsSpan().Slice(i * Outcomes, Outcomes));
            var others = p.Where((_, m) => m != k).Sum(); // 1 - p_k, without rounding
            var root = Math.Sqrt(y[i].Repeats * p[k]);
            for (var c = 0; c < 9; c++) plain[row, c] = root * (c / 3 + 1 == k ? others : -p[c / 3 + 1]) * x[i, c % 3];
            target[row] = Math.Sqrt(y[i].Repeats / p[k]) * (y[i].Outcome == k ? others : -p[k]);
        }

        var expected = Qr<double>.Factorize(plain);
        var step = likelihood.LeastSquaresAt(lines).Aggregate((sofar, block) => sofar.And(block));
        var actual = Qr<double>.Factorize(step.Rows);

        // the moves, in units of their standard errors or of their own size if that is larger, and those errors
        var (expectedMove, move) = (expected.SolveOnce(target), actual.SolveOnce(step.Target));
        for (var c = 0; c < 9; c++)
        {
            var weights = Vector<double>.Create(9, d => d == c ? 1 : 0);
            var error = Math.Sqrt(expected.Leverage(weights));
            Assert.Equal(0, (move[c] - expectedMove[c]) / Math.Max(error, Math.Abs(expectedMove[c])), 1e-8);
            Assert.Equal(1, Math.Sqrt(actual.Leverage(weights)) / error, 1e-8);
        }
    }
}
