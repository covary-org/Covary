using System.Globalization;
using Covary.Numerics.LinearAlgebra;
using Complex = System.Numerics.Complex;

namespace Covary.Animate.Tests;

public class PointTests
{
    [Fact]
    public void Operators_WhenGivenTwoPoints_WorkOnEachCoordinate()
    {
        Point a = (1, 2);
        Point b = (10, 20);

        Assert.Equal((11, 22), a + b);
        Assert.Equal((9, 18), b - a);
        Assert.Equal((-1, -2), -a);
        Assert.Equal((2, 4), 2 * a);
        Assert.Equal((2, 4), a * 2);
        Assert.Equal((5, 10), b / 2);
    }

    [Fact]
    public void Length_WhenGivenARightTriangle_IsItsLongestSide()
    {
        Assert.Equal(5, new Point(3, -4).Length);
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
        Assert.Equal(14, new Point(1, 2).Dot((4, 5))); // 4 + 10
    }

    [Fact]
    public void Cross_OfTwoArrows_IsTheAreaBetweenThemWithASign()
    {
        Assert.Equal(6, new Point(2, 0).Cross((1, 3))); // the base is 2 and the height 3
        Assert.Equal(-6, new Point(1, 3).Cross((2, 0)));
        Assert.Equal(0, new Point(1, 3).Cross((-2, -6)));
    }

    [Fact]
    public void ToString_WhenAnyCultureIsSet_IsWhatOneWouldWriteInAScript()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE"); // which writes 1,5
        try
        {
            Assert.Equal("(3, 3)", new Point(3, 3).ToString());
            Assert.Equal("at (-1.5, 1E-07)", $"at {new Point(-1.5, 1e-7)}");

            var scene = new Scene();
            var error = Assert.Throws<ArgumentException>(() => scene.Dot((double.NaN, 1.5)));
            Assert.Contains("(NaN, 1.5)", error.Message);

            var plane = scene.Plane(x: (0, 1.5), y: (0, 1));
            scene.Add(plane);
            var mistake = Assert.Throws<InvalidOperationException>(() => scene.Play(
                plane.Apply((x, y) => (x == 1.5 ? double.PositiveInfinity : x, y))));
            Assert.Contains("takes (1.5, ", mistake.Message);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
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

        Assert.Equal((1, 2), (Point)flat);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Conversion_WhenAVectorHasAnotherLength_SaysHowLongItIs(int length)
    {
        var error = Assert.Throws<ArgumentException>(() => (Point)new Vector<double>(length));

        Assert.Contains($"{length} entries", error.Message);
    }
}
