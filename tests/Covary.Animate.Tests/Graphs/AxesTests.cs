using Covary.Animate.Drawing;
using Covary.Animate.Graphs;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Graphs;

public class AxesTests
{
    private readonly Scene _scene = new();

    // a unit of x is 2 units of the scene, and one of y is 0.5. The middle of the four edges is (2, 6)
    private readonly Axes _axes;

    public AxesTests() => _axes = _scene.Axes(x: (0, 4), y: (0, 12), center: (1, -1), width: 8, height: 6);

    [Fact]
    public void ToScene_WhenTheUnitsDiffer_StretchesEachByItsOwn()
    {
        Assert.Equal((1, -1), _axes.ToScene((2, 6)));
        Assert.Equal((-3, -4), _axes.ToScene((0, 0)));
        Assert.Equal((3, 0), _axes.ToScene((3, 8)));

        _scene.Add(_axes);
        _scene.Play(_axes.MoveBy((1, 0)), _axes.Rotate(Math.PI / 2), _axes.ScaleBy(2));

        // (2, 1) from the middle becomes (-2, 4)
        Near.Equal((0, 3), _axes.ToScene((3, 8)));
    }

    [Fact]
    public void WhatIsOnThem_KeepsItsShapeAndIsStillInTheirCoordinates()
    {
        var dot = _axes.Dot((3, 8), radius: 0.2);
        var word = _axes.Text((1, 2), "word", size: 0.6);
        _scene.Add(_axes, dot, word);

        var disc = Assert.Single(_scene.PictureAt(0).Pieces.OfType<Disc>());
        Assert.Equal(((3, 0), 0.2), (disc.Center, disc.Radius));
        Assert.Equal(0.6, word.Bounds.Height, 1e-12);

        _scene.Play(dot.MoveTo((1, 2)));
        Assert.Equal((1, 2), dot.Center);
        Near.Equal((-1, -3), _scene.PictureAt(1).Pieces.OfType<Disc>().Single().Center);
    }

    [Fact]
    public void Text_WithAnAnchorOnThem_HasItsMiddleInTheirCoordinates()
    {
        // 1 high, so it is 0.5 above the point on the scene, which is 1 on the y axis
        var word = _axes.Text((1, 2), "word", size: 1, anchor: Side.Below);

        Near.Equal((1, 3), word.Center);
        word.Center = (2, 6);
        Near.Equal((1, -1), word.Bounds.Center);
    }

    [Fact]
    public void WhatIsOnThem_IsCutOffAtTheirEdges()
    {
        // from (0, 0) up to the upper edge, which it meets at x = 2
        _scene.Add(_axes.Segment((0, 0), (4, 24)), _axes.Rectangle((1, 3), (9, 9), Blue));

        var (line, area) = (Pieces<Line>().Single(), Pieces<Area>().Single());

        Near.Equal([(-3, -4), (1, 2)], line.Points);
        Near.Equal(new Box(-1, -2.5, 5, 0.5), Box.Around(area.Corners));
    }

    [Fact]
    public void WhatIsOnThem_WhenTheyZoom_ComesAndGoesAtTheEdges()
    {
        var dot = _axes.Dot((3, 6), radius: 0.5);
        dot.Label("here");
        _scene.Add(_axes, dot);
        _scene.Play(_axes.ZoomTo((0, 2), (0, 12)));

        Assert.Equal((0, 2), _axes.X);
        Assert.Empty(_scene.PictureAt(1).Pieces.OfType<Disc>());
        Assert.DoesNotContain("here", WordsAt(1));
        Assert.Contains("here", WordsAt(0));
        Assert.Equal((3, 6), dot.Center); // it is still there, and has a place

        _scene.Play(_axes.ZoomTo((0, 4), (0, 12)));
        Assert.Contains("here", WordsAt(2));
    }

    [Fact]
    public void WhatIsOnThem_WhenItIsPinned_StaysWhenTheCameraLeavesThem()
    {
        var dot = _axes.Dot((3, 6));
        dot.Pinned = true;
        _scene.Add(_axes, dot);
        _scene.Play(_scene.Camera.ZoomTo((100, 0), 16));

        Near.Equal((3, -1), Assert.Single(_scene.PictureAt(1).Pieces.OfType<Disc>()).Center);
    }

    [Fact]
    public void Words_OnThem_AreNeverCut()
    {
        _scene.Add(_axes.Text((2, -5), "below"));

        Assert.Equal(["below"], WordsAt(0));
    }

