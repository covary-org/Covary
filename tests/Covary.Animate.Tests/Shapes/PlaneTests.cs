using Covary.Animate.Drawing;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Shapes;

public class PlaneTests
{
    private static readonly Matrix<double> A = Matrix<double>.From([[3, 1], [0, 2]]);

    private readonly Scene _scene = new();

    [Fact]
    public void Apply_WhenHalfway_HasMovedEveryPointHalfwayInAStraightLine()
    {
        // program 15 of the design. A takes (1, 1) to (4, 2)
        var plane = _scene.Plane();
        var arrow = plane.Arrow((1, 1));
        _scene.Add(plane, arrow);
        _scene.Play(plane.Apply(A).Over(2));

        Assert.Equal((2.5, 1.5), _scene.At(1, () => plane.ToScene(arrow.To)));
        Assert.Equal((4, 2), plane.ToScene(arrow.To));

        // in the coordinates of the plane nothing has happened to it
        Assert.Equal((1, 1), arrow.To);
        Near.Equal([(0, 0), (4, 2)], ((Line)_scene.PictureAt(2).Pieces[^1]).Points);
    }

    [Fact]
    public void Matrix_AfterTwo_IsTheirProductWithTheSecondOnTheLeft()
    {
        var plane = _scene.Plane();
        _scene.Add(plane);
        Near.Equal(new double[,] { { 1, 0 }, { 0, 1 } }, plane.Matrix);

        // stretches along x and then turns, which is not the same as the other way round
        _scene.Play(plane.Apply(Matrix<double>.From([[2, 0], [0, 1]])));
        _scene.Play(plane.Apply(Matrix<double>.From([[0, -1], [1, 0]])));

        Near.Equal(new double[,] { { 0, -1 }, { 2, 0 } }, plane.Matrix);
        Near.Equal(new[,] { { 1, -0.5 }, { 1, 0.5 } }, _scene.At(1.5, () => plane.Matrix));
        Assert.Equal((0, 2), plane.ToScene((1, 0)));
    }

    [Fact]
    public void Apply_WhenTheScriptChangesTheMatrixAfterwards_KeepsWhatItWasGiven()
    {
        var plane = _scene.Plane();
        _scene.Add(plane);
        var matrix = Matrix<double>.From([[2, 0], [0, 2]]);
        var apply = plane.Apply(matrix);
        matrix[0, 0] = 50;

        _scene.Play(apply);

        Assert.Equal((2, 2), plane.ToScene((1, 1)));
    }

    [Fact]
    public void ToScene_WhenThePlaneHasACenterAndAUnit_GoesFromTheMiddleOfItsLimits()
    {
        var plane = _scene.Plane(x: (0, 4), y: (0, 2), center: (1, -1), unit: 1.5);
        Assert.Equal((1, -1), plane.ToScene((2, 1)));
        Assert.Equal((-2, -2.5), plane.ToScene((0, 0)));
        Assert.Equal(new Box(-2, -2.5, 4, 0.5), plane.Bounds);

        _scene.Add(plane);
        _scene.Play(plane.MoveBy((1, 0)), plane.Rotate(Math.PI / 2), plane.ScaleBy(2));

        Near.Equal((2, -1), plane.ToScene((2, 1)));
        Near.Equal((2, 2), plane.ToScene((3, 1)));
    }

