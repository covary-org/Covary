using Covary.Animate.Drawing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Shapes;

/// <summary>What each shape looks like, as pieces.</summary>
public class ShapesTests
{
    private readonly Scene _scene = new(Theme.Night with { LineWidth = 6 });

    [Fact]
    public void Dot_WhenItGrows_GetsALargerRadius()
    {
        var dot = _scene.Dot((1, 2), SceneColor.Rust, radius: 0.5);
        dot.Scale = 3;

        Assert.Equal(new Disc((1, 2), 1.5, SceneColor.Rust), PieceOf<Disc>(dot));
        Assert.Equal(new Box(-0.5, 0.5, 2.5, 3.5), dot.Bounds);
    }

    [Fact]
    public void Segment_WhenNothingIsSaid_IsInkAndAsThickAsTheThemeSays()
    {
        var line = PieceOf<Line>(_scene.Segment((1, 1), (4, 3)));

        Near.Equal([(1, 1), (4, 3)], line.Points);
        Assert.Equal((new Stroke(SceneColor.Ink, 6), 0), (line.Stroke, line.HeadSize));
    }

    [Fact]
    public void Segment_WhenDashedAndGrown_KeepsItsLineWidth()
    {
        var segment = _scene.Segment((0, 0), (1, 0), SceneColor.Blue, lineWidth: 2, dashed: true);
        segment.Scale = 5;

        Assert.Equal(new Stroke(SceneColor.Blue, 2, Gaps: 1), PieceOf<Line>(segment).Stroke);
    }

    [Fact]
    public void Arrow_WhenGivenOnePoint_StartsAtZeroWithAThickerLine()
    {
        var line = PieceOf<Line>(_scene.Arrow((2, 1), SceneColor.Green));

        Near.Equal([(0, 0), (2, 1)], line.Points);
        Assert.Equal((new Stroke(SceneColor.Green, 9), 1), (line.Stroke, line.HeadSize));
    }

    [Fact]
    public void Arrow_WhenDashed_HasDashesAndAFullHead()
    {
        Arrow[] arrows =
        [
            _scene.Arrow((2, 1), dashed: true),
            _scene.Arrow((1, 1), (2, 1), dashed: true),
            _scene.Arrow(_scene.Dot((1, 1)), _scene.Dot((2, 1)), dashed: true),
        ];

        foreach (var arrow in arrows)
        {
            var line = Assert.IsType<Line>(Assert.Single(arrow.OwnPieces()));
            Assert.Equal((new Stroke(SceneColor.Ink, 9, Gaps: 1), 1), (line.Stroke, line.HeadSize));
        }
    }

    [Fact]
    public void Circle_WhenDrawn_HasAllPointsAtItsRadius()
    {
        var area = PieceOf<Area>(_scene.Circle((3, -1), radius: 2, fill: SceneColor.Blue));

        Assert.All(area.Corners, corner => Assert.Equal(2, (corner - (3, -1)).Length, 1e-12));
        Assert.Equal(SceneColor.Blue, area.Fill);
        Assert.Null(area.Outline);
    }

    [Fact]
    public void FilledShapes_WhenThereIsNoColor_AreOutlinedInInk()
    {
        FilledShape[] shapes =
        [
            _scene.Circle((0, 0), 1),
            _scene.Rectangle((0, 0), 1, 1),
            _scene.Polygon([(0, 0), (1, 0), (0, 1)]),
        ];

        foreach (var shape in shapes)
        {
            Assert.Equal(((SceneColor?)null, SceneColor.Ink), (shape.Fill, shape.Outline));
            Assert.Equal(6, shape.LineWidth);
        }
    }

    [Fact]
    public void FilledShapes_WhenGivenALineWidthAndDashes_HaveAnOutlineLikeThat()
    {
        var around = _scene.Dot((3, 3));
        FilledShape[] shapes =
        [
            _scene.Circle((0, 0), 1, lineWidth: 2, dashed: true),
            _scene.Rectangle((0, 0), 1, 1, lineWidth: 2, dashed: true),
            _scene.Rectangle((0, 0), (1, 1), lineWidth: 2, dashed: true),
            _scene.Rectangle(around, lineWidth: 2, dashed: true),
            _scene.Rectangle([around], lineWidth: 2, dashed: true),
            _scene.Polygon([(0, 0), (1, 0), (0, 1)], lineWidth: 2, dashed: true),
        ];
        foreach (var shape in shapes)
        {
            Assert.Equal(new Stroke(SceneColor.Ink, 2, Gaps: 1), ((Area)shape.OwnPieces()[0]).Outline);
            shape.LineWidth = 3;
            Assert.Equal(3, shape.LineWidth);
        }
    }

