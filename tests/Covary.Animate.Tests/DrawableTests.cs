using Covary.Animate.Drawing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Tests;

/// <summary>Where things are, however they have been moved, turned and scaled.</summary>
public class DrawableTests
{
    private const double QuarterTurn = Math.PI / 2;

    private readonly Scene _scene = new();
    private readonly Rectangle _box;

    public DrawableTests()
    {
        _box = _scene.Rectangle((1, 1), width: 4, height: 2);
        _scene.Add(_box);
    }

    [Fact]
    public void MoveToAndMoveBy_WhenPlayedInTurn_EndWhereTheySay()
    {
        _scene.Play(Animation.InTurn(_box.MoveBy((3, 0)), _box.MoveTo((1, 0)), _box.MoveBy((0, 2))));

        Assert.Equal((4, 1), _scene.At(1, () => _box.Center));
        Assert.Equal((1, 0), _scene.At(2, () => _box.Center));
        Assert.Equal((1, 2), _box.Center);
        Near.Equal([(-1, 1), (3, 1), (3, 3), (-1, 3)], CornersAt(3));
    }

    [Fact]
    public void Rotate_WhenAboutItsMiddle_LetsItMoveAtTheSameTime()
    {
        // a wheel that rolls
        _scene.Play(_box.MoveBy((4, 0)), _box.Rotate(QuarterTurn));

        Assert.Equal((3, 1), _scene.At(0.5, () => _box.Center));
        Assert.Equal(QuarterTurn / 2, _scene.At(0.5, () => _box.Angle), 1e-15);
        Near.Equal([(6, -1), (6, 3), (4, 3), (4, -1)], CornersAt(1));
        Near.Equal(new Box(4, -1, 6, 3), _box.Bounds);
    }

    [Fact]
    public void Rotate_WhenAboutAnotherPoint_TakesTheMiddleAlongACircle()
    {
        _scene.Play(_box.Rotate(2 * QuarterTurn, about: (0, 1)));

        Near.Equal((0, 2), _scene.At(0.5, () => _box.Center));
        Near.Equal((-1, 1), _box.Center);
        Assert.Equal(Math.PI, _box.Angle);
    }

    [Fact]
    public void ScaleBy_WhenAboutAnotherPoint_TakesTheMiddleAway()
    {
        _scene.Play(_box.ScaleBy(3, about: (0, 0)));

        Assert.Equal((3, 3), _box.Center);
        Assert.Equal(3, _box.Scale);
        Near.Equal(new Box(-3, 0, 9, 6), _box.Bounds);

        _scene.Play(_box.ScaleBy(0.5));
        Assert.Equal(1.5, _box.Scale);
        Assert.Equal((3, 3), _box.Center);
    }

