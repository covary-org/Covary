using Covary.Animate.Rendering;
using Covary.Plots;

namespace Covary.Animate.Tests.Rendering;

public class WideLineTests
{
    // 40 to the right and 30 down, 8 wide
    private const double Radius = 4;
    private static readonly Point[] RightAngle = [(10.2, 10.6), (50.2, 10.6), (50.2, 40.6)];

    // two rectangles share a square at the corner, and on its outer side there is a quarter of a disc
    private const double AreaOfRightAngle =
        (40 + 30) * 2 * Radius - Radius * Radius + Math.PI * Radius * Radius / 4;

    [Fact]
    public void Open_WhenTheEndsAreStraight_CoversThePiecesAndARoundCorner() =>
        Assert.Equal(AreaOfRightAngle, Area(WideLine.Open(RightAngle, 2 * Radius, hasRoundEnds: false)), 1.0);

    [Fact]
    public void Open_WhenTheEndsAreRound_HasHalfADiscMoreAtEach() => Assert.Equal(
        AreaOfRightAngle + Math.PI * Radius * Radius,
        Area(WideLine.Open(RightAngle, 2 * Radius, hasRoundEnds: true)),
        1.0);

    [Fact]
    public void Open_WhenTheLineGoesTheOtherWay_CoversTheSame()
    {
        Point[] back = [.. RightAngle.Reverse()];

        Assert.Equal(AreaOfRightAngle, Area(WideLine.Open(back, 2 * Radius, hasRoundEnds: false)), 1.0);
    }

    [Fact]
    public void Open_WhenTheLineTurnsBackOnItself_IsRoundThere()
    {
        // the end at 40 is a corner of half a turn
        Point[] thereAndBack = [(10, 20), (40, 20), (25, 20)];

        Assert.Equal(
            30 * 2 * Radius + Math.PI * Radius * Radius / 2,
            Area(WideLine.Open(thereAndBack, 2 * Radius, hasRoundEnds: false)),
            1.0);
    }

    [Fact]
    public void Open_WhenAllPointsAreTheSame_IsADiscIfTheEndsAreRound()
    {
        Point[] spot = [(20, 20), (20, 20)];

        Assert.Equal(Math.PI * Radius * Radius, Area(WideLine.Open(spot, 2 * Radius, hasRoundEnds: true)), 0.5);
        Assert.Empty(WideLine.Open(spot, 2 * Radius, hasRoundEnds: false));
    }

    [Fact]
    public void Closed_WhenItIsASquare_HasFourRoundCorners()
    {
        Point[] square = [(10.3, 10.3), (40.3, 10.3), (40.3, 40.3), (10.3, 40.3)];

        Assert.Equal(
            4 * 30 * 2 * Radius - 4 * Radius * Radius + Math.PI * Radius * Radius,
            Area(WideLine.Closed(square, 2 * Radius)),
            1.0);
    }

    [Fact]
    public void Closed_WhenThereIsOnlyOnePlace_IsNothing() =>
        Assert.Empty(WideLine.Closed([(20, 20), (20, 20), (20, 20)], 2 * Radius));

    /// <summary>In pixels, counted on a picture where nothing is behind them.</summary>
    private static double Area(IEnumerable<IReadOnlyList<Point>> outlines)
    {
        var pixels = new Raster(60, 60);
        pixels.Fill(outlines, new PlotColor(0, 0, 0), opacity: 1);

        return pixels.Pixels.ToArray().Where((_, i) => i % 4 == 3).Sum(opacity => opacity / 255.0);
    }
}
