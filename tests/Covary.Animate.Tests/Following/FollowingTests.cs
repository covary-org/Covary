using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Following;

/// <summary>Shapes between two things and round a thing.</summary>
public class FollowingTests
{
    private readonly Scene _scene = new();
    private readonly Circle _circle;
    private readonly Rectangle _box;

    public FollowingTests()
    {
        _circle = _scene.Circle((-3, 0), radius: 1);
        _box = _scene.Rectangle((3, 0), width: 2, height: 1);
    }

    [Fact]
    public void Arrow_BetweenTwoThings_StopsAtTheirEdges()
    {
        var arrow = _scene.Arrow(_circle, _box);
        Near.Equal((-1.95, 0), arrow.From);
        Near.Equal((1.95, 0), arrow.To);
        Near.Equal((0, 0), arrow.Center);

        // to a dot straight above the box, through the upper side of it
        var segment = _scene.Segment(_box, _scene.Dot((3, 4), radius: 0.5));
        Near.Equal((3, 0.5), segment.From);
        Near.Equal((3, 3.5), segment.To);
    }

    [Fact]
    public void Arrow_WhenBothMove_FollowsThem()
    {
        var arrow = _scene.Arrow(_circle, _box, gap: 0);
        _scene.Add(_circle, _box, arrow);

        _scene.Play(_circle.MoveBy((0, 4)), _box.MoveTo((-3, 0)), _box.Rotate(Math.PI / 2));

        // the box stands under the circle, a quarter turn on, and so is 2 high
        Near.Equal((-3, 3), arrow.From);
        Near.Equal((-3, 1), arrow.To);

        // halfway the circle is at (-3, 2) and the box at (0, 0)
        var from = _scene.At(0.5, () => arrow.From) - (-3, 2);
        Assert.Equal(1, from.Length, 1e-4); // a circle is drawn with corners
        Assert.Equal(0, from.Cross((3, -2)), 1e-12);
    }

    [Fact]
    public void Arrow_BetweenThingsInAGroupAndOnAPlane_GoesWhereOneSeesThem()
    {
        var plane = _scene.Plane();
        var dot = plane.Dot((1, 1), radius: 0.5);
        var group = _scene.Group(_circle, _box);
        var arrow = _scene.Segment(_circle, dot);
        _scene.Add(plane, dot, group, arrow);

        _scene.Play(group.MoveBy((3, 5)), plane.Apply(Matrix<double>.From([[0, 0], [0, 2]])));

        Near.Equal((0, 4), arrow.From);
        Near.Equal((0, 2.5), arrow.To);
    }

    [Fact]
    public void Arrow_InAGroupWithWhatItJoins_MovesWithThemOnce()
    {
        var arrow = _scene.Segment(_circle, _box);
        var group = _scene.Group(_circle, _box, arrow);
        _scene.Add(group);

        _scene.Play(group.MoveBy((0, 2)), group.FadeTo(0.5));

        Near.Equal((-2, 2), arrow.From);
        Near.Equal((2, 2), arrow.To);
        Assert.Equal(0.5, _scene.PictureAt(1).Pieces[^1].Opacity);
    }

    [Fact]
    public void Arrow_InAGroupThatGrows_StaysBetweenThem()
    {
        var group = _scene.Group(_circle, _box, _scene.Segment(_circle, _box));
        var middle = group.Center;
        _scene.Play(group.Grow());

        var line = (Line)_scene.PictureAt(0.5).Pieces[^1];

        Near.Equal([(middle + (-2, 0)) / 2, (middle + (2, 0)) / 2], line.Points);
    }

    [Fact]
    public void Arrow_WhenTheThingsTouch_IsNotDrawn()
    {
        var arrow = _scene.Arrow(_circle, _box);
        var segment = _scene.Segment(_circle, _box);
        _scene.Add(arrow, segment);
        Assert.Equal(2, _scene.PictureAt(0).Pieces.Count);
        _circle.Center = (1.5, 0);

        Assert.Empty(_scene.PictureAt(0).Pieces);
        Assert.Equal(arrow.From, arrow.To);

        // they have the same middle, so there is no direction
        _circle.Center = _box.Center;
        Assert.Empty(_scene.PictureAt(0).Pieces);
    }

    [Fact]
    public void Arrow_OnAPlaneThatHasMoved_SaysItsEndsInThoseCoordinates()
    {
        var plane = _scene.Plane(center: (1, 0), unit: 2);
        var arrow = plane.Segment(_circle, _box);
        _scene.Add(plane, arrow);

        // on the scene it goes from -2 to 2
        Near.Equal((-1.5, 0), arrow.From);
        Near.Equal((0.5, 0), arrow.To);
        Near.Equal([(-2, 0), (2, 0)], ((Line)_scene.PictureAt(0).Pieces[^1]).Points);

        // pressed flat, the plane has no one point there, but the arrow is still where it was
        _scene.Play(plane.Apply(Matrix<double>.From([[1, 0], [0, 0]])));
        Assert.Throws<InvalidOperationException>(() => arrow.From);
        Near.Equal([(-2, 0), (2, 0)], ((Line)_scene.PictureAt(1).Pieces[^1]).Points);
    }

