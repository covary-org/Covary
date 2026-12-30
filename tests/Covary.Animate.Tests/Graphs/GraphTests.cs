using Covary.Animate.Drawing;
using Covary.Animate.Graphs;

namespace Covary.Animate.Tests.Graphs;

public class GraphTests
{
    private readonly Scene _scene = new();

    // a unit of the axes is one of the scene
    private readonly Axes _axes;

    public GraphTests() => _axes = _scene.Axes(x: (-3, 3), y: (-2, 2), width: 6, height: 4, numbered: false);

    [Fact]
    public void Function_OnAxes_GoesFromEdgeToEdgeAndIsCutAtTheTop()
    {
        var graph = _axes.Function(x => x * x);
        _scene.Add(graph);

        // it reaches the upper edge at the square root of 2, to within a step of 1 / 80
        var line = LineAt(0);
        Assert.Equal((-Math.Sqrt(2), 2), (line[0].X, line[0].Y), Within(1e-4));
        Assert.Equal((Math.Sqrt(2), 2), (line[^1].X, line[^1].Y), Within(1e-4));
        Assert.All(line, point => Assert.Equal(point.X * point.X, point.Y, 1e-4));
        Assert.Equal((0, 1), (graph.Center.X, graph.Center.Y), Within(1e-9)); // the middle of what one sees

        // of nothing it is the middle of the axes
        Near.Equal((4, 0), _scene.Axes((3, 5), (-1, 1)).Function(_ => double.NaN).Center);
    }

    [Fact]
    public void Function_WithEnds_GoesFromOneToTheOther()
    {
        _scene.Add(_axes.Function(x => x, from: -1, to: 0.5));

        var line = LineAt(0);
        Near.Equal((-1, -1), line[0]);
        Near.Equal((0.5, 0.5), line[^1]);
    }

    [Fact]
    public void Function_ThatGoesByANumber_FollowsIt()
    {
        var slope = _scene.Number(0);
        _scene.Add(_axes.Function(x => slope * x));
        _scene.Play(slope.To(0.5).With(Easing.Linear));

        Near.Equal((3, 0), LineAt(0)[^1]);
        Near.Equal((3, 0.75), LineAt(0.5)[^1]);
        Near.Equal((3, 1.5), LineAt(1)[^1]);
    }