    [Fact]
    public void FilledShapes_WhenThereIsOnlyAFill_RefuseALineWidthAndDashes()
    {
        var error = Assert.Throws<ArgumentException>(
            () => _scene.Circle((0, 0), 1, SceneColor.Blue, lineWidth: 2));
        Assert.Contains("There is only a fill", error.Message);
        Assert.Contains("Give an outline, or leave them out: lineWidth: null, dashed: false", error.Message);
        Assert.Throws<ArgumentException>(() => _scene.Rectangle((0, 0), 1, 1, SceneColor.Blue, dashed: true));
        Assert.Throws<ArgumentException>("outline", () => _scene.Polygon(
            [(0, 0), (1, 0), (0, 1)], SceneColor.Blue, outline: null, lineWidth: 1));

        _scene.Circle((0, 0), 1, SceneColor.Blue, SceneColor.Ink, lineWidth: 2);
        _scene.Circle((0, 0), 1, SceneColor.Blue, outline: null, lineWidth: null, dashed: false);

        // without a fill too, the outline is in Ink and has that width
        var polygon = _scene.Polygon([(0, 0), (1, 0), (0, 1)], outline: null, lineWidth: 1);
        Assert.Equal((SceneColor.Ink, 1), (polygon.Outline, polygon.LineWidth));

        // an outline that comes later is allowed, and one that is there can be taken away
        var circle = _scene.Circle((0, 0), 1, SceneColor.Blue);
        circle.LineWidth = 2;
        circle.Outline = SceneColor.Ink;
        circle.Outline = null;
        circle.Copy();
    }

    [Theory]
    [InlineData(1, 1, 4, 3)]
    [InlineData(4, 1, 1, 3)]
    [InlineData(4, 3, 1, 1)]
    public void Rectangle_WhenGivenAnyOppositeCorners_IsTheSame(double x1, double y1, double x2, double y2)
    {
        var rectangle = _scene.Rectangle((x1, y1), (x2, y2));

        Assert.Equal((new Point(2.5, 2), 3, 2), (rectangle.Center, rectangle.Width, rectangle.Height));
        Assert.Equal(new Box(1, 1, 4, 3), rectangle.Bounds);
    }

    [Fact]
    public void Polygon_WhenMade_HasItsMiddleInItsBox()
    {
        var triangle = _scene.Polygon([(0, 0), (4, 0), (0, 2)]);
        Assert.Equal((2, 1), triangle.Center);

        triangle.Center = (0, 0);

        Near.Equal([(-2, -1), (2, -1), (-2, 1)], PieceOf<Area>(triangle).Corners);
    }

    [Fact]
    public void Curve_WhenGivenAFunction_GoesThroughItFromEndToEnd()
    {
        var parabola = _scene.Curve(t => (t, t * t), from: -1, to: 2, samples: 4, arrow: true);

        var line = PieceOf<Line>(parabola);

        Near.Equal([(-1, 1), (0, 0), (1, 1), (2, 4)], line.Points);
        Assert.Equal(1, line.HeadSize);
    }

    [Fact]
    public void CurveAt_WhenPointsAreUnevenlySpaced_GoesByLength()
    {
        // 4 to the right and 2 up, so halfway is after 3
        var curve = _scene.Curve([(0, 0), (1, 0), (4, 0), (4, 2)]);
        Near.Equal((3, 0), curve.At(0.5));
        Near.Equal((0, 0), curve.At(0));
        Near.Equal((4, 2), curve.At(1));
        Near.Equal((4, 2), curve.At(Math.BitIncrement(1.0)));

        curve.Center += (0, 5);
        Near.Equal((3, 5), curve.At(0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.At(1.01));
    }

    [Fact]
    public void Shapes_WhenAnArgumentIsBad_Throw()
    {
        Point bad = (0, double.NaN);
        Action[] calls =
        [
            () => _scene.Dot(bad),
            () => _scene.Dot((0, 0), radius: -1),
            () => _scene.Segment((0, 0), bad),
            () => _scene.Segment((0, 0), (1, 1), lineWidth: 0),
            () => _scene.Arrow(bad),
            () => _scene.Circle((0, 0), radius: double.NaN),
            () => _scene.Rectangle((0, 0), width: 1, height: -1),
            () => _scene.Rectangle((0, 0), bad),
            () => _scene.Rectangle((0, 0), 1, 1, lineWidth: 0),
            () => _scene.Polygon([(0, 0), (1, 1)]),
            () => _scene.Polygon([(0, 0), (1, 1), bad]),
            () => _scene.Curve([(0, 0)]),
            () => _scene.Curve(t => (t, 1 / t), from: 0, to: 1),
            () => _scene.Curve(t => (t, t), from: 0, to: double.PositiveInfinity),
            () => _scene.Curve(t => (t, t), from: 0, to: 1, samples: 1),
        ];

        foreach (var call in calls) Assert.ThrowsAny<ArgumentException>(call);
    }

    [Fact]
    public void Shapes_WhenASizeIsZero_AreAllowed()
    {
        // such as a circle whose radius is a number that passes through 0
        Assert.Equal(0, _scene.Circle((0, 0), radius: 0).Radius);
        Assert.Equal(0, _scene.Rectangle((0, 0), width: 1, height: 0).Height);
        Assert.Equal(0, _scene.Dot((0, 0), radius: 0).Radius);
        Assert.Equal((1, 1), _scene.Segment((1, 1), (1, 1)).To);
    }

    private T PieceOf<T>(Drawable drawable) where T : Piece
    {
        _scene.Add(drawable);

        return Assert.IsType<T>(Assert.Single(_scene.PictureAt(0).Pieces));
    }
}
