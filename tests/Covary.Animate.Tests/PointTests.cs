using Covary.Numerics.LinearAlgebra;
using Complex = System.Numerics.Complex;

namespace Covary.Animate.Tests;

public class PointTests
{
    [Fact]
    public void Operators_WhenGivenTwoPoints_WorkOnEachCoordinate()
    {
        Point a = (1, 2, 3);
        Point b = (10, 20, 30);

        Assert.Equal((11, 22, 33), a + b);
        Assert.Equal((9, 18, 27), b - a);
        Assert.Equal((-1, -2, -3), -a);
        Assert.Equal((2, 4, 6), 2 * a);
        Assert.Equal((2, 4, 6), a * 2);
        Assert.Equal((5, 10, 15), b / 2);
    }

    [Fact]
    public void Length_WhenGivenARightTriangle_IsItsLongestSide()
    {
        Assert.Equal(5, new Point(3, -4).Length);
        Assert.Equal(7, new Point(2, 3, 6).Length); // 4 + 9 + 36 = 49
        Assert.Equal(0, new Point(0, 0).Length);
    }

    [Fact]
    public void Polar_WhenTheAngleIsAQuarterTurn_PointsUp()
    {
        var up = Point.Polar(radius: 2, angle: Math.PI / 2);

        Assert.Equal(0, up.X, 1e-15);
        Assert.Equal(2, up.Y, 1e-15);
    }

    [Fact]
    public void Dot_WhenArrowsAreAtARightAngle_IsZero()
    {
        Assert.Equal(0, new Point(3, 1).Dot((-1, 3)));
        Assert.Equal(32, new Point(1, 2, 3).Dot((4, 5, 6))); // 4 + 10 + 18
    }

    [Fact]
    public void Cross_WhenGivenTwoAxes_IsTheThird()
    {
        Point x = (1, 0);
        Point y = (0, 1);

        Assert.Equal((0, 0, 1), x.Cross(y));
        Assert.Equal((0, 0, -1), y.Cross(x));
        Assert.Equal((-3, 6, -3), new Point(1, 2, 3).Cross((4, 5, 6)));
    }

    [Fact]
    public void Conversion_WhenGivenAComplexNumber_TakesItsPlaceInThePlane()
    {
        Assert.Equal((3, 4), (Point)new Complex(3, 4));
    }

    [Fact]
    public void Conversion_WhenGivenAVector_TakesItsEntries()
    {
        Vector<double> flat = [1, 2];
        Vector<double> space = [1, 2, 3];

        Assert.Equal((1, 2), (Point)flat);
        Assert.Equal((1, 2, 3), (Point)space);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void Conversion_WhenAVectorHasAnotherLength_SaysHowLongItIs(int length)
    {
        var error = Assert.Throws<ArgumentException>(() => (Point)new Vector<double>(length));

        Assert.Contains($"{length} entries", error.Message);
    }
}