    [Fact]
    public void Draw_ForALineThatIsCut_BeginsAtTheEdge()
    {
        // half of the line is inside, from (2, 6) on
        _scene.Add(_axes);
        _scene.Play(_axes.Curve([(-4, 6), (4, 6)], Red).Draw().With(Easing.Linear));

        Near.Equal(
            [(-3, -1), (1, -1)],
            _scene.PictureAt(0.5).Pieces.OfType<Line>().Single(line => line.Stroke.Color.Equals(Red)).Points);
    }

    [Theory]
    [InlineData(2, 6)] // inside
    [InlineData(4, 6)] // half of it is
    public void Draw_ForAShapeWithALineAroundIt_FillsItInTheSecondHalf(double x, double y)
    {
        _scene.Add(_axes);
        _scene.Play(_axes.Circle((x, y), 1, Blue, Red).Draw().With(Easing.Linear));

        Assert.Empty(_scene.PictureAt(0.5).Pieces.OfType<Area>());
        Assert.Equal(0.5, _scene.PictureAt(0.75).Pieces.OfType<Area>().Single().Opacity);
    }

    [Fact]
    public void OwnPieces_HaveALineForEachAxisAndNumbersBesideIt()
    {
        _scene.Add(_axes);

        // both 0 are at the corner, where no line is in the way
        var lines = Pieces<Line>();
        Near.Equal([(-3, -4), (5, -4)], lines[0].Points);
        Near.Equal([(-3, -4), (-3, 2)], lines[1].Points);
        Assert.Equal(["0", "1", "2", "3", "4", "0", "2", "4", "6", "8", "10", "12"], WordsAt(0));

        var one = Pieces<Silhouette>()[1];
        Assert.Equal(-1, Box.Around(one.Extent).Center.X, 1e-12);
        Assert.InRange(Box.Around(one.Extent).Top, -4.3, -4);
    }

    [Fact]
    public void OwnPieces_WhenTheAxesCross_LeaveOutTheZero()
    {
        _scene.Add(_scene.Axes(x: (-2, 2), y: (-1, 1), xLabel: "x"));

        Near.Equal([(-6.5, 0), (6.5, 0)], Pieces<Line>()[0].Points);
        Near.Equal([(0, -3.5), (0, 3.5)], Pieces<Line>()[1].Points);
        Assert.Equal(["x", "\u22122", "\u22121", "1", "2", "\u22121.0", "\u22120.5", "0.5", "1.0"], WordsAt(0));
    }

    [Fact]
    public void Numbers_BesideAnAxisInTheMiddle_AreInFrontOfWhatIsOnTheAxes()
    {
        var axes = _scene.Axes(x: (-2, 2), y: (0, 1));
        var graph = axes.Function(x => 0.5, Red);
        var above = axes.Dot((1, 0.5)).OnLayer(1);
        _scene.Add(axes, graph, _scene.Dot((0, 0), Blue), above);

        // those of x are below the lower edge, where nothing is in the way
        var order = _scene.PictureAt(0).Pieces.Select(piece => piece switch
        {
            Silhouette number => number.Words!,
            Area plate => plate.Fill.Equals(Background) ? "plate" : "?",
            Line { Points.Count: > 2 } => "graph",
            Disc disc => disc.Color.Equals(Blue) ? "over the axes" : "on layer 1",
            _ => "line",
        }).Where(it => it != "line");

        Assert.Equal(
        [
            "\u22122", "\u22121", "0", "1", "2", "graph",
            "plate", "0.2", "plate", "0.4", "plate", "0.6", "plate", "0.8", "plate", "1.0",
            "over the axes", "on layer 1",
        ], order);

        var (box, number) = (Box.Around(Pieces<Area>()[0].Extent), Box.Around(Pieces<Silhouette>()[5].Extent));
        Near.Equal(number.Center, box.Center);
        Assert.Equal(number.Width, box.Width, 1e-12); // and the line around it is wider
    }

    [Fact]
    public void Numbers_WhileTheirAxesTurnIntoSomething_StayInFrontOfTheGraph()
    {
        var axes = _scene.Axes(x: (-2, 2), y: (0, 1));
        var both = _scene.Group(axes, axes.Function(x => 0.5, Red));
        _scene.Add(both);
        _scene.Play(both.TurnInto(_scene.Circle((0, 0), 1)).With(Easing.Linear));

        // the axes fade in the first tenth, as a circle has nothing for a grid
        foreach (var time in new[] { 0, 0.001, 0.05 })
        {
            var pieces = _scene.PictureAt(time).Pieces.ToList();
            var graph = pieces.FindIndex(piece => piece is Area { Fill: null } or Line { Points.Count: > 2 });
            var plate = pieces.FindIndex(piece => piece is Area { Fill: { } fill } && fill.Equals(Background));

            Assert.InRange(graph, 0, plate - 1);
        }
    }

