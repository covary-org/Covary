using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Regression.Likelihoods;
using static Covary.Numerics.Tests.LinearAlgebra.MatrixAssertions;

namespace Covary.Numerics.Tests.Regression.Likelihoods;

public class LeastSquaresTests
{
    [Fact]
    public void And_WhenGivenThreePoints_AsksForTheSameLine()
    {
        // the closest line to (0, 1), (1, 2) and (2, 6) is 0.5 + 2.5 * x. It misses by 0.5, -1 and 0.5, and the squares
        // of those add up to 1.5
        var all = Row([1, 0], 1).And(Row([1, 1], 2)).And(Row([1, 2], 6));

        AssertClose([0.5, 2.5], Solve(all), 1e-14);

        // three rows remain, however many go in. The last says how far the closest line misses
        Assert.Equal(3, all.Rows.Rows);
        AssertClose([0, 0], all.Rows.Row(2).ToArray(), 1e-14);
        Assert.Equal(1.5, all.Target[2] * all.Target[2], 1e-14);
    }

    [Theory]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void And_WhenTheFirstRowsLeaveAnInputOpen_WaitsForTheOthers(double unit)
    {
        // the first two rows say nothing about input 1, and the next two only repeat what they said
        var all = Row([1, 0], 3).And(Row([2, 0], 6)).And(Row([1, 0], 3)).And(Row([1, 0], 3)).And(Row([1, unit], 5));

        AssertClose([3, 2 / unit], Solve(all), 1e-13 / Math.Min(unit, 1));
    }

    [Fact]
    public void And_WhenTwoInputsAreAlmostEqual_KeepsWhatTellsThemApart()
    {
        // input 1 is 1 + i / 2^27, so b = input 0 + input 1 has no rounding, and the answer is 1 and 1. The squares of
        // the inputs differ by less than rounding, and A^T * A could not tell them apart
        var parts = Enumerable.Range(0, 40).Select(i =>
        {
            var almostOne = 1 + Math.ScaleB(i, -27);
            return Row([1, almostOne], 1 + almostOne);
        });

        AssertClose([1, 1], Solve(parts.Aggregate((sofar, part) => sofar.And(part))), 1e-7);
    }

    private static LeastSquares Row(double[] row, double target) =>
        new(Matrix<double>.From([row]), Vector<double>.From([target]));

    private static Vector<double> Solve(LeastSquares question) =>
        Qr<double>.Factorize(question.Rows).SolveOnce(question.Target);
}