    [Fact]
    public void Rectangle_RoundSomething_FollowsIt()
    {
        var frame = _scene.Rectangle(_box, margin: 0.5);
        _scene.Add(_box, frame);
        Assert.Equal((3, 2), (frame.Width, frame.Height));

        _scene.Play(_box.MoveTo((0, 1)), _box.Rotate(Math.PI / 2));

        Near.Equal(new Box(-1, -0.5, 1, 2.5), frame.Bounds);
        Near.Equal((0, 1), frame.Center);
        Near.Equal((1.5, 0.5), _scene.At(0.5, () => frame.Center));

        // and an arrow can follow the frame
        Near.Equal((-1, 1), _scene.Segment(frame, _scene.Dot((-5, 1))).From);
    }

    [Fact]
    public void Rectangle_RoundSeveralThings_FollowsAllOfThem()
    {
        // from (-4, -1) to (-2, 1), and from (2, -0.5) to (4, 0.5)
        var frame = _scene.Rectangle([_circle, _box], margin: 0.5);
        _scene.Add(_circle, _box, frame);
        Near.Equal(new Box(-4.5, -1.5, 4.5, 1.5), frame.Bounds);

        _scene.Play(_box.MoveBy((0, 3)), _circle.MoveBy((1, 0)));
        Near.Equal(new Box(-3.5, -1.5, 4.5, 4), frame.Bounds);

        // they can be in groups, or framed again
        _scene.Group(_circle, _box).Center += (1, 0);
        Near.Equal(new Box(-2.5, -1.5, 5.5, 4), frame.Bounds);
        Near.Equal(new Box(-3, -2, 6, 4.5), _scene.Rectangle([_circle, frame], margin: 0.5).Bounds);
        Assert.Contains(
            "around 2 things from the Circle at (-1, 0) to the Rectangle at (4, 3)",
            Assert.Throws<InvalidOperationException>(() => frame.MoveBy((1, 0))).Message);
    }

    [Fact]
    public void Arrow_FromSomethingPinned_GoesToItWhereverTheCameraIs()
    {
        _circle.Pinned = true;
        var arrow = _scene.Segment(_circle, _box);
        _scene.Add(_circle, _box, arrow);
        _scene.Play(_scene.Camera.ZoomTo((3, 0), width: 8));

        // the box is in the middle and twice as large, and the circle is where it was
        Assert.Equal(2, _scene.PictureAt(1).Pieces.Count);
        Near.Equal([(-2, 0), (2, 0)], ((Line)_scene.PictureAt(0).Pieces[^1]).Points);
    }

    [Fact]
    public void Follower_WhenToldToMove_SaysWhatItFollows()
    {
        var arrow = _scene.Arrow(_circle, _box);
        var frame = _scene.Rectangle(_box);
        Action[] changes =
        [
            () => arrow.To = (0, 0),
            () => arrow.From = (0, 0),
            () => arrow.Center = (0, 0),
            () => arrow.Angle = 1,
            () => arrow.Scale = 2,
            () => arrow.Pinned = true,
            () => arrow.MoveTo((0, 0)),
            () => arrow.MoveTo((0, 0), (1, 1)),
            () => arrow.MoveBy((0, 0)),
            () => arrow.Rotate(1),
            () => arrow.ScaleBy(2),
        ];
        foreach (var change in changes)
        {
            var error = Assert.Throws<InvalidOperationException>(change);
            Assert.Contains("between the Circle at (-3, 0) and the Rectangle at (3, 0)", error.Message);
        }

        Assert.Contains(
            "around the Rectangle at (3, 0)",
            Assert.Throws<InvalidOperationException>(() => frame.Width = 3).Message);
        Assert.Contains(
            "make another shape there and use TurnInto",
            Assert.Throws<InvalidOperationException>(frame.Unbind).Message);

        // everything else about it is its own
        arrow.Color = SceneColor.Rust;
        frame.LineWidth = 9;
        _scene.Play(arrow.Grow(), frame.Draw());
        _scene.Play(arrow.Pulse(), frame.FadeTo(0.5));
    }

    [Fact]
    public void Unbind_OfAFrameWithABoundColour_EndsOnlyThat()
    {
        var frame = _scene.Rectangle(_box).Bind(it => it.Outline = SceneColor.Red);

        frame.Unbind();
        frame.Outline = SceneColor.Blue;
        _box.Center = (5, 1);

        Near.Equal((5, 1), frame.Center);
        Assert.Throws<InvalidOperationException>(frame.Unbind);
    }

    [Fact]
    public void Follower_WhenItCannotFollow_Throws()
    {
        var stranger = new Scene().Dot((1, 2));

        Assert.Contains("to itself", Assert.Throws<ArgumentException>(() => _scene.Arrow(_box, _box)).Message);
        Assert.Contains(
            "another scene", Assert.Throws<ArgumentException>(() => _scene.Segment(_box, stranger)).Message);
        Assert.Throws<ArgumentException>(() => _scene.Rectangle(stranger));
        Assert.Throws<ArgumentException>(() => _scene.Rectangle([_box, stranger]));
        Assert.Throws<ArgumentException>(() => _scene.Rectangle([]));
        Assert.Contains(
            "around[1] is null", Assert.Throws<ArgumentException>(() => _scene.Rectangle([_box, null!])).Message);
        Assert.Throws<InvalidOperationException>(() => _scene.Rectangle(_scene.Plane()));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Arrow(_circle, _box, gap: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Rectangle(_box, margin: -0.1));
        _scene.Arrow(_circle, _box, gap: 0);
        _scene.Rectangle(_box, margin: 0);
    }
}