    [Fact]
    public void ZoomTo_WhenAnAxisGoesToTheEdge_LetsWhatDependsOnThatFade()
    {
        // the x axis is in the middle at first, and at the lower edge in the end. Only there is a 0 beside each axis,
        // and the label is below the numbers and not at the right end
        var axes = _scene.Axes(x: (-2, 2), y: (-1, 1), xLabel: "x");
        _scene.Add(axes);
        _scene.Play(axes.ZoomTo((0, 2), (0, 1)).With(Easing.Linear));

        Assert.Equal([1], OpacitiesOf("x", 0));
        Assert.Equal([0.25, 0.75], OpacitiesOf("x", 0.75).Order());
        Assert.Equal([1], OpacitiesOf("x", 1));
        Assert.Empty(OpacitiesOf("0.0", 0));
        Assert.All(OpacitiesOf("0.0", 0.999), opacity => Assert.InRange(opacity, 0.99, 1));
        Assert.Equal([1, 1], OpacitiesOf("0.0", 1));

        double[] OpacitiesOf(string words, double time) =>
        [
            .. _scene.PictureAt(time).Pieces.OfType<Silhouette>()
                .Where(piece => piece.Words == words)
                .Select(piece => Math.Round(piece.Opacity, 12)),
        ];
    }

    [Fact]
    public void ZoomTo_WhenAnAxisLeavesANumber_ShowsThatNoSoonerThanItFades()
    {
        // the y axis goes through 0 at first and through 1 in the end, so neither has a number then
        var axes = _scene.Axes(x: (0, 2), y: (-1, 1));
        _scene.Add(axes);
        _scene.Play(axes.ZoomTo((1, 3), (-1, 1)).With(Easing.Linear));

        Assert.All(new[] { 0, 1e-4 }, time => Assert.InRange(OpacityOf("0.0", time), 0, 1e-3));
        Assert.All(new[] { 1 - 1e-4, 1 }, time => Assert.InRange(OpacityOf("1.0", time), 0, 1e-3));
        Assert.Equal(1, OpacityOf("2.0", 0.5));

        // that of the x axis, which is below its line
        double OpacityOf(string words, double time) => _scene.PictureAt(time).Pieces.OfType<Silhouette>()
            .Where(piece => piece.Words == words && Box.Around(piece.Extent).Top is < 0 and > -1)
            .Select(piece => piece.Opacity).DefaultIfEmpty(0).Max();
    }

    [Theory]
    [InlineData(1, 3, -3.5)]
    [InlineData(-3, -1, 3.5)]
    public void OwnPieces_WhenZeroIsNotThere_PutTheAxisAtTheNearestEdge(double min, double max, double height)
    {
        _scene.Add(_scene.Axes(x: (0, 1), y: (min, max)));

        Near.Equal([(-6.5, height), (6.5, height)], Pieces<Line>()[0].Points);
    }

    [Fact]
    public void OwnPieces_WhenThereIsNoRoom_LeaveOutNumbersAndKeepTheirMarks()
    {
        _scene.Add(_scene.Axes(x: (0, 6), y: (0, 6), width: 13, height: 1.5));

        // 0 to 6 need 0.44 each, and have 0.25
        Assert.Equal(["0", "1", "2", "3", "4", "5", "6", "0", "2", "4", "6"], WordsAt(0));
        Assert.Equal(2 + 7 + 7, Pieces<Line>().Length);
    }

    [Fact]
    public void OwnPieces_WhenThereIsRoomForNoTwoNumbers_KeepOne()
    {
        // even every twentieth is too close, and the numbers are to be read or left out
        _scene.Add(_scene.Axes(x: (0, 6), y: (0, 6), width: 13, height: 0.01));

        Assert.Equal(["0", "1", "2", "3", "4", "5", "6", "0"], WordsAt(0));
    }

    [Fact]
    public void Axes_WithNames_HaveThoseInPlaceOfNumbers()
    {
        _scene.Add(_scene.Axes(x: (-0.5, 1.5), y: (0, 1), width: 4, xNames: ["bus", "train", "too far"]));

        Assert.Equal(["bus", "train"], WordsAt(0).Except(["0.0", "0.2", "0.4", "0.6", "0.8", "1.0"]));
        Near.Equal([(-2, -3.5), (-2, 3.5)], Pieces<Line>()[1].Points); // and not through the first name
        Assert.Equal(-1, Box.Around(Pieces<Silhouette>()[^2].Extent).Center.X, 1e-12);
    }

