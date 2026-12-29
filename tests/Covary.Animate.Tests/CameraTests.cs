using Covary.Animate.Drawing;

namespace Covary.Animate.Tests;

public class CameraTests
{
    private readonly Scene _scene = new();

    [Fact]
    public void ZoomTo_WhenAPointIsGiven_PutsItInTheMiddle()
    {
        var dot = _scene.Dot((3, 1), radius: 0.1);
        var segment = _scene.Segment((2, 1), (4, 1), lineWidth: 5);
        _scene.Add(dot, segment);

        _scene.Play(_scene.Camera.ZoomTo((2, 1), width: 4));

        // four times as large. Lines keep their width, and dots grow
        var (disc, line) = Seen(1);
        Near.Equal((4, 0), disc.Center);
        Assert.Equal(0.4, disc.Radius, 1e-15);
        Near.Equal([(0, 0), (8, 0)], line.Points);
        Assert.Equal(5, line.Stroke.Width);

        // halfway it is at (1, 0.5), and 10 units wide
        (disc, _) = Seen(0.5);
        Near.Equal((3.2, 0.8), disc.Center);

        // the scene itself has not changed
        Assert.Equal((3, 1), dot.Center);
        Near.Equal(new Box(2, 1, 4, 1), segment.Bounds);

        (Disc, Line) Seen(double time) =>
            _scene.PictureAt(time).Pieces is [Disc a, Line b] ? (a, b) : throw new InvalidOperationException();
    }

    [Fact]
    public void Reset_AfterAnything_ShowsTheWholeSceneAgain()
    {
        _scene.Add(_scene.Dot((3, 1)));
        var before = _scene.PictureAt(0).ToSvg();
        _scene.Wait();
        _scene.Camera.Center = (5, 5);
        _scene.Camera.Width = 2;

        _scene.Play(_scene.Camera.Reset());

        Assert.Equal(((0, 0), 16), (_scene.Camera.Center, _scene.Camera.Width));
        Assert.Equal(before, _scene.PictureAt(2).ToSvg());
    }

    [Theory]
    [InlineData(6, 1, 7)] // as wide as the picture with half a unit on each side
    [InlineData(1, 8, 16)] // 9 high, which is 16 across
    [InlineData(0, 0, 16.0 / 9)]
    public void ZoomTo_WhenAThingIsGiven_FitsItWithSomeRoom(double width, double height, double expected)
    {
        var box = _scene.Rectangle((2, 1), width, height);
        _scene.Add(box);

        _scene.Play(_scene.Camera.ZoomTo(box));

        Assert.Equal((2, 1), _scene.Camera.Center);
        Assert.Equal(expected, _scene.Camera.Width, 1e-12);
    }

    [Fact]
    public void ZoomTo_WhenTheThingMovesInTheSamePlay_GoesWhereItWillBe()
    {
        var box = _scene.Rectangle((0, 0), 6, 1);
        _scene.Add(box);

        _scene.Play(_scene.Camera.ZoomTo(box, margin: 1), box.MoveBy((3, 2)), box.ScaleBy(2));

        Near.Equal((3, 2), _scene.Camera.Center);
        Assert.Equal(14, _scene.Camera.Width, 1e-12);
    }

    [Fact]
    public void ZoomTo_AThingWithLabels_HasThemInThePicture()
    {
        // the word is 1 high and 0.2 above, so all of it goes from -1 to 2.2
        var scene = new Scene(Theme.Night with { TextSize = 1 });
        var circle = scene.Circle((3, 0), 1);
        var label = circle.Label("a");
        scene.Add(circle);

        scene.Play(scene.Camera.ZoomTo(circle, margin: 0));
        Near.Equal((3, 0.6), scene.Camera.Center);
        Assert.Equal(3.2 * 16 / 9, scene.Camera.Width, 1e-12);

        // one that has gone does not count, and another one is no reason to complain
        scene.Play(label.FadeOut());
        scene.Play(scene.Camera.ZoomTo(circle, margin: 0));
        circle.Label("b");
        scene.Wait();
        Near.Equal((3, 0), scene.Camera.Center);
    }