    [Fact]
    public void RotateAndMove_WhenAboutAnotherPoint_CannotRunTogether()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_box.MoveBy((1, 0)), _box.Rotate(1, about: (0, 0))));

        Assert.Contains("Rectangle.Center already changes from 0 s to 1 s", error.Message);
    }

    [Fact]
    public void CenterAngleAndScale_WhenSet_HoldFromThenOn()
    {
        _scene.Wait();
        _box.Center = (0, 0);
        _box.Angle = QuarterTurn;
        _box.Scale = 2;

        Near.Equal([(2, -4), (2, 4), (-2, 4), (-2, -4)], CornersAt(1));
        Near.Equal([(-1, 0), (3, 0), (3, 2), (-1, 2)], CornersAt(0.999));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(-1e-9, false)]
    [InlineData(50, false)]
    [InlineData(double.NaN, false)]
    public void Opacity_WhenOutsideZeroToOne_Throws(double opacity, bool isAllowed)
    {
        if (isAllowed)
        {
            _box.Opacity = opacity;
            _box.FadeTo(opacity);
            return;
        }

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => _box.Opacity = opacity);
        Assert.Contains("Rectangle.Opacity", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => _box.FadeTo(opacity));
    }

    [Fact]
    public void Opacity_WhenOnlyRoundingIsOutsideZeroToOne_CountsAsTheEnd()
    {
        var one = Math.BitIncrement(1.0);

        _box.Opacity = one;
        Assert.Equal(1, _box.Opacity);

        // an easing is as likely to be off by that
        _scene.Play(_box.FadeTo(-1e-17).With(t => t is > 0 and < 1 ? one : t));
        _scene.Play(_box.FadeTo(one));
        _scene.Play(_box.FadeOut().With(t => t is > 0 and < 1 ? one : t));

        Assert.Equal([0.0, 0.0, 1.0], new[] { 0.5, 1, 2 }.Select(time => _scene.At(time, () => _box.Opacity)));
        Assert.Empty(_scene.PictureAt(2.5).Pieces);
    }

    [Theory]
    [InlineData(1e-6, true)]
    [InlineData(1e6, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(double.PositiveInfinity, false)]
    public void Scale_WhenNotAboveZero_Throws(double scale, bool isAllowed)
    {
        if (isAllowed)
        {
            _box.Scale = scale;
            _box.ScaleBy(scale);
            return;
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => _box.Scale = scale);
        Assert.Throws<ArgumentOutOfRangeException>(() => _box.ScaleBy(scale));
    }

    [Fact]
    public void MoveTo_WhenThePointIsNotOnAFlatCanvas_Throws()
    {
        foreach (var point in new Point[] { (double.NaN, 0), (0, double.PositiveInfinity), (0, 0, 1) })
        {
            Assert.Throws<ArgumentException>(() => _box.MoveTo(point));
            Assert.Throws<ArgumentException>(() => _box.MoveBy(point));
            Assert.Throws<ArgumentException>(() => _box.Center = point);
            Assert.Throws<ArgumentException>(() => _box.Rotate(1, about: point));
            Assert.Throws<ArgumentException>(() => _box.ScaleBy(1, about: point));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => _box.Rotate(double.NaN));
    }

    [Fact]
    public void ScaleBy_WhenTheEasingTakesItBelowZero_NamesTheScale()
    {
        // down to 1 - 2 * 0.5 = 0 in the middle, where 1 - 0.5 = 0.5 would still be allowed
        Func<double, double> overshoot = t => t + 4 * t * (1 - t);
        _scene.Play(_box.ScaleBy(1 / 3.0).With(overshoot));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0.5));

        Assert.Contains("The easing takes Rectangle.Scale out of its range at 0.5 s", error.Message);
        Assert.Equal(1 / 3.0, _box.Scale, 1e-15);
    }

    [Fact]
    public void FadeTo_WhenItGoesToZero_StaysOnTheScene()
    {
        _scene.Play(_box.FadeTo(0));
        Assert.Equal([_box], _scene.Shown);
        Assert.Empty(_scene.PictureAt(1).Pieces);

        _scene.Play(_box.FadeTo(0.5));
        Assert.Equal(0.25, _scene.PictureAt(1.5).Pieces.Single().Opacity);
    }

    [Fact]
    public void Pulse_WhenPlayed_SwellsByAFifthAndComesBackWithAnyEasing()
    {
        _scene.Play(_box.Pulse());
        _scene.Play(_box.Pulse().With(Easing.Linear));

        foreach (var middle in new[] { 0.5, 1.5 })
        {
            Near.Equal([(-1.4, -0.2), (3.4, -0.2), (3.4, 2.2), (-1.4, 2.2)], CornersAt(middle));
            Assert.Equal(1, _scene.At(middle, () => _box.Scale));
        }

        Near.Equal([(-1, 0), (3, 0), (3, 2), (-1, 2)], CornersAt(1));
        Near.Equal([(-1, 0), (3, 0), (3, 2), (-1, 2)], CornersAt(2));
    }

    [Fact]
    public void Grow_WhenHalfway_IsHalfAsLargeAboutTheMiddleOrTheTail()
    {
        var box = _scene.Rectangle((1, 1), 4, 2);
        var arrow = _scene.Arrow((1, 0), (5, 2));
        box.Angle = QuarterTurn;

        _scene.Play(box.Grow(), arrow.Grow());

        var pieces = _scene.PictureAt(0.5).Pieces;
        Near.Equal([(1.5, 0), (1.5, 2), (0.5, 2), (0.5, 0)], ((Area)pieces[1]).Corners);
        Near.Equal([(1, 0), (3, 1)], ((Line)pieces[2]).Points);
        Assert.Single(_scene.PictureAt(0).Pieces); // nothing of either yet
    }

    [Fact]
    public void Bounds_WhileItComesIn_IsTheBoxOfAllOfIt()
    {
        var circle = _scene.Circle((3, 0), radius: 2);
        Assert.Equal(new Box(1, -2, 5, 2), circle.Bounds);

        _scene.Play(circle.Grow());

        Near.Equal(new Box(1, -2, 5, 2), _scene.At(0.1, () => circle.Bounds));
    }

    [Fact]
    public void OnLayer_InTheLineThatMakesIt_PutsItBehindWhatWasThereBefore()
    {
        var word = _scene.Text((0, 0), "word");
        Rectangle marker = _scene.Rectangle(word, fill: SceneColor.Blue).OnLayer(-1);
        _scene.Add(word, marker);

        Assert.Equal(-1, marker.Layer);
        Assert.Equal([marker, _box, word], _scene.Shown);
    }

    [Fact]
    public void Layer_OfACopyFromAGroup_IsTheOneItWasDrawnOn()
    {
        var group = _scene.Group(_scene.Dot((0, 0)).OnLayer(1), _scene.Dot((1, 0))).OnLayer(4);

        var copies = _scene.Group(group.Members.Select(member => member.Copy()));

        Assert.Equal([1, 0], group.Members.Select(member => member.Layer));
        Assert.Equal([5, 4], copies.Members.Select(member => member.Layer));
    }

    [Fact]
    public void Layer_WhenChangedOverTime_ChangesAtOnce()
    {
        _scene.Play(_box.Change(b => b.Layer = 3));

        Assert.Equal(3, _scene.At(0.5, () => _box.Layer));
    }

    private IReadOnlyList<Point> CornersAt(double time) => ((Area)_scene.PictureAt(time).Pieces.Single()).Corners;
}