    [Fact]
    public void Axes_WithoutNumbers_AreTwoLines()
    {
        _scene.Add(_scene.Axes((0, 1), (0, 1), numbered: false));

        Assert.Equal(2, _scene.PictureAt(0).Pieces.Count);
    }

    [Fact]
    public void Axes_WhenBoundToANumber_GoAlongWithIt()
    {
        var t = _scene.Number(5);
        _axes.Bind(a => a.X = (t - 5, t));
        var dot = _axes.Dot((5, 0));
        _scene.Add(_axes, dot);
        _scene.Play(t.To(10).With(Easing.Linear));

        // the 5 comes in at the right and goes out at the left
        Near.Equal((5, -4), _scene.At(0, () => _axes.ToScene(dot.Center)));
        Near.Equal((-3, -4), _axes.ToScene(dot.Center));
        Assert.Equal((2.5, 7.5), _scene.At(0.5, () => _axes.X));
    }

    [Fact]
    public void Axes_WithTheirGraph_AreOneGroupAndACopyOfBoth()
    {
        var graph = _axes.Function(x => 3 * x);
        var both = _scene.Group(_axes, graph);
        _scene.Add(both);
        var copy = both.Copy();
        _scene.Play(copy.MoveBy((0, 2)));

        Near.Equal((-3, -4), Pieces<Line>().First(line => line.Points.Count > 2).Points[0]);
        var moved = _scene.PictureAt(1).Pieces.OfType<Line>().Where(line => line.Points.Count > 2).ToArray();
        Assert.Equal([-4, -2], moved.Select(line => line.Points[0].Y));

        _scene.Remove(_axes, graph); // together, as either takes the other along
        Assert.Equal([copy], _scene.Shown);
    }

    [Fact]
    public void Axes_WhenAnArgumentIsWrong_NameIt()
    {
        Assert.Throws<ArgumentException>("x", () => _scene.Axes((1, 1), (0, 1)));
        Assert.Throws<ArgumentException>("y", () => _scene.Axes((0, 1), (0, double.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Axes((0, 1), (0, 1), width: 0));
        Assert.Throws<ArgumentException>("xLabel", () => _scene.Axes((0, 1), (0, 1), xLabel: "\u0001"));
        Assert.Throws<ArgumentException>("x", () => _axes.ZoomTo((1, 0), (0, 1)));
        Assert.Throws<ArgumentException>("Y", () => _axes.Y = (1, 0));
    }

    [Fact]
    public void Point_ThatWasReadOnThem_ThrowsOnAnotherCanvas()
    {
        // (2, 6) is in the middle of the axes, and far above the picture on the scene
        var graph = _axes.Function(x => 3 * x);
        var curve = _axes.Curve([(0, 0), (4, 12)]);
        var dot = _axes.Dot((0, 0));
        var other = _scene.Axes((0, 1), (0, 1));

        Action[] wrong =
        [
            () => _scene.Dot(graph.At(2)),
            () => _scene.Circle(curve.At(0.5), 1),
            () => _scene.Text(dot.Center, "a"),
            () => _scene.Segment((0, 0), graph.At(2)),
            () => _scene.Arrow(graph.At(2), (0, 0)),
            () => _scene.Dot((0, 0)).Center = graph.At(2),
            () => _scene.Dot((0, 0)).MoveTo(graph.At(2)),
            () => _scene.Segment((0, 0), (1, 1)).To = graph.At(2),
            () => _scene.Camera.Center = graph.At(2),
            () => _scene.Camera.ZoomTo(graph.At(2), 5),
            () => other.Dot(graph.At(2)),
            () => other.ToScene(graph.At(2)),
        ];
        Assert.All(wrong, action =>
            Assert.Contains("(2, 6) of the Axes", Mentioned(Assert.Throws<ArgumentException>(action))));

        // on the axes it is right, and so is what is worked out from it on purpose
        dot.Center = graph.At(2);
        _axes.Segment(dot.Center, curve.At(1));
        Near.Equal((1, -1), _scene.Dot(_axes.ToScene(graph.At(2))).Center);
        Assert.Equal((2, 7), _scene.Dot(graph.At(2) + (0, 1)).Center);
        Assert.Equal((2, 6), graph.At(2));
        Assert.Equal(new Point(2, 6).GetHashCode(), graph.At(2).GetHashCode());

        // the dot is still at (0, 0) for some of them
        static string Mentioned(Exception error) => error.Message.Replace("(0, 0) of", "(2, 6) of");
    }

    private T[] Pieces<T>() => [.. _scene.PictureAt(0).Pieces.OfType<T>()];

    private string[] WordsAt(double time) =>
        [.. _scene.PictureAt(time).Pieces.OfType<Silhouette>().Select(it => it.Words!)];
}
