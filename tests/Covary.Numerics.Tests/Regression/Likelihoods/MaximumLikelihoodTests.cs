using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression.Likelihoods;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression.Likelihoods;

public class MaximumLikelihoodTests
{
    // the last step moves the line by less than 1e-5, and leaves about the square of that
    private const double Tolerance = 1e-8;

    // ----- rows in blocks ------

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(79)]
    [InlineData(80)]
    public void TryFit_WhenRowsComeInBlocks_FindsTheOddsOfTwoGroups(int size)
    {
        // 14 of 40 recover without a drug and 25 of 40 with it, so the odds are 14 to 26 and 25 to 15
        // the log of an odds ratio has variance 1 / a + 1 / b + 1 / c + 1 / d, for the four counts
        var rows = Matrix<double>.Create(80, 2, (i, j) => j == 0 ? 1 : i < 40 ? 0 : 1);
        bool[] recovered = [.. Enumerable.Range(0, 80).Select(i => i is < 14 or (>= 40 and < 65))];

        var fit = Fit(new InBlocks(YesOrNo(rows, recovered), size), null);

        AssertClose([Math.Log(14.0 / 26), Math.Log(65.0 / 21)], fit.Coefficients, Tolerance);
        Assert.Equal(
            Math.Sqrt(1.0 / 14 + 1.0 / 26 + 1.0 / 25 + 1.0 / 15),
            fit.StandardErrorOf(Vector<double>.From([0, 1])),
            Tolerance);
    }

    [Theory]
    [InlineData(1e-6, 1e6)]
    [InlineData(1, 1)]
    [InlineData(1e6, 1e-6)]
    public void TryFit_WhenBlocksHaveInputsInAnyUnits_AgreesWithManyDigits(double unitA, double unitB)
    {
        // expected values from Newton's method with 40 digits, in mpmath. The first block of two rows cannot tell three
        // coefficients apart
        double[] a = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        double[] b = [0, 1, 0, 1, 1, 0, 0, 1, 0, 1];
        bool[] y = [false, false, false, true, false, false, true, true, true, true];
        var rows = Matrix<double>.Create(10, 3, (i, j) => j == 0 ? 1 : j == 1 ? unitA * a[i] : unitB * b[i]);

        var fit = Fit(new InBlocks(YesOrNo(rows, y), 2), null, coefficients: 3);

        Assert.Equal(-8.0739042677, fit.Coefficients[0], Tolerance);
        Assert.Equal(1.2508136921, unitA * fit.Coefficients[1], Tolerance);
        Assert.Equal(2.38885792228, unitB * fit.Coefficients[2], Tolerance);
        Assert.Equal(2.8753604217, unitB * fit.StandardErrorOf(Vector<double>.From([0, 0, 1])), Tolerance);
    }

    // ----- a penalty ------

    [Theory]
    [InlineData(10, 0.01)]
    [InlineData(10, 1)]
    [InlineData(10, 5)]
    [InlineData(10, 20)]
    [InlineData(8, 0.01)]
    [InlineData(8, 1)]
    [InlineData(8, 1.3)]
    public void TryFit_WhenThereIsAPenalty_FindsTheSlopeItWasChosenFor(int yes, double slope)
    {
        // of 10 points at x = 1, some say yes, and as many of the 10 at -1 say no, so the constant is 0. With 10 of 10
        // they are separated, and only the penalty lambda * slope^2 / 2 holds the slope
        // the log likelihood is steepest where 2 * (yes - 10 * p) = lambda * slope. So choose the slope, and that is
        // lambda. 1 - p is written out, because at a slope of 20 it is 2e-9
        var (p, above) = (1 / (1 + Math.Exp(-slope)), 1 / (1 + Math.Exp(slope)));
        var lambda = 2 * (10 * above - (10 - yes)) / slope;
        var rows = Matrix<double>.Create(20, 2, (i, j) => j == 0 || i < 10 ? 1 : -1);
        bool[] y = [.. Enumerable.Range(0, 20).Select(i => i < 10 ? i < yes : i >= 10 + yes)];
        var penalty = Matrix<double>.From([[0, Math.Sqrt(lambda)]]);

        foreach (var likelihood in new ILikelihood[] { YesOrNo(rows, y), new InBlocks(YesOrNo(rows, y), 7) })
        {
            var fit = Fit(likelihood, penalty);

            AssertClose([0, slope], fit.Coefficients, Tolerance);

            // minus the second derivative is the sum of p * (1 - p) * x^2, and lambda
            var curvature = 20 * p * above + lambda;
            Assert.Equal(1, fit.StandardErrorOf(Vector<double>.From([0, 1])) * Math.Sqrt(curvature), Tolerance);
        }
    }

    [Fact]
    public void TryFit_WhenAWholeStepCostsMorePenaltyThanItGains_FindsTheAnswer()
    {
        // here a step on the way makes the answers more likely, but not by as much as its slopes cost. Without a look
        // at the penalty the search goes back and forth. Expected values from mpmath, with 40 digits
        var rows = Matrix<double>.From([[1, -6, 6], [1, 0, 2], [1, -8, 10], [1, 5, -9]]);

        var fit = Fit(YesOrNo(rows, [true, false, false, false]), Matrix<double>.From([[0, 1, 0], [0, 0, 1]]), 3);

        AssertClose([-1.98959648317262, -0.48985718443184, -0.22026247307031], fit.Coefficients, Tolerance);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.0, 0.0)] // an input that never changes
    [InlineData(1.0, 1.0)] // two that are equal
    [InlineData(1.0, 2.0, -1.0, 4.0, 3.0)] // fewer points than coefficients
    public void TryFit_WhenAPenaltyHoldsInputsThatSayNothingNew_SharesTheSlopeOut(params double[] multiples)
    {
        // the inputs are multiples w_j of one x, which is 1 at two points and -1 at two. The counts there are 3 and 0,
        // and 0 and 1, each times large
        // for a line c + s * x the means are m * (1 + tanh(s)) and m * (1 - tanh(s)), where m = large. The penalty
        // lambda * sum(b_j^2) / 2 gives the slopes b_j = t * w_j, so that s = t * sum(w_j^2), and at the top
        //   large * (3 - 1) - 4 * large * tanh(s) = lambda * t
        // so choose s, and that is lambda
        const double s = 0.25;
        foreach (var large in new[] { 1, 1_000_000, 500_000_000 })
            foreach (var unit in UnitSizes.Units)
            {
                double[] w = [.. multiples.Select(multiple => unit * multiple)];
                var t = s / w.Sum(value => value * value);
                var lambda = large * (2 - 4 * Math.Tanh(s)) / t;
                double[] x = [1, 1, -1, -1];
                int[] y = [3 * large, 0, 0, large];
                var rows = Matrix<double>.Create(4, w.Length + 1, (i, j) => j == 0 ? 1 : w[j - 1] * x[i]);
                var likelihood = new LineLikelihood<int>(
                    rows,
                    y,
                    (line, count) => count == 0 ? -Math.Exp(line) : count * line - Math.Exp(line),
                    (line, count) => (count - Math.Exp(line), Math.Exp(line)));
                var penalty = Matrix<double>.Create(
                    w.Length, w.Length + 1, (i, j) => j == i + 1 ? Math.Sqrt(lambda) : 0);

                // the coefficients of the search go along axes of its own
                var fit = Fit(likelihood, penalty * likelihood.Axes, w.Length + 1);
                var found = likelihood.Axes * fit.Coefficients;

                Assert.Equal(Math.Log(large / Math.Cosh(s)), found[0], Tolerance);
                for (var j = 0; j < w.Length; j++) Assert.Equal(t * w[j] * unit, found[j + 1] * unit, Tolerance);
            }
    }

    [Fact]
    public void TryFit_WhenThePenaltyIsHuge_LeavesTheConstantAlone()
    {
        // no slope is left, and 3 of 4 say yes
        var rows = Matrix<double>.From([[1, 0], [1, 1], [1, 2], [1, 3]]);

        var fit = Fit(YesOrNo(rows, [true, false, true, true]), Matrix<double>.From([[0, 1e8]]));

        AssertClose([Math.Log(3), 0], fit.Coefficients, Tolerance);
    }

    [Fact]
    public void TryFit_WhenThePenaltyIsTooSmallToMatter_SaysSo()
    {
        var rows = Matrix<double>.From([[1, 1], [1, 2], [1, 3], [1, 4]]);

        var error = Assert.Throws<CalculationException>(
            () => Fit(YesOrNo(rows, [false, false, true, true]), Matrix<double>.From([[0, 1e-150]])));

        Assert.Contains("penalty too small", error.Message);
    }

    // ----- no answer ------

    [Fact]
    public void TryFit_WhenAMoveCanBeRepeatedForEver_GivesThatMove()
    {
        // a rising curve that is steeper is always more likely here. It has to stay between 2 and 3 where it crosses 0
        var rows = Matrix<double>.From([[1, 1], [1, 2], [1, 3], [1, 4]]);
        var likelihood = new InBlocks(YesOrNo(rows, [false, false, true, true]), 3);

        var fit = MaximumLikelihood.TryFit(likelihood, new Vector<double>(2), null, out var endless);

        Assert.Null(fit);
        Assert.NotNull(endless);
        Assert.True(endless[1] > 0);
        Assert.InRange(-endless[0] / endless[1], 2, 3);
    }

    private static MaximumLikelihood Fit(ILikelihood likelihood, Matrix<double>? penalty, int coefficients = 2)
    {
        var fit = MaximumLikelihood.TryFit(likelihood, new Vector<double>(coefficients), penalty, out var endless);

        Assert.Null(endless);
        Assert.NotNull(fit);

        return fit;
    }

    private static LineLikelihood<bool> YesOrNo(Matrix<double> rows, bool[] y) => new(
        rows,
        y,
        (line, isYes) => -Math.Log(1 + Math.Exp(isYes ? -line : line)),
        (line, isYes) =>
        {
            var (p, above) = (1 / (1 + Math.Exp(-line)), 1 / (1 + Math.Exp(line)));
            return (isYes ? above : -p, p * above);
        });

    /// <summary>The same likelihood, with at most this many rows in a block.</summary>
    private sealed class InBlocks(ILikelihood inner, int size) : ILikelihood
    {
        public Vector<double> LinesAt(Vector<double> coefficients) => inner.LinesAt(coefficients);

        public double[] LogLikelihoods(Vector<double> lines) => inner.LogLikelihoods(lines);

        public Vector<double>? EndlessPartOf(Vector<double> move) => inner.EndlessPartOf(move);

        public IEnumerable<LeastSquares> LeastSquaresAt(Vector<double> lines)
        {
            var (rows, target) = Assert.Single(inner.LeastSquaresAt(lines));
            for (var from = 0; from < rows.Rows; from += size)
            {
                var first = from;
                var count = Math.Min(size, rows.Rows - from);
                yield return new LeastSquares(
                    Matrix<double>.Create(count, rows.Columns, (i, j) => rows[first + i, j]),
                    target[first..(first + count)]);
            }
        }
    }
}