    [Fact]
    public void ZoomTo_WhenTheThingIsToldToMoveAfterwards_ThrowsOnceTheCameraIsThere()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        _scene.Start(_scene.Camera.ZoomTo(dot, 1).Over(2));
        _scene.Play(dot.MoveBy((3, 0)));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Wait(1));

        Assert.Contains("The Dot at (3, 0) is not where the camera goes, which was worked out for 2 s", error.Message);
    }

    [Fact]
    public void ZoomTo_WhenALabelIsToldToChangeAfterwards_ThrowsOnceTheCameraIsThere()
    {
        var dot = _scene.Dot((0, 0));
        var label = dot.Label("a");
        _scene.Add(dot);
        _scene.Start(_scene.Camera.ZoomTo(dot).After(1));
        _scene.Play(label.ScaleBy(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Wait(2));

        Assert.Contains("The Dot at (0, 0), with its labels, is not where the camera goes", error.Message);
    }

    [Fact]
    public void ZoomTo_WhenTheThingMovesBeforeTheZoomStarts_ThrowsBeforeAPictureToo()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        _scene.Start(_scene.Camera.ZoomTo(dot, 1).After(1));
        _scene.Play(dot.ScaleBy(2));

        Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0.5));
    }

    [Fact]
    public void ZoomTo_WhenTheThingChangesInOtherWaysOrLater_GoesThere()
    {
        // turned by 1, no corner of the circle is at its side, and close by it has more of them
        var circle = _scene.Circle((3, 0), 1, SceneColor.Blue);
        _scene.Add(circle);
        _scene.Start(circle.Rotate(1));
        _scene.Start(_scene.Camera.ZoomTo(circle).Over(2));
        _scene.Play(circle.Change(c => { c.Fill = SceneColor.Red; c.LineWidth = 2; }));
        _scene.Play(circle.FadeTo(0.5), circle.Pulse(), circle.MoveBy((0, 1)).After(1));

        Assert.Equal(0, _scene.At(2, () => _scene.Camera.Center).Y, 1e-3);
        Near.Equal((3, 1), circle.Center);
    }

    [Fact]
    public void ZoomTo_WhenItTakesNoTime_LeavesTheThingFreeAfterThat()
    {
        var dot = _scene.Dot((3, 0));
        _scene.Add(dot);
        _scene.Play(_scene.Camera.ZoomTo(dot).Over(0));

        dot.Center = (4, 0);
        _scene.Play(dot.MoveBy((1, 0)));

        Near.Equal((3, 0), _scene.Camera.Center);
    }

    [Fact]
    public void ZoomTo_WhenSomethingInTheGroupIsPinned_NamesIt()
    {
        var title = _scene.Dot((0, 4));
        title.Pinned = true;
        var group = _scene.Group(title, _scene.Dot((3, 0)));
        _scene.Add(group);

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_scene.Camera.ZoomTo(group)));

        Assert.Contains("The Dot at (0, 4) is pinned", error.Message);
    }

    [Fact]
    public void ZoomTo_WhenTwoRunTogether_Throws() => Assert.Contains(
        "Camera.Center already changes",
        Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_scene.Camera.ZoomTo((1, 0), 4), _scene.Camera.Reset())).Message);

    [Fact]
    public void ZoomTo_WhenItCannotBeDone_Throws()
    {
        var camera = _scene.Camera;
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.ZoomTo((0, 0), 0));
        Assert.Throws<ArgumentException>(() => camera.ZoomTo((double.NaN, 0), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.ZoomTo(_scene.Dot((0, 0)), margin: -1));
        Assert.Throws<ArgumentException>(() => camera.ZoomTo(new Scene().Dot((0, 0))));
        Assert.Throws<ArgumentOutOfRangeException>(() => camera.Width = -1);
        Assert.Throws<InvalidOperationException>(() => camera.ZoomTo(_scene.Plane()));

        var pinned = _scene.Dot((0, 0));
        pinned.Pinned = true;
        Assert.Contains(
            "is pinned to the picture",
            Assert.Throws<InvalidOperationException>(() => _scene.Play(camera.ZoomTo(pinned))).Message);
    }

    [Fact]
    public void Pinned_WhenTheCameraMoves_KeepsThePlaceOnThePicture()
    {
        var title = _scene.Rectangle((-5, 3), 2, 1);
        title.Pinned = true;
        _scene.Add(title);
        _scene.Play(_scene.Camera.ZoomTo((3, -2), width: 4));

        foreach (var time in new[] { 0, 0.3, 1 })
            Near.Equal([(-6, 2.5), (-4, 2.5), (-4, 3.5), (-6, 3.5)], CornersAt(time));

        // on the scene it is where one sees it now
        Near.Equal((3 - 5 / 4.0, -2 + 3 / 4.0), title.Bounds.Center);

        title.Pinned = false;
        Near.Equal((-32, 20), Box.Around(CornersAt(1)).Center);
    }

    [Fact]
    public void Pinned_ForAGroupAPlaneOrAMember_HoldsOnce()
    {
        var plane = _scene.Plane(x: (0, 2), y: (0, 2));
        var onPlane = plane.Rectangle((1, 1), 1, 1);
        var inGroup = _scene.Rectangle((4, 0), 1, 1);
        var group = _scene.Group(inGroup, _scene.Dot((5, 0)));
        _scene.Add(onPlane, group);
        plane.Pinned = true;
        onPlane.Pinned = true;
        group.Pinned = true;
        inGroup.Pinned = true;

        _scene.Play(_scene.Camera.ZoomTo((3, 3), width: 2));

        var pieces = _scene.PictureAt(1).Pieces;
        Near.Equal((0, 0), Box.Around(((Area)pieces[0]).Corners).Center);
        Near.Equal((4, 0), Box.Around(((Area)pieces[1]).Corners).Center);
        Near.Equal((5, 0), ((Disc)pieces[2]).Center);
    }

    [Fact]
    public void Circle_WhenTheCameraIsClose_HasMoreCorners()
    {
        _scene.Add(_scene.Circle((0, 0), 4));
        _scene.Play(_scene.Camera.ZoomTo((4, 0), width: 0.16));

        // no side may be a tenth of a pixel off, and a unit of the picture has 120 pixels
        foreach (var time in new[] { 0, 0.5, 1 })
        {
            var corners = CornersAt(time);
            var center = Box.Around(corners).Center;
            var off = (corners[0] - center).Length - ((corners[0] + corners[1]) / 2 - center).Length;
            Assert.True(120 * off < 0.1, $"{120 * off} pixels at {time}");
        }
    }

    [Fact]
    public void Bounds_OfACircleWhenTheCameraIsClose_AreTheSame()
    {
        var circle = _scene.Circle((0, 0), 1);
        circle.Angle = 0.01; // so that no corner is at the very top
        var before = circle.Bounds;

        _scene.Camera.Width = 0.01;

        Assert.Equal(before, circle.Bounds);
    }

    private IReadOnlyList<Point> CornersAt(double time) => ((Area)_scene.PictureAt(time).Pieces[0]).Corners;
}