    [Fact]
    public void Function_WhenAVariableItReadsChanges_Throws()
    {
        var slope = 1.0;
        _scene.Add(_axes.Function(x => slope * x));
        _scene.Wait();
        slope = 2;

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0));
        Assert.Contains("function given to Function of the Graph", error.Message);
    }

    [Fact]
    public void ChangeTo_PartOfTheWay_HasGoneThatPartAboveEachX()
    {
        var graph = _axes.Function(Math.Sin);
        _scene.Add(graph);
        _scene.Play(Animation.Together(graph.ChangeTo(Math.Cos), graph.MoveBy((0, 1))).With(Easing.Linear));
        _scene.Play(graph.MoveBy((0, -1)));

        Assert.All(LineAt(0.25), it => Assert.Equal(0.25 + (3 * Math.Sin(it.X) + Math.Cos(it.X)) / 4, it.Y, 1e-9));
        Assert.All(LineAt(2), point => Assert.Equal(Math.Cos(point.X), point.Y, 1e-9));
    }

    [Fact]
    public void ChangeTo_WithAVariableThatAllRoundsShare_IsNoticed()
    {
        var graph = _axes.Function(x => x);
        _scene.Add(graph);

        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            for (var k = 1; k < 4; k++) _scene.Play(graph.ChangeTo(x => x / k));
            _scene.PictureAt(0.5);
        });
        Assert.Contains("function given to ChangeTo of the Graph", error.Message);
    }

    [Fact]
    public void At_IsWhereTheGraphIsNow()
    {
        var graph = _axes.Function(x => x / 2);
        var x = _scene.Number(-2);
        var dot = _axes.Dot((0, 0)).Bind(d => d.Center = graph.At(x));
        _scene.Add(graph, dot);
        _scene.Play(x.To(2).With(Easing.Linear));
        _scene.Play(graph.ChangeTo(_ => 1), graph.MoveBy((0.5, 0)));

        Assert.Equal([(-2, -1), (0, 0), (2, 1), (2.5, 1)], new[] { 0, 0.5, 1, 2 }.Select(CenterAt));

        Point CenterAt(double time) => _scene.At(time, () => dot.Center);
    }

    [Fact]
    public void At_WhereThereIsAGap_Throws()
    {
        var graph = _axes.Function(Math.Log);

        Assert.Equal((1, 0), graph.At(1));
        var error = Assert.Throws<InvalidOperationException>(() => graph.At(-1));
        Assert.Contains("height of NaN at x = -1", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => graph.At(double.NaN));
    }

    [Fact]
    public void Draw_OverAGap_GoesOnWithTheNextPart()
    {
        // two lines of length 1.5, from -2 to -0.5 and from 0.5 to 2
        _scene.Play(_axes.Function(x => Math.Abs(x) < 0.5 ? double.NaN : 0, from: -2, to: 2)
            .Draw().With(Easing.Linear));

        Near.Equal([(-2, 0), (-1.25, 0)], EndsOf(Assert.Single(Lines(0.25))));
        Assert.Equal([-0.5, 1.25], Lines(0.75).Select(line => Math.Round(line[^1].X, 6)));
    }

    [Fact]
    public void Label_IsBesideTheRightEndOfWhatOneSees()
    {
        var label = _axes.Function(x => x * x).Label("square");

        Assert.Equal(Math.Sqrt(2) + 0.2, label.Bounds.Left, 1e-3);
        Assert.Equal(2, label.Bounds.Center.Y, 1e-9);
    }

    [Fact]
    public void ZoomTo_OnAGraph_KeepsItSharp()
    {
        _scene.Add(_axes, _axes.Function(x => x, from: -3, to: 3));
        _scene.Play(_axes.ZoomTo((0, 0.01), (0, 0.01)));

        // from corner to corner, with as many points as before
        var line = _scene.PictureAt(1).Pieces.OfType<Line>().Last().Points;
        Near.Equal([(-3, -2), (3, 2)], EndsOf(line));
        Assert.Equal(481, line.Count);
    }

    [Fact]
    public void Function_OnAPlane_EndsWithItsGrid()
    {
        var plane = _scene.Plane(x: (-2, 2), y: (-1, 1), unit: 2);
        _scene.Add(plane.Function(x => x));

        Near.Equal([(-2, -2), (2, 2)], EndsOf(LineAt(0)));

        var endless = _scene.Plane();
        Assert.Contains("Give it from:", Assert.Throws<InvalidOperationException>(
            () => endless.Function(x => x)).Message);
        Assert.Equal((2, 4), endless.Function(x => x * x, from: 0, to: 2).At(2));
    }

    [Fact]
    public void Function_WithWrongEnds_Throws()
    {
        Assert.Throws<ArgumentException>("from", () => _axes.Function(x => x, from: 1, to: 1));
        Assert.Throws<ArgumentException>("from", () => _axes.Function(x => x, from: 4));
        Assert.Throws<ArgumentOutOfRangeException>("to", () => _axes.Function(x => x, to: double.NaN));
        Assert.Throws<ArgumentNullException>("f", () => _axes.Function(null!));
    }

    [Fact]
    public void Graph_WithNothingToSee_DrawsNothingAndHasNoBox()
    {
        var nothing = _axes.Function(_ => double.NaN);
        nothing.Label("nothing");
        _scene.Add(nothing);

        Assert.Empty(_scene.PictureAt(0).Pieces);
        Assert.Contains("nothing to see", Assert.Throws<InvalidOperationException>(() => nothing.Bounds).Message);
    }

    private IReadOnlyList<Point> LineAt(double time) => Assert.Single(Lines(time));

    private IReadOnlyList<Point>[] Lines(double time) =>
        [.. _scene.PictureAt(time).Pieces.OfType<Line>().Select(line => line.Points)];

    private static Point[] EndsOf(IReadOnlyList<Point> line) => [line[0], line[^1]];

    private static IEqualityComparer<(double, double)> Within(double tolerance) =>
        EqualityComparer<(double X, double Y)>.Create((a, b) =>
            Math.Abs(a.X - b.X) <= tolerance && Math.Abs(a.Y - b.Y) <= tolerance);
}
