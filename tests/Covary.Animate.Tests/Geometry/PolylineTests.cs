using Covary.Animate.Geometry;

namespace Covary.Animate.Tests.Geometry;

public class PolylineTests
{
    // 3 to the right, a point that is there twice, and 4 up
    private static readonly Point[] Hook = [(0, 0), (3, 0), (3, 0), (3, 4)];

    [Fact]
    public void Length_WhenItTurns_AddsTheSides() => Assert.Equal(7, Polyline.Length(Hook));

    [Fact]
    public void FirstPart_WhenItEndsBetweenPoints_StopsThere()
    {
        Assert.Equal([(0, 0), (1.5, 0)], Polyline.FirstPart(Hook, 1.5));
        Assert.Equal([(0, 0), (3, 0), (3, 0), (3, 1)], Polyline.FirstPart(Hook, 4));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 3, 0)]
    [InlineData(7, 3, 4)]
    [InlineData(8, 3, 4)]
    public void FirstPart_WhenItEndsOnAPoint_HasThatLast(double length, double x, double y) =>
        Assert.Equal((x, y), Polyline.FirstPart(Hook, length)[^1]);

    [Fact]
    public void Refine_WhenAStepIsTooLong_DividesItEvenlyAndKeepsThePoints()
    {
        Assert.Equal(
            [(0, 0), (1.5, 0), (3, 0), (3, 0), (3, 2), (3, 4)], Polyline.Refine(Hook, longestStep: 2));
        Assert.Equal(Hook, Polyline.Refine(Hook, longestStep: 4));
    }
}
