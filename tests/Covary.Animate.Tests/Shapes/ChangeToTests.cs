using Covary.Animate.Drawing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Shapes;

/// <summary>Things that go on as the same object with other words or points.</summary>
public class ChangeToTests
{
    private static readonly Point[] Triangle = [(0, 0), (2, 0), (0, 2)];

    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });

    [Fact]
    public void ChangeTo_ForWords_SaysTheNewOnesAfterwards()
    {
        var text = _scene.Text((1, 2), "arriving", SceneColor.Blue);
        _scene.Add(text);
        _scene.Play(text.ChangeTo("arrived"));

        Assert.Equal(["arriving"], WordsAt(0));
        Assert.Equal(["arrived"], WordsAt(1));
        Assert.All(WordsAt(0.5), Assert.Null);
        Assert.Contains("\"arrived\"", text.Description);
        Near.Equal(_scene.Text((1, 2), "arrived").Bounds, text.Bounds);
        Near.Equal((1, 2), text.Center);

        IEnumerable<string?> WordsAt(double time) =>
            _scene.PictureAt(time).Pieces.Select(piece => ((Silhouette)piece).Words);
    }

    [Theory]
    [InlineData(Side.Left)]
    [InlineData(Side.Right)]
    [InlineData(Side.Above)]
    [InlineData(Side.Below)]
    public void ChangeTo_ForWordsWithAnAnchor_KeepsThatSideWhereItIs(Side anchor)
    {
        var text = _scene.Text((1, 2), "a", anchor: anchor);
        _scene.Add(text);
        _scene.Play(text.ChangeTo("three\nlong\nlines"), text.MoveBy((0, 1)));

        for (var time = 0.0; time <= 1; time += 0.125)
        {
            var (box, up) = (_scene.At(time, () => text.Bounds), Easing.Smooth(time));
            var side = anchor switch
            {
                Side.Left => new Point(box.Left, box.Center.Y),
                Side.Right => new Point(box.Right, box.Center.Y),
                Side.Above => new Point(box.Center.X, box.Top),
                _ => new Point(box.Center.X, box.Bottom),
            };
            Near.Equal((1, 2 + up), side);
            Near.Equal(box.Center, _scene.At(time, () => text.Center));
        }
    }

    [Theory]
    [InlineData("no", "much longer words")]
    [InlineData("much longer words", "no")]
    public void Bounds_WhileWordsChange_HasAllLettersInIt(string from, string to)
    {
        var text = _scene.Text((0, 0), from);
        _scene.Add(text);
        _scene.Play(text.ChangeTo(to).With(Easing.Linear));

        for (var k = 0; k <= 50; k++)
        {
            var box = _scene.At(k / 50.0, () => text.Bounds);
            var letters = _scene.PictureAt(k / 50.0).Pieces.Cast<Silhouette>()
                .Where(it => it.Opacity > 1e-9)
                .SelectMany(it => it.Parts.SelectMany(part => part.Map(it.Place.Map).ToPolylines(4)))
                .SelectMany(line => line);
            Assert.All(letters, point => Assert.InRange(point.X, box.Left - 1e-9, box.Right + 1e-9));
        }
    }

    [Fact]
    public void ChangeTo_ForWords_IsWhatFollowsThemGoesBy()
    {
        var text = _scene.Text((0, 0), "a");
        var (frame, label) = (_scene.Rectangle(text, margin: 0), text.Label("b", Side.Right));
        _scene.Add(text, frame);
        _scene.Play(text.ChangeTo("a longer text"));

        Near.Equal(text.Bounds, frame.Bounds);
        Assert.Equal(text.Bounds.Right + 0.2, label.Bounds.Left, 1e-12);
    }

    [Fact]
    public void ChangeTo_Twice_GoesOnFromTheFirst()
    {
        var text = _scene.Text((0, 0), "one");
        _scene.Add(text);
        _scene.Play(Animation.InTurn(text.ChangeTo("two"), text.ChangeTo("three")));

        Assert.Equal("two", ((Silhouette)Assert.Single(_scene.PictureAt(1).Pieces)).Words);
        Assert.Equal("three", ((Silhouette)Assert.Single(_scene.PictureAt(2).Pieces)).Words);
        var error = Assert.Throws<InvalidOperationException>(
            () => _scene.Play(text.ChangeTo("four"), text.ChangeTo("five")));
        Assert.Contains("already changes", error.Message);
    }

    [Fact]
    public void ChangeTo_WhenItCannot_SaysWhy()
    {
        var text = _scene.Text((0, 0), "one");

        Assert.Contains("There is no outline", Assert.Throws<ArgumentException>(() => text.ChangeTo("\u0301")).Message);
        Assert.Throws<ArgumentNullException>(() => text.ChangeTo(null!));
        Assert.Throws<InvalidOperationException>(() => _scene.Play(text.ChangeTo("two"))); // it is not there
        Assert.Throws<ArgumentException>(() => _scene.Polygon(Triangle).ChangeTo([(0, 0), (1, 1)]));
        Assert.Throws<ArgumentException>(() => _scene.Curve(Triangle).ChangeTo([(0, 0)]));
        Assert.Throws<ArgumentException>(() => _scene.Curve(Triangle).ChangeTo([(0, 0), (double.NaN, 1)]));
    }

    [Fact]
    public void ChangeTo_ForACurve_GoesThroughTheNewPointsHoweverItHasMoved()
    {
        var curve = _scene.Curve(Triangle);
        var group = _scene.Group(curve, _scene.Dot((5, 5)));
        _scene.Add(group);
        (group.Center, group.Angle, group.Scale) = ((1, -1), 0.7, 3);
        curve.Angle = 2;
        Point[] points = [(-3, 1), (-1, 4), (0, 2), (2, 1), (3, 3)];
        _scene.Play(curve.ChangeTo(points));

        Near.Equal(points, curve.PiecesOnScene().OfType<Line>().Single().Points);
        Near.Equal((0, 2.5), curve.Center);
        Near.Equal(points[^1], curve.At(1));
        Assert.Equal(2, curve.Angle, 1e-12);

        // and it goes on moving like anything else
        _scene.Play(curve.MoveBy((1, 0)));
        Near.Equal(points[0] + (1, 0), curve.At(0));
    }

    [Fact]
    public void ChangeTo_ForAPolygon_BendsItIntoOneWithMoreCorners()
    {
        var polygon = _scene.Polygon(Triangle);
        _scene.Add(polygon);
        _scene.Play(polygon.ChangeTo([(4, 0), (6, 0), (6, 2), (4, 2)]));

        // the corner at (6, 2) comes out of the middle of the long side
        var halfway = ((Area)_scene.PictureAt(0.5).Pieces[0]).Corners;
        foreach (var corner in new Point[] { (2, 0), (4, 0), (2, 2), (3.5, 1.5) })
            Assert.Contains(halfway, point => point.IsNear(corner));
        Assert.Equal(4, halfway.Count);
        Near.Equal((5, 1), polygon.Center);
    }

    [Fact]
    public void ChangeTo_ForADashedPolygon_LetsItsDashesStartWhereTheNewOnesDo()
    {
        // the same square, but its first corner is the next one, so the dashes go a quarter of the way around
        Point[] square = [(0, 0), (4, 0), (4, 4), (0, 4)];
        var polygon = _scene.Polygon(square, fill: null, outline: SceneColor.Ink, dashed: true);
        _scene.Add(polygon);
        _scene.Play(polygon.ChangeTo([.. square[1..], square[0]]));

        Point[] starts = [.. new[] { 0, 0.5, 1 }.Select(time => ((Area)_scene.PictureAt(time).Pieces[0]).Corners[0])];
        Near.Equal([(0, 0), (2, 0), (4, 0)], starts);
    }

    [Fact]
    public void ChangeTo_WhileItMoves_Throws()
    {
        AssertRefused("Center", polygon => polygon.MoveBy((1, 0)));
        AssertRefused("Angle", polygon => polygon.Rotate(1));

        void AssertRefused(string what, Func<Polygon, Animation> move)
        {
            var polygon = _scene.Polygon(Triangle);
            _scene.Add(polygon);

            var error = Assert.Throws<InvalidOperationException>(
                () => _scene.Play(polygon.ChangeTo(Triangle), move(polygon)));
            Assert.Contains($"Polygon.{what} already changes", error.Message);
        }
    }

    [Fact]
    public void Copy_Halfway_StaysAsItIsThen()
    {
        var text = _scene.Text((-3, 0), "short");
        var polygon = _scene.Polygon(Triangle);
        var curve = _scene.Curve(Triangle);
        _scene.Add(text, polygon, curve);
        _scene.Start(text.ChangeTo("shirt"));
        _scene.Start(polygon.ChangeTo([(4, 0), (6, 0), (6, 2), (4, 5)]));
        _scene.Start(curve.ChangeTo([(4, 0), (6, 0), (6, 2), (4, 5)]));
        _scene.Wait(0.5);

        foreach (var original in new Drawable[] { text, polygon, curve })
        {
            var copy = original.Copy();
            var expected = PointsOf(original);
            Near.Equal(expected, PointsOf(copy));

            _scene.Wait(0);
            Near.Equal(expected, _scene.At(0.5, () => PointsOf(copy)));
        }

        static Point[] PointsOf(Drawable drawable) =>
            [.. drawable.PiecesOnScene().SelectMany(piece => piece.Extent)];
    }
}
