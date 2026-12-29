using Covary.Animate.Graphs;

namespace Covary.Animate.Tests.Graphs;

public class FunctionLineTests
{
    [Fact]
    public void Through_ForAPlainFunction_IsOneLineWithItsEnds()
    {
        var line = Assert.Single(FunctionLine.Through(x => x * x, (-1, 2), (0, 4), steps: 3));

        Near.Equal([(-1, 1), (0, 0), (1, 1), (2, 4)], line);
    }

    [Theory]
    [InlineData(-1, 0)] // a step lands next to 0
    [InlineData(-1.3, 0)]
    public void Through_ForASquareRoot_BeginsAtZero(double from, double expected)
    {
        var line = Assert.Single(FunctionLine.Through(Math.Sqrt, (from, 4), (-1, 3), steps: 7));

        Assert.Equal(expected, line[0].X, 1e-9);
        Assert.Equal(expected, line[0].Y, 1e-4);
    }

    [Fact]
    public void Through_ForNaNInTheMiddle_LeavesThatOut()
    {
        // the ends of the gap are between two steps
        var lines = FunctionLine.Through(x => x is > 0.33 and < 0.61 ? double.NaN : x, (0, 1), edges: null, steps: 10);

        Assert.Equal(2, lines.Count);
        Near.Equal((0.33, 0.33), Rounded(lines[0][^1]));
        Near.Equal((0.61, 0.61), Rounded(lines[1][0]));

        static Point Rounded(Point point) => (Math.Round(point.X, 9), Math.Round(point.Y, 9));
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(1001)] // here one of the steps is at 0 itself, where 1 / x is infinite
    public void Through_ForAPole_HasTwoBranches(int steps)
    {
        var lines = FunctionLine.Through(x => 1 / x, (-1, 1), (-3, 3), steps + 1);

        Assert.Equal(2, lines.Count);
        Assert.All(lines[0], point => Assert.True(point is { X: < 0, Y: < 0 }));
        Assert.All(lines[1], point => Assert.True(point is { X: > 0, Y: > 0 }));
        Assert.True(lines[0][^1].Y < -3 && lines[1][0].Y > 3); // both leave the axes
    }

    [Fact]
    public void Through_ForAPoleThatIsNaN_HasTwoBranches() => // 1 / x too, but 0 / 0 halfway from -1/8 to 1/8
        Assert.Equal(2, FunctionLine.Through(x => x / (x * x), (-0.375, 0.625), (-3, 3), steps: 4).Count);

    [Fact]
    public void Through_ForTheTangent_HasABranchOnEachSideOfAPole() => // at 1.57 and 4.71, and below 0
        Assert.Equal(5, FunctionLine.Through(Math.Tan, (-5, 5), (-3, 3), 480).Count);

    [Theory]
    [InlineData(1e3)]
    [InlineData(1e9)]
    public void Through_ForALineThatIsOnlySteep_IsOneLine(double slope) =>
        Assert.Single(FunctionLine.Through(x => slope * (x - 0.1234), (-1, 1), (-3, 3), 480));

    [Fact]
    public void Through_ForAJump_JoinsItUnlessItLeavesOverBothEdges()
    {
        Assert.Single(FunctionLine.Through(x => Math.Sign(x - 0.1), (-1, 1), (-3, 3), 7));
        Assert.Equal(2, FunctionLine.Through(x => 9 * Math.Sign(x - 0.1), (-1, 1), (-3, 3), 7).Count);
    }

    [Fact]
    public void Through_ForAFunctionWithoutAnyHeight_IsEmpty() =>
        Assert.Empty(FunctionLine.Through(_ => double.NaN, (0, 1), (0, 1), 10));
}
