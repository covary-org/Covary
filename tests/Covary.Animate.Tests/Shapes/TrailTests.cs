using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Shapes;

public class TrailTests
{
    private readonly Scene _scene = new();
    private readonly Dot _dot;

    public TrailTests()
    {
        _dot = _scene.Dot((0, 0));
        _scene.Add(_dot);
    }

    [Fact]
    public void Trail_BehindAThing_IsWhereItWasSinceTheTrailCameIn()
    {
        _scene.Play(_dot.MoveTo((1, 0)));
        _scene.Add(_scene.Trail(_dot, Red));
        _scene.Play(_dot.MoveTo((1, 2)));
        _scene.Play(_dot.MoveTo((4, 2)));

        // up by 2, and then to the right by 3
        var line = LineAt(3);
        Near.Equal([(1, 0), (4, 2)], [line.Points[0], line.Points[^1]]);
        Assert.Equal(5, LengthOf(line), 1e-9);
        Assert.Contains(line.Points, point => (point - (1, 2)).Length < 1e-9);
        Assert.Equal(1, LengthOf(LineAt(1.5)), 1e-9);
    }

    [Fact]
    public void Trail_WithSomeSeconds_IsOnlyWhatHappenedInThem()
    {
        _scene.Add(_scene.Trail(() => _dot.Center, seconds: 0.5));

        _scene.Play(_dot.MoveTo((4, 0)).Over(2).With(Easing.Linear));

        Near.Equal([(2, 0), (3, 0)], [LineAt(1.5).Points[0], LineAt(1.5).Points[^1]]);
        Assert.Equal(0.4, LengthOf(LineAt(0.2)), 1e-9);
        _scene.Wait();
        Assert.Empty(_scene.PictureAt(3).Pieces.OfType<Line>());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0.5, 1)]
    [InlineData(1, 0.3)]
    public void Trail_WhenItFades_GoesEvenlyFromNothingToItsOwnOpacity(double opacity, double ofColor)
    {
        var trail = _scene.Trail(_dot, Red.WithOpacity(ofColor), seconds: 1, fading: true);
        trail.Opacity = opacity;
        _scene.Add(trail);
        _scene.Play(_dot.MoveTo((4, 0)).Over(2).With(Easing.Linear));

        // it goes from (0, 0) to (2, 0) by now, and a quarter of the way it is a quarter as strong
        var lines = _scene.PictureAt(1).Pieces.OfType<Line>().ToArray();
        foreach (var part in new[] { 0.01, 0.25, 0.5, 0.99 })
        {
            var through = lines.Where(line => line.Points[0].X <= 2 * part)
                .Aggregate(1.0, (left, line) => left * (1 - line.Opacity * ofColor));
            Assert.Equal(part * opacity * ofColor, 1 - through, 0.05);
        }
    }

    [Fact]
    public void Trail_OnAPlaneThatMoves_GoesWithThat()
    {
        var plane = _scene.Plane((-5, 5), (-5, 5), unit: 2);
        var spot = plane.Dot((0, 0));
        var trail = plane.Trail(spot);
        _scene.Add(plane, spot, trail);

        _scene.Play(spot.MoveTo((1, 0)));
        _scene.Play(plane.MoveBy((0, 3)));

        Near.Equal(new Box(0, 3, 2, 3), trail.Bounds);
        Near.Equal((0.5, 0), trail.Center);
    }

    [Fact]
    public void Trail_CanMoveFadeBeLabelledAndTurnIntoSomething()
    {
        var trail = _scene.Trail(_dot);
        var label = trail.Label("way", Side.Above);
        _scene.Add(trail);
        _scene.Play(_dot.MoveTo((2, 0)), trail.MoveBy((0, 1)), trail.Recolor(Blue));
        Near.Equal(new Box(0, 1, 2, 1), trail.Bounds);
        Assert.Equal(1, label.Bounds.Center.X, 1e-12);
        Assert.Throws<InvalidOperationException>(() => _scene.Play(trail.MoveTo((0, 0)), _dot.MoveBy((1, 0))));
    }

    [Fact]
    public void TurnInto_ForATrail_LeavesTheOther()
    {
        var circle = _scene.Circle((0, 0), 1);
        var trail = _scene.Trail(_dot);
        _scene.Add(trail);
        _scene.Play(_dot.MoveTo((2, 0)));

        _scene.Play(trail.TurnInto(circle));

        Assert.Equal([_dot, circle], _scene.Shown);
        Assert.NotEmpty(_scene.PictureAt(1.5).Pieces);
    }

    [Fact]
    public void Copy_OfATrail_HasTheSameLineAndGoesOn()
    {
        var trail = _scene.Trail(_dot);
        _scene.Add(trail);
        _scene.Play(_dot.MoveTo((2, 0)));

        var copy = trail.Copy();
        Near.Equal(trail.Bounds, copy.Bounds);
        _scene.Play(trail.FadeOut(), _dot.MoveTo((3, 0)));

        Near.Equal(new Box(0, 0, 3, 0), copy.Bounds);
    }

    [Fact]
    public void Trail_WhenItsFunctionReadsAVariableThatChanges_Throws()
    {
        var height = 1.0;
        _scene.Add(_scene.Trail(() => (0, height)));
        _scene.Wait();
        height = 2;

        Assert.Contains(
            "function given to Trail",
            Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(1)).Message);
    }

    [Fact]
    public void Trail_WhenItCannotBeDrawn_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Trail(_dot, seconds: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Trail(_dot, seconds: double.NaN));
        Assert.Throws<InvalidOperationException>(() => _scene.Trail(() => (double.NaN, 0)));
        Assert.Throws<ArgumentNullException>(() => _scene.Trail((Drawable)null!));
        Assert.Throws<InvalidOperationException>(() => _scene.Live(() => _scene.Trail(_dot)));
        Assert.Throws<ArgumentException>(() => _scene.Trail(new Scene().Dot((0, 0))));
    }

    private Line LineAt(double time) => _scene.PictureAt(time).Pieces.OfType<Line>().Single();

    private static double LengthOf(Line line) =>
        line.Points.Zip(line.Points.Skip(1), (a, b) => (b - a).Length).Sum();
}
