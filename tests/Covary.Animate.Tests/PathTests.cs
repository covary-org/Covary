using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests;

/// <summary>Parts of circles, and going along a path.</summary>
public class PathTests
{
    private const double QuarterTurn = Math.PI / 2;

    private readonly Scene _scene = new();
    private readonly Dot _dot;

    public PathTests()
    {
        _dot = _scene.Dot((2, 0));
        _scene.Add(_dot);
    }

    [Fact]
    public void Arc_FromOneAngleToAnother_IsThatPartOfTheCircle()
    {
        var up = _scene.Arc((1, 1), radius: 2, from: 0, to: QuarterTurn);
        var down = _scene.Arc((1, 1), radius: 2, from: 0, to: -QuarterTurn);

        Near.Equal([(3, 1), (1, 3)], [up.At(0), up.At(1)]);
        Near.Equal((1, 1) + Point.Polar(2, QuarterTurn / 2), up.At(0.5));
        Near.Equal((1, -1), down.At(1));

        // each corner is on the circle, and no side is further from it than anybody could see
        foreach (var point in ((Line)up.PiecesOnScene().Single()).Points)
            Assert.Equal(2, (point - (1, 1)).Length, 1e-12);
        Assert.Equal(2, (up.At(0.123) - (1, 1)).Length, 2e-4);
    }

    [Fact]
    public void Arc_WithNoAngleBetween_CanBeMadeAsTheStartOfOneThatGrows()
    {
        var angle = _scene.Number(0);
        var live = _scene.Live(() => _scene.Arc((0, 0), 1, 0, angle));
        _scene.Add(live);

        _scene.Play(angle.To(Math.PI));

        Near.Equal(new Box(1, 0, 1, 0), _scene.At(0, () => live.Bounds));
        Near.Equal(new Box(-1, 0, 1, 1), live.Bounds);
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Arc((0, 0), -1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Arc((0, 0), 1, 0, double.NaN));
    }

    [Fact]
    public void MoveAlong_ACurve_IsOnItAllTheWay()
    {
        var road = _scene.Arc((0, 0), 2, 0, Math.PI);

        _scene.Play(_dot.MoveAlong(road.At).Over(2).With(Easing.Linear));

        Near.Equal((0, 2), _scene.At(1, () => _dot.Center));
        Near.Equal((-2, 0), _dot.Center);
        _scene.Play(_dot.MoveBy((1, 0)));
        Near.Equal((-1, 0), _dot.Center);
    }

    [Fact]
    public void MoveAlong_APathAroundSomethingThatMoves_GoesAlongAndStaysWhereItEnds()
    {
        var sun = _scene.Dot((0, 0));
        _scene.Add(sun);
        _scene.Start(_dot.MoveAlong(t => sun.Center + Point.Polar(2, QuarterTurn * t)).Over(2));

        // both are written after the orbit
        _scene.Start(_dot.MoveBy((0, 1)).After(2));
        _scene.Start(sun.MoveBy((8, 0)).Over(4).With(Easing.Linear));
        _scene.Wait(4);

        Near.Equal((2, 0) + Point.Polar(2, QuarterTurn / 2), _scene.At(1, () => _dot.Center));
        Near.Equal((4, 2), _scene.At(2, () => _dot.Center));
        Near.Equal((4, 3), _dot.Center);
    }

    [Fact]
    public void MoveAlong_InAGroupAndOnAPlaneThatHaveChanged_IsInTheCoordinatesOfTheCanvas()
    {
        var plane = _scene.Plane((-5, 5), (-5, 5));
        var word = plane.Text((1, 0), "word", anchor: Side.Left);
        var group = plane.Group(word, plane.Dot((0, 0)));
        _scene.Add(plane, group);
        _scene.Play(plane.Apply(Matrix<double>.From([[2, 1], [0, 1]])), group.Rotate(1), group.ScaleBy(2));

        var from = word.Center;
        _scene.Play(word.MoveAlong(t => from + (t, t * t)));

        Near.Equal(from + (1, 1), word.Center);
        Near.Equal(from + (0.5, 0.25), _scene.At(1.5, () => word.Center));
    }

    [Fact]
    public void MoveAlong_WhileItTurnsGrowsAndFadesIn_DoesAll()
    {
        var box = _scene.Rectangle((2, 0), 1, 1);

        _scene.Play(box.FadeIn(), box.MoveAlong(t => (2 + t, 0)), box.Rotate(1), box.ScaleBy(2));

        Assert.Equal((1, 2), (box.Angle, box.Scale));
        Near.Equal((3, 0), box.Center);
    }

    [Fact]
    public void MoveAlong_WhenItIsNotAtTheStart_ThrowsAndSaysWhereItIs()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_dot.MoveAlong(t => (t, 1))));
        Assert.Contains("The path starts at (0, 1), but at 0 s", error.Message);
        Assert.Contains("is at (2, 0)", error.Message);

        // a tenth of a pixel off is as good as there, and it goes to the path
        _scene.Play(_dot.MoveAlong(t => (2.001 + t, 0)));
        Near.Equal((3.001, 0), _dot.Center);
    }

    [Fact]
    public void MoveAlong_AfterSomethingInTheSamePlay_StartsFromThere()
    {
        _scene.Play(Animation.InTurn(_dot.MoveTo((0, 0)), _dot.MoveAlong(t => (0, t))));
        Near.Equal((0, 1), _dot.Center);

        // what comes before it cannot be written later, as it would start somewhere else
        _scene.Start(_dot.MoveAlong(t => (0, 1 + t)).After(1));
        Assert.Throws<InvalidOperationException>(() => _scene.Start(_dot.MoveBy((1, 0)).Over(0.5)));
    }

    [Fact]
    public void MoveAlong_WhenItCannotGoThere_Throws()
    {
        var beside = _scene.Dot((0, 0)).NextTo(_dot, Side.Left);
        var member = _scene.Dot((0, 0));
        var group = _scene.Group(member);
        _scene.Add(beside, group);
        var center = beside.Center;

        Assert.Throws<InvalidOperationException>(() => _scene.Play(beside.MoveAlong(_ => center)));
        Assert.Throws<InvalidOperationException>(
            () => _scene.Play(group.MoveBy((1, 0)), member.MoveAlong(t => (t, 0))));
        Assert.Throws<InvalidOperationException>(() => _scene.Arrow(_dot, beside).MoveAlong(t => (t, 0)));
        Assert.Throws<ArgumentNullException>(() => _dot.MoveAlong(null!));
    }

    [Fact]
    public void MoveAlong_WhenItsPathGivesNoPoint_Throws() =>
        Assert.Contains("(NaN, 0)", Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_dot.MoveAlong(t => t == 0 ? (2, 0) : (double.NaN, 0)))).Message);

    [Fact]
    public void MoveAlong_WhenItsPathReadsAVariableThatChanges_Throws()
    {
        var height = 1.0;
        _scene.Play(_dot.MoveAlong(t => (2, height * t)));
        height = 2;

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(1));

        Assert.Contains("path given to MoveAlong of the Dot", error.Message);
    }
}