    [Fact]
    public void Dot_OnAPlane_KeepsItsSizeAndIsLargerOnlyWithItsScale()
    {
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1), unit: 3);
        var dot = plane.Dot((1, 0), radius: 0.2);
        _scene.Add(plane, dot);
        Assert.Equal(((3, 0), 0.2), Seen(0));

        _scene.Play(plane.Apply(A));
        Assert.Equal(((9, 0), 0.2), Seen(1));

        plane.Scale = 2;
        Assert.Equal(((18, 0), 0.4), Seen(1));

        (Point, double) Seen(double time)
        {
            var disc = (Disc)_scene.PictureAt(time).Pieces[^1];

            return (disc.Center, Math.Round(disc.Radius, 12));
        }
    }

    [Fact]
    public void Grid_WhenThereAreLimits_HasALineAtEachWholeNumberAndTheAxesOnTop()
    {
        var plane = _scene.Plane(x: (-1.5, 2), y: (0, 1));
        _scene.Add(plane);

        Line[] lines = [.. _scene.PictureAt(0).Pieces.Cast<Line>()];

        // x at -1, 1, 2 and y at 1, and then the axes. The middle of the plane, (0.25, 0.5), is in that of the scene
        var middle = new Point(0.25, 0.5);
        Point[][] expected =
        [
            [(-1, 0), (-1, 1)], [(1, 0), (1, 1)], [(2, 0), (2, 1)], [(-1.5, 1), (2, 1)],
            [(0, 0), (0, 1)], [(-1.5, 0), (2, 0)],
        ];
        Assert.Equal(expected.Length, lines.Length);
        for (var i = 0; i < lines.Length; i++) Near.Equal([.. expected[i].Select(p => p - middle)], lines[i].Points);
        Assert.Equal([1.6, 1.6, 1.6, 1.6, 4, 4], lines.Select(line => line.Stroke.Width));
    }

    [Theory]
    [InlineData(1, 1, 0, 1)]
    [InlineData(0.2, 0, 0, 0.2)]
    [InlineData(3, 1, -2, 0.5)]
    [InlineData(0, -1, 1, 0)]
    public void Grid_WhenThereAreNoLimits_ReachesThePictureEdgeWhateverHappens(double a, double b, double c, double d)
    {
        var plane = _scene.Plane(center: (1, 0.5));
        _scene.Add(plane);
        _scene.Play(plane.Apply(Matrix<double>.From([[a, b], [c, d]])), _scene.Camera.ZoomTo((3, -2), width: 20));

        // every whole point of the plane that one sees is on a line of each direction, and those go on to the edge
        Line[] lines = [.. _scene.PictureAt(1).Pieces.Cast<Line>()];
        var determinant = Math.Abs(a * d - b * c);
        var seen = 20 * 11.25 / determinant; // whole points, one for each cell
        Assert.True(lines.Length >= 2 * Math.Sqrt(seen), $"{lines.Length} lines for {seen} cells");
        foreach (var line in lines)
        {
            Assert.Equal(2, line.Points.Count);
            Assert.All(line.Points, p => Assert.False(Math.Abs(p.X) < 8 - 1e-9 && Math.Abs(p.Y) < 4.5 - 1e-9));
        }
    }

    [Fact]
    public void Grid_WhenThePlaneIsPressedFlat_IsOneLine()
    {
        var plane = _scene.Plane();
        _scene.Add(plane);
        _scene.Play(plane.Apply(Matrix<double>.From([[1, 2], [0.5, 1]])));

        var points = _scene.PictureAt(1).Pieces.SelectMany(piece => ((Line)piece).Points);

        Assert.All(points, p => Assert.Equal(p.X / 2, p.Y, 1e-12));
    }

    [Fact]
    public void Apply_WhenItIsAMatrix_KeepsStraightLinesStraight()
    {
        var plane = _scene.Plane(x: (-3, 3), y: (-2, 2));
        var segment = plane.Segment((-3, -2), (1, 2));
        _scene.Add(plane, segment);
        _scene.Play(plane.Apply(A));

        // still two points, so there is nothing that could bend
        Assert.All(_scene.PictureAt(0.4).Pieces, piece => Assert.Equal(2, ((Line)piece).Points.Count));
    }

    [Fact]
    public void Apply_WhenItIsAFunction_BendsTheLinesOnTheWay()
    {
        // z^2 takes 1 + iy to 1 - y^2 + 2iy, so the line x = 1 becomes the parabola x = 1 - (y / 2)^2
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        var segment = plane.Segment((1, -1), (1, 1));
        _scene.Add(plane, segment);
        _scene.Play(plane.Apply(z => z * z));

        var points = ((Line)_scene.PictureAt(1).Pieces[^1]).Points;
        Assert.All(points, p => Assert.Equal(1 - p.Y * p.Y / 4, p.X, 1e-12));
        Near.Equal((0, -2), points[0]);
        Near.Equal((0, 2), points[^1]);

        // between two points it is straight, which must not be seen: a thousandth of a unit is an eighth of a pixel
        foreach (var (p, q) in points.Zip(points.Skip(1)))
        {
            var middle = (p + q) / 2;
            Assert.True(Math.Abs(1 - middle.Y * middle.Y / 4 - middle.X) < 1e-3);
        }

        // i goes to -1 in a straight line, so halfway it is at (-0.5, 0.5)
        Near.Equal((-0.5, 0.5), _scene.At(0.5, () => plane.ToScene((0, 1))));
        Near.Equal(new Box(-1, -2, 1, 2), plane.Bounds);
        Near.Equal(new Box(0, -2, 1, 2), segment.Bounds);
    }

    [Fact]
    public void Apply_ForALineInAGroupThatHasGrown_BendsItAsSmoothly()
    {
        // from -2 + i to 2 + i, but only a tenth of that to the line itself
        var plane = _scene.Plane(x: (-5, 5), y: (-5, 5));
        var line = plane.Segment((-0.2, 1), (0.2, 1));
        var group = plane.Group(line);
        _scene.Add(plane, group);
        group.Scale = 10;

        _scene.Play(plane.Apply(z => z * z));

        // a hundredth of the plane is 0.1, so there are 40 steps
        Assert.InRange(((Line)_scene.PictureAt(1).Pieces[^1]).Points.Count, 41, 42);
        Near.Equal(new Box(-1, -4, 3, 4), line.Bounds);
    }

    [Fact]
    public void Apply_WhenAFunctionAndAMatrixFollowEachOther_WorksOnTheResult()
    {
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        _scene.Add(plane);

        _scene.Play(Animation.InTurn(
            plane.Apply(A),
            plane.Apply((x, y) => (x * y, y)),
            plane.Apply(A)));

        // (1, 1) to (4, 2) to (8, 2) to (26, 4)
        Near.Equal((26, 4), plane.ToScene((1, 1)));
        Near.Equal(new double[,] { { 3, 1 }, { 0, 2 } }, _scene.At(1, () => plane.Matrix));
        Assert.Contains(
            "A function has been applied to the Plane at (0, 0)",
            Assert.Throws<InvalidOperationException>(() => plane.Matrix).Message);
    }

    [Fact]
    public void Apply_WhenItCannotBeDone_SaysWhy()
    {
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        var endless = _scene.Plane(x: (-1, 1));
        _scene.Add(plane, endless);

        Assert.Contains(
            "3 by 3", Assert.Throws<ArgumentException>(() => plane.Apply(Matrix<double>.Identity(3))).Message);
        Assert.Throws<ArgumentException>(() => plane.Apply(Matrix<double>.From([[1, 0], [0, double.NaN]])));
        Assert.Contains(
            "a plane with limits",
            Assert.Throws<InvalidOperationException>(() => endless.Apply(z => z * z)).Message);

        // 1 / z has nowhere to send 0, and that is on the grid
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(plane.Apply(z => 1 / z)));
        Assert.Contains("takes (0, 0) to", error.Message);
        var beside = _scene.Plane(x: (0.5, 2), y: (-1, 1));
        _scene.Add(beside);
        _scene.Play(beside.Apply(z => 1 / z));
        Near.Equal((0.5, 0), beside.ToScene((2, 0)) - beside.ToScene((1, 0)) + (1, 0));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(0, double.NaN, 1)]
    [InlineData(0, 1, 0)]
    public void Plane_WhenLimitsOrUnitAreWrong_Throws(double min, double max, double unit)
    {
        Assert.ThrowsAny<ArgumentException>(() => _scene.Plane(x: (min, max), unit: unit));
        Assert.ThrowsAny<ArgumentException>(() => _scene.Plane(y: (min, max), unit: unit));
    }

    [Fact]
    public void Plane_WhenItIsNotShown_StillTakesThingsAlong()
    {
        var plane = _scene.Plane();
        var dot = plane.Dot((1, 0));
        _scene.Add(dot);

        _scene.Play(plane.Apply(A), plane.FadeTo(0.5));

        var disc = (Disc)Assert.Single(_scene.PictureAt(1).Pieces);
        Assert.Equal(((3, 0), 0.5), (disc.Center, disc.Opacity));
        Assert.Equal([dot], _scene.Shown);

        // with nothing on it, there is nobody to see the change
        Assert.Throws<InvalidOperationException>(() => _scene.Play(_scene.Plane().Apply(A)));
    }

    [Fact]
    public void Layer_OfAPlaneOrItsGroup_HoldsForWhatIsOnIt()
    {
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        var (dot, box) = (plane.Dot((0, 0)), plane.Rectangle((0, 0), 1, 1));
        var word = dot.Label("a");
        var group = _scene.Group(plane, dot);
        var circle = _scene.Circle((0, 0), 1);
        _scene.Add(plane, dot, box, circle);
        Assert.Equal([plane, dot, word, box, circle], _scene.Everyone());

        // the box is on the plane and not in the group, and goes up with it all the same
        group.Layer = 1;
        Assert.Equal([circle, plane, dot, word, box], _scene.Everyone());

        plane.Layer = -2;
        Assert.Equal([plane, dot, word, box, circle], _scene.Everyone());
        Assert.Equal((-2, 0), (plane.Layer, dot.Layer));

        // each still has its own on top of that
        dot.Layer = 1;
        plane.Layer = 0;
        Assert.Equal([circle, plane, box, dot, word], _scene.Everyone());
    }

    [Fact]
    public void FadeOut_OfAPlane_TakesWhatIsOnIt()
    {
        var plane = _scene.Plane();
        var (dot, own) = (plane.Dot((1, 0)), plane.Dot((2, 0)));
        _scene.Add(plane, dot, own);
        Assert.Equal([plane], _scene.Shown);

        // in either order, one that goes by itself does so in its own time
        _scene.Play(plane.FadeOut().Over(2), own.FadeOut());

        Assert.All(_scene.PictureAt(1).Pieces, piece => Assert.Equal(0.5, piece.Opacity));
        Assert.Equal([plane, dot], _scene.At(1, () => _scene.Everyone()));
        Assert.Empty(_scene.Shown);

        // the plane comes back alone
        _scene.Add(plane);
        Assert.Equal([plane], _scene.Everyone());
        _scene.Add(dot);
        _scene.Remove(plane, dot);
        Assert.Empty(_scene.Shown);
    }

    [Fact]
    public void FadeOut_OfAPlaneBeforeWhatIsOnIt_Throws()
    {
        var plane = _scene.Plane();
        var dot = plane.Dot((1, 0));
        _scene.Add(plane, dot);
        _scene.Start(dot.FadeOut().After(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(plane.FadeOut()));

        Assert.Contains("the Dot at (1, 0) has been told to be there longer", error.Message);
    }

    [Fact]
    public void FadeIn_OnAPlaneThatIsNotThereAndTakesThingsAlong_Throws()
    {
        var plane = _scene.Plane();
        _scene.Add(plane.Dot((1, 0)));
        _scene.Start(plane.FadeOut().After(2));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(plane.Dot((2, 0)).FadeIn()));
    }

    [Fact]
    public void FadeIn_OnAPlaneThatIsGoing_Throws()
    {
        var plane = _scene.Plane();
        _scene.Add(plane);
        _scene.Start(plane.FadeOut().Over(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(plane.Dot((1, 0)).FadeIn()));
        Assert.Contains("The Plane at (0, 0) goes from 0 s to 2 s", error.Message);

        // after that it is only a set of coordinates
        _scene.Wait(3);
        var late = plane.Dot((2, 0));
        _scene.Play(late.FadeIn());
        Assert.Contains(late, _scene.Shown);
    }

    [Fact]
    public void Group_OnAPlane_IsMeasuredInItsCoordinates()
    {
        var plane = _scene.Plane(unit: 2);
        var group = plane.Group(plane.Dot((1, 0)), plane.Dot((3, 0)));
        _scene.Add(plane, group);
        _scene.Play(plane.Apply(A));
        Near.Equal((2, 0), group.Center);

        _scene.Play(group.Rotate(Math.PI / 2));

        // (3, 0) is now at (2, 1) of the plane, which A takes to (7, 2), and that is twice as far out on the scene
        Near.Equal((2, 1), group.Members[1].Center);
        Near.Equal((14, 4), ((Disc)_scene.PictureAt(2).Pieces[^1]).Center);
    }

    [Fact]
    public void Group_OfAPlaneAndWhatIsOnIt_MovesBothOnce()
    {
        var plane = _scene.Plane();
        var dot = plane.Dot((1, 0));
        var beside = _scene.Dot((5, 5));
        var group = _scene.Group(plane, dot, beside);
        Assert.Equal((0, 0), group.Center); // a plane without limits is larger than anything

        _scene.Play(group.FadeIn());
        _scene.Play(group.MoveBy((0, 2)));

        Near.Equal((1, 2), plane.ToScene(dot.Center));
        Assert.Equal((1, 0), dot.Center);
        Near.Equal((5, 7), beside.Center);
        _scene.Play(group.FadeOut());
        Assert.Empty(_scene.Everyone());
    }

    [Fact]
    public void Bounds_OfAPlaneWithoutLimits_Throws() => Assert.Contains(
        "has no limits", Assert.Throws<InvalidOperationException>(() => _scene.Plane(y: (0, 1)).Bounds).Message);
}
