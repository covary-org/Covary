using Covary.Animate.Graphs;

namespace Covary.Animate.Tests.Graphs;

/// <summary>What is made from a function of x and y.</summary>
public class FieldTests
{
    private readonly Scene _scene = new();

    // a unit of x is 1 on the scene, and one of y is 2
    private readonly Axes _axes;

    public FieldTests() => _axes = _scene.Axes(x: (-4, 4), y: (-2, 2), width: 8, height: 8);

    [Fact]
    public void Contours_OfARoundHill_AreCirclesInTheOrderOfTheirHeights()
    {
        var contours = _axes.Contours((x, y) => x * x + y * y, [9, 1, 100]);

        // the one with radius 1 is closed. That with radius 3 leaves at the top and at the bottom, and 10 is outside
        Assert.Equal([1, 2, 0], contours.Members.Select(height => height.Members.Count));
        foreach (var (radius, height) in new[] { 1.0, 3 }.Zip(contours.Members))
        {
            foreach (Covary.Animate.Shapes.Curve line in height.Members)
            {
                // a straight piece across a cell of 0.08 is off by less than 0.08^2 / 8
                for (var at = 0.0; at <= 1; at += 0.05) Assert.Equal(radius, line.At(at).Length, 1e-3);
                if (radius == 1) Near.Equal(line.At(0), line.At(1));
                else Assert.Equal((2, 2), (Math.Abs(line.At(0).Y), Math.Abs(line.At(1).Y)));
            }
        }
    }

    [Fact]
    public void Contours_OfASaddle_ArriveAtEveryEdge()
    {
        // x y = 0 is a cross, and x y = 1 has two branches
        var contours = _axes.Contours((x, y) => x * y, [1]);

        Assert.Equal(2, contours.Members[0].Members.Count);
    }

    [Fact]
    public void VectorField_HasTheLongestArrowJustInItsCell()
    {
        // cells of 2 by 2 on the scene. (x, 0) is longest at the left and the right, with 3
        var field = _axes.VectorField((x, _) => (x, 0), columns: 4, rows: 4);

        Assert.Equal(16, field.Members.Count);
        var (first, second) = (field.Members[0], field.Members[4]);
        Near.Equal((-3, -1.5), first.Center);
        Near.Equal((-1.8, 0), first.To - first.From); // 0.9 of 2, to the left
        Near.Equal((-0.6, 0), second.To - second.From);
    }

    [Fact]
    public void VectorField_WhereThereIsNoArrow_LeavesItOut()
    {
        var field = _axes.VectorField(
            (x, y) => x < 0 ? (double.NaN, 1) : y < 0 ? (0, 0) : (1, 1), columns: 2, rows: 2);

        Near.Equal((2, 1), Assert.Single(field.Members).Center);
        Assert.Empty(_axes.VectorField((_, _) => (0, 0)).Members);
    }

    [Fact]
    public void SlopeField_HasArrowsOfOneLengthOnTheScene()
    {
        // y' = x is 3 at x = 3, where 1 across is 3 up, and that is 6 on the scene
        var field = _axes.SlopeField((x, _) => x, columns: 4, rows: 4);

        foreach (var arrow in field.Members)
        {
            var way = arrow.To - arrow.From;
            Assert.Equal(arrow.Center.X, way.Y / way.X, 1e-9);
            Assert.Equal(1.8, double.Hypot(way.X, 2 * way.Y), 1e-9);
        }

        // straight up there is no way in which x increases
        var half = _axes.SlopeField((x, _) => x < 0 ? double.NegativeInfinity : 0, columns: 4, rows: 4);
        Assert.Equal(8, half.Members.Count);
    }

    [Fact]
    public void Fields_OnAPlaneWithoutLimits_SayWhatIsMissing()
    {
        var plane = _scene.Plane();

        Action[] all =
        [
            () => plane.Contours((x, y) => x, [0]),
            () => plane.VectorField((x, y) => (x, y)),
            () => plane.SlopeField((x, y) => x),
        ];
        Assert.All(all, make =>
            Assert.Contains("Give it limits", Assert.Throws<InvalidOperationException>(make).Message));
        Assert.Throws<ArgumentException>("f", () => _axes.Contours((x, y) => 1 / (x + y), [0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => _axes.Contours((x, y) => x, [double.NaN]));
        Assert.Throws<ArgumentOutOfRangeException>("rows", () => _axes.VectorField((x, y) => (x, y), rows: 0));
    }
}
