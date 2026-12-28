using Covary.Animate.Geometry;

namespace Covary.Animate.Tests.Geometry;

public class BezierTests
{
    // the usual one for a quarter of a circle, which is at most 0.03% of the radius off
    private const double Kappa = 0.5522847498;
    private static readonly Bezier Quarter = new((1, 0), (1, Kappa), (Kappa, 1), (0, 1));

    [Fact]
    public void At_OnAQuarterOfACircle_IsAtItsRadius()
    {
        for (var i = 0; i <= 10; i++) Assert.Equal(1, Quarter.At(i / 10.0).Length, 3e-4);

        Assert.Equal((1, 0), Quarter.At(0));
        Assert.Equal((0, 1), Quarter.At(1));
        Assert.Equal(Quarter.At(0.5).X, Quarter.At(0.5).Y, 1e-15);
        Assert.False(Quarter.IsStraight);
    }

    [Fact]
    public void Map_WhenItMovesTurnsAndScales_TakesEveryPointAlong()
    {
        var map = new Similarity((3, -1), angle: 0.7, scale: 2.5);

        for (var i = 0; i <= 10; i++)
            Near.Equal(map.Map(Quarter.At(i / 10.0)), Quarter.Map(map.Map).At(i / 10.0));
    }

    [Fact]
    public void Straight_IsOnTheLineAndStaysStraight()
    {
        var line = Bezier.Straight((0, 0), (4, 2));

        Near.Equal((2, 1), line.At(0.5));
        Assert.True(line.Map(new Similarity((1, 1), 0.3, 2).Map).IsStraight);
    }
}
