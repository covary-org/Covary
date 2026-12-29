using System.Globalization;
using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Shapes;

public class LiveTests
{
    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });
    private readonly Number _x;

    public LiveTests() => _x = _scene.Number(0);

    [Fact]
    public void Live_ForATangentThatSlidesAlongAParabola_HasTheSlope2x()
    {
        double F(double x) => x * x;
        double Slope() => 2 * _x;
        _x.Value = -1;
        _scene.Add(_scene.Live(() => _scene.Segment(
            (_x - 1, F(_x) - Slope()),
            (_x + 1, F(_x) + Slope()))));

        _scene.Play(_x.To(2).Over(3).With(Easing.Linear));

        foreach (var (time, x) in new[] { (0.0, -1.0), (0.5, -0.5), (1, 0), (2.25, 1.25), (3, 2) })
        {
            var line = LinesAt(time)[0].Points;
            Near.Equal([(x - 1, x * x - 2 * x), (x + 1, x * x + 2 * x)], line);
            Assert.Equal(2 * x, (line[1].Y - line[0].Y) / (line[1].X - line[0].X), 1e-12);
        }
    }

    [Fact]
    public void Live_WhenItsFunctionGivesAnEmptyGroup_DrawsNothingThenAndHasNoBox()
    {
        // as many dots as x says, which is none at first
        var dots = _scene.Live(() => _scene.Group(Enumerable.Range(1, (int)_x).Select(k => _scene.Dot((k, 0)))));
        _scene.Play(dots.FadeIn());
        Assert.Contains("is empty at 1 s", Assert.Throws<InvalidOperationException>(() => dots.Bounds).Message);
        Assert.Throws<InvalidOperationException>(() => _scene.Arrow(dots, _scene.Dot((9, 9))));

        _x.Value = 3;
        _scene.Add(_scene.Segment(dots, _scene.Dot((2, 4))));
        _scene.Play(dots.MoveBy((1, 0)));

        Assert.Empty(_scene.PictureAt(0.5).Pieces);
        Assert.Equal(3 + 1, _scene.PictureAt(1.5).Pieces.Count);

        // the line would have to go somewhere when they are gone again
        _x.Value = 0;
        _scene.Wait();
        Assert.Contains(
            "is empty at 3 s", Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(3)).Message);
    }

    [Fact]
    public void Text_FromAFunctionAndHeldAtTheLeft_StaysThereHoweverItHasMovedTurnedAndGrown()
    {
        // as many letters as x says, each 0.5 wide in this size
        const double Wide = 576 / 2478.0;
        _x.Value = 2;
        var text = _scene.Text((3, 2), () => new string('0', (int)_x), size: 1, anchor: Side.Left);
        _scene.Add(text);
        var width = text.Bounds.Width / 2;
        Assert.True(width > Wide);

        // about the middle, so its left side goes to the bottom, 2 digits below that
        var middle = new Point(3 + width, 2);
        Near.Equal(middle, text.Center);
        _scene.Play(text.Rotate(Math.PI / 2), text.ScaleBy(2));
        Near.Equal(middle, text.Center);
        Near.Equal(new Box(2 + width, 2 - 2 * width, 4 + width, 2 + 2 * width), text.Bounds);

        // three more grow upwards, twice as large
        _x.Value = 5;
        Near.Equal(new Box(2 + width, 2 - 2 * width, 4 + width, 2 + 8 * width), text.Bounds);
        Near.Equal(middle + (0, 3 * width), text.Center);

        // it turns about where its middle is by now, also while it is on its way
        _scene.Play(text.Rotate(Math.PI / 2), text.MoveBy((1, 0)));
        Near.Equal(middle + (0.5, 3 * width), _scene.At(1.5, () => text.Center));
        Near.Equal(middle + (1, 3 * width), text.Center);
        _x.Value = 0;
        Near.Equal(middle + (1 + 5 * width, 3 * width), text.Center);

        _scene.Play(text.MoveTo((1, 1)));
        Near.Equal((1, 1), text.Center);
        Near.Equal((1, 1), text.Copy().Center);
        text.NextTo(_scene.Rectangle((0, 0), 1, 1), Side.Below, gap: 0);
        Near.Equal((0, -1.5), text.Center);
    }

    [Fact]
    public void MoveTo_WhenTheWordsGetLongerMeanwhile_ThrowsAndMoveByDoesNot()
    {
        _x.Value = 9;
        var text = _scene.Text((0, 0), () => $"{_x:F0}", size: 1, anchor: Side.Left);
        _scene.Add(text);

        // both are one digit, and those are all as wide
        _scene.Play(text.MoveTo((2, 0)), _x.To(8));
        Near.Equal((2, 0), text.Center);
        _scene.Play(text.MoveBy((1, 0)), _x.To(10));
        Near.Equal((3, 0), (text.Bounds.Left + text.Bounds.Width / 4, 0));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(text.MoveTo((5, 0)), _x.To(100)));
        Assert.Contains("its function moves it by (0.", error.Message);
        Assert.Contains("MoveBy goes along with that", error.Message);
    }

    [Fact]
    public void Text_FromAFunction_CountsAsTheNumberDoes()
    {
        var text = _scene.Text((3, 2), () => Write(_x), SceneColor.Rust, size: 0.5, anchor: Side.Left);
        _scene.Add(text);
        _scene.Play(_x.To(10).With(Easing.Linear));

        Assert.Equal(["0.0", "2.5", "9.9", "10.0"], new[] { 0, 0.25, 0.99, 1 }.Select(WordsAt));
        var picture = (Silhouette)_scene.PictureAt(1).Pieces[0];
        Assert.Equal((SceneColor.Rust, 0.5), (picture.Color, picture.Place.Scale));
        Assert.Equal(3, text.Bounds.Left, 1e-12);
        Near.Equal(text.Bounds.Center, text.Center);

        string? WordsAt(double time) => ((Silhouette)_scene.PictureAt(time).Pieces[0]).Words;
    }

    [Fact]
    public void Live_OnAPlane_GoesThroughAMatrixWithIt()
    {
        var plane = _scene.Plane(unit: 0.5);
        var dot = _scene.Live(() => plane.Dot((_x, 1)));
        var words = plane.Text((0, 1), () => Write(_x));
        _scene.Add(plane, dot, words);

        _scene.Play(plane.Apply(Matrix<double>.From([[2, 1], [0.5, 1.5]])), _x.To(1));

        // (1, 1) goes to (3, 2), and a unit of the plane is half of one of the scene
        Near.Equal((1, 1), dot.Center);
        Near.Equal((1.5, 1), dot.Bounds.Center);
        Near.Equal((0.5, 0.75), words.Bounds.Center);

        // halfway there, with x at 0.5: the mean of (0.5, 1) and (2, 1.75)
        Near.Equal((0.625, 0.6875), _scene.At(0.5, () => dot.Bounds.Center));

        // it goes with the plane it is drawn on
        Assert.Equal([plane], _scene.Shown);
        plane.Opacity = 0.5;
        Assert.Equal(0.5, _scene.PictureAt(1).Pieces[^1].Opacity);
        _scene.Play(plane.FadeOut());
        Assert.Empty(_scene.PictureAt(2).Pieces);
    }

    [Fact]
    public void Live_WhenItIsMovedTurnedAndGrown_DoesSoOnTopOfTheFunction()
    {
        var live = _scene.Live(() => _scene.Segment((_x, 0), (_x + 2, 0)));
        _scene.Add(live);
        Assert.Equal((1, 0), live.Center);

        _scene.Play(live.MoveBy((0, 3)), _x.To(4));
        Near.Equal((5, 3), live.Center);
        Near.Equal((3, 1.5), _scene.At(0.5, () => live.Center));

        _scene.Play(live.Rotate(Math.PI / 2), live.ScaleBy(2), live.FadeTo(0.5));
        Near.Equal([(5, 1), (5, 5)], LinesAt(2)[0].Points);
        Assert.Equal(0.5, LinesAt(2)[0].Opacity);
        _x.Value = 0;
        Near.Equal([(1, 1), (1, 5)], LinesAt(2)[0].Points);

        // a group takes it along
        var group = _scene.Group(live, _scene.Dot((3, 3)));
        _scene.Play(group.MoveBy((-1, -1)), _x.To(1));
        Near.Equal([(1, 0), (1, 4)], LinesAt(3)[0].Points);
    }

    [Fact]
    public void MoveTo_WhenTheFunctionStandsStill_GoesThere()
    {
        var words = _scene.Text((1, 1), () => Write(_x));
        _scene.Add(words);

        _scene.Play(words.MoveTo((3, 2)), _x.To(5));
        Near.Equal((3, 2), words.Center);
        Near.Equal((2, 1.5), _scene.At(0.5, () => words.Center));

        words.Center = (0, 0);
        _scene.Play(words.Rotate(Math.PI, about: (1, 0)));
        Near.Equal((2, 0), words.Center);
        _scene.Play(words.ScaleBy(3, about: (1, 0)));
        Near.Equal((4, 0), words.Center);
        _scene.PictureAt(3);
    }

    [Theory]
    [InlineData("MoveTo")]
    [InlineData("Rotate")]
    [InlineData("ScaleBy")]
    public void MoveTo_WhenTheFunctionMovesItMeanwhile_Throws(string how)
    {
        var dot = _scene.Live(() => _scene.Dot((_x, 0)));
        _scene.Add(dot);
        var move = how switch
        {
            "MoveTo" => dot.MoveTo((3, 2)),
            "Rotate" => dot.Rotate(1, about: (3, 2)),
            _ => dot.ScaleBy(2, about: (3, 2)),
        };

        // it could still stand still for all anybody knows
        _scene.Start(move.Over(2));

        _scene.Play(_x.To(1));
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Wait());
        Assert.Contains("Live that first gave the Dot at (0, 0) goes to a fixed place from 0 s to 2 s", error.Message);
        Assert.Contains("but its function moves it by (1, 0) meanwhile", error.Message);
        Assert.Contains("MoveBy", error.Message);
    }

    [Fact]
    public void MoveTo_WhenTheFilmEndsLaterThanTheScript_IsCheckedBeforeThePicture()
    {
        var dot = _scene.Live(() => _scene.Dot((_x, 0)));
        _scene.Add(dot);
        _scene.Start(dot.MoveTo((3, 2)));
        _scene.PictureAt(1);

        _scene.Start(_x.To(1).Over(2));

        Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0));
    }

    [Theory]
    [InlineData("Draw")]
    [InlineData("FadeIn")]
    [InlineData("Grow")]
    public void Live_ComesAndGoesLikeAnythingElse(string how)
    {
        var live = _scene.Live(() => _scene.Arrow((1, 0), (_x + 5, 0)));
        _scene.Play(how switch { "Draw" => live.Draw(), "FadeIn" => live.FadeIn(), _ => live.Grow() });
        Assert.Equal([live], _scene.Shown);

        // an arrow grows from its tail, and is drawn from there
        Assert.Equal(
            how == "FadeIn" ? (0.5, 1, 5) : (1, 1, 3),
            (LinesAt(0.5)[0].Opacity, LinesAt(0.5)[0].Points[0].X, LinesAt(0.5)[0].Points[^1].X));

        _scene.Play(how == "Draw" ? live.Erase() : live.FadeOut());
        Assert.Empty(_scene.Shown);
        Assert.Empty(LinesAt(2));
    }

    [Fact]
    public void Live_WithAGroupThatHasLabels_DrawsAllOfIt()
    {
        var live = _scene.Live(() =>
        {
            var (a, b) = (_scene.Dot((_x, 0), radius: 0.5), _scene.Dot((_x + 4, 0), radius: 0.5));
            a.Label("a", Side.Below);

            return _scene.Group<Drawable>(a, b, _scene.Segment(a, b), _scene.Text((9, 9), () => Write(_x)));
        });
        _scene.Add(live);
        _scene.Play(_x.To(2));
        _scene.Play(live.MoveBy((0, 1)));

        var pieces = _scene.PictureAt(2).Pieces;
        Assert.Equal([typeof(Disc), typeof(Disc), typeof(Line), typeof(Silhouette), typeof(Silhouette)],
            pieces.Select(piece => piece.GetType()));
        Near.Equal((6, 1), ((Disc)pieces[1]).Center);
        Near.Equal([(2.5, 1), (5.5, 1)], ((Line)pieces[2]).Points);
        Assert.Equal("2.0", ((Silhouette)pieces[3]).Words);
        Assert.Equal("a", ((Silhouette)pieces[4]).Words);
        Near.Equal((2, 1 - 0.5 - 0.2 - 0.5), ((Silhouette)pieces[4]).Place.Center);

        // and nothing of that is on the scene
        Assert.Equal([live], _scene.Everyone());
    }

    [Fact]
    public void Label_OfALive_IsWhereThatOfTheThingItShowsWouldBe()
    {
        var arrow = _scene.Live(() => _scene.Arrow((_x, 3), SceneColor.Green));
        var label = arrow.Label("v");
        _scene.Add(arrow);
        Assert.Equal(SceneColor.Green, label.Color);

        // beyond the tip, with a gap of 0.2 and half of a line
        Near.Equal((0, 3 + 0.2 + 0.5), label.Center);
        _scene.Play(arrow.MoveBy((1, 1)));
        Near.Equal((1, 4 + 0.2 + 0.5), label.Center);

        var live = _scene.Live(() => _scene.Curve([(0, 0), (_x + 2, 5)])).Label("c");
        Assert.Equal(5, live.Center.Y, 1e-12);
    }

    [Theory]
    [InlineData("matrix")]
    [InlineData("flat")]
    [InlineData("bent")]
    public void Label_FromAFunction_StaysWithItsOwnerAndCounts(string plane)
    {
        var grid = _scene.Plane(x: (-3, 3), y: (-3, 3));
        var dot = _scene.Live(() =>
        {
            var given = grid.Dot((_x, 1), radius: 0.5);
            given.Label("P", Side.Left);

            return given;
        });
        Live label = dot.Label(() => Write(_x), Side.Above, SceneColor.Blue, size: 1);
        _scene.Add(grid, dot);
        Assert.Equal([grid, dot, label], _scene.Everyone());

        _scene.Play(_x.To(2), plane switch
        {
            "matrix" => grid.Apply(Matrix<double>.From([[2, 0], [0, 1]])),
            "flat" => grid.Apply(Matrix<double>.From([[2, 0], [0, 0]])),
            _ => grid.Apply((x, y) => (2 * x, y * y - 1)),
        });

        // above a dot at (4, 1) or (4, 0) with a radius of 0.5
        var height = plane == "matrix" ? 1 : 0;
        Near.Equal((4, height + 0.5 + 0.2 + 0.5), label.Bounds.Center);
        var words = _scene.PictureAt(1).Pieces.OfType<Silhouette>().Select(piece => piece.Words);
        Assert.Equal(["P", "2.0"], words);
    }

    [Fact]
    public void NextTo_ForALiveAndBesideOne_FollowsBoth()
    {
        var box = _scene.Live(() => _scene.Rectangle((_x, 7), 2 + _x, 2));
        var dot = _scene.Dot((0, 0), radius: 0.5);
        var next = _scene.Dot((0, 0), radius: 0.5).NextTo(box, Side.Right, gap: 0);
        box.NextTo(dot, Side.Right, gap: 0);
        var arrow = _scene.Segment(dot, next);
        _scene.Add(box, dot, next, arrow);
        Near.Equal(new Box(0.5, -1, 2.5, 1), box.Bounds);

        _scene.Play(_x.To(4), box.MoveBy((0, 3)));

        // it is where that puts it, and as large as the function says
        Near.Equal(new Box(0.5, 2, 6.5, 4), box.Bounds);
        Near.Equal((3.5, 3), box.Center);
        Near.Equal((7, 3), next.Center);
        Near.Equal((3.5, 1.5), arrow.Center);
    }

    [Fact]
    public void Copy_OfALive_AsksTheSameFunctionInTheSamePlace()
    {
        var live = _scene.Live(() => _scene.Dot((_x, 0)));
        _scene.Add(live);
        _scene.Play(live.MoveBy((0, 2)), _x.To(1));
        var copy = live.Copy();
        Near.Equal((1, 2), copy.Center);

        _scene.Play(copy.MoveBy((0, 1)), _x.To(3));
        Near.Equal((3, 2), live.Center);
        Near.Equal((3, 3), copy.Center);

        // with its plane it cannot, as the function knows only that one
        var plane = _scene.Plane(x: (0, 1), y: (0, 1));
        var group = _scene.Group(plane, plane.Text((0, 0), () => "a"));
        Assert.Contains(
            "on drawing on the old one", Assert.Throws<InvalidOperationException>(() => group.Copy()).Message);
    }

    [Fact]
    public void Live_WithCopiesOfThings_DrawsThemAsTheyAre()
    {
        var top = _scene.Dot((0, 0), SceneColor.Red);
        top.Layer = 1;
        top.Opacity = 0.5;
        var live = _scene.Live(() => _scene.Group(top.Copy(), _scene.Dot((_x, 0), SceneColor.Blue)));
        live.Opacity = 0.5;
        _scene.Add(live);

        var discs = _scene.PictureAt(0).Pieces.Cast<Disc>().Select(disc => (disc.Color, disc.Opacity));
        Assert.Equal([(SceneColor.Blue, 0.5), (SceneColor.Red, 0.25)], discs);
    }

    [Fact]
    public void Live_InALive_IsAskedToo()
    {
        var outer = _scene.Live(() => _scene.Live(() => _scene.Dot((_x, 0))));
        _scene.Add(outer);
        _scene.Play(_x.To(2), outer.MoveBy((0, 1)));

        Near.Equal((2, 1), outer.Center);
        Near.Equal((2, 1), ((Disc)_scene.PictureAt(1).Pieces.Single()).Center);
    }

    [Fact]
    public void Live_WhenItSetsWhatItHasMade_DrawsItLikeThat()
    {
        var live = _scene.Live(() =>
        {
            var square = _scene.Rectangle((_x, 0), 2, 2);
            square.LineWidth = 12;
            square.Opacity = 0.5;
            square.Angle = Math.PI / 4 * _scene.Time;

            return square;
        });
        _scene.Add(live);
        _scene.Play(_x.To(3), live.MoveBy((0, 1)));

        // a square on its corner after 1 s
        var area = (Area)Assert.Single(_scene.PictureAt(1).Pieces);
        var r = Math.Sqrt(2);
        Near.Equal([(3, 1 - r), (3 + r, 1), (3, 1 + r), (3 - r, 1)], area.Corners);
        Assert.Equal((12, 0.5), (area.Outline!.Value.Width, area.Opacity));
        Assert.Equal(1, live.Opacity); // its own is another one
    }

    [Fact]
    public void Live_WhenItPutsThingsOnALayer_DrawsThemThereAmongAllOthers()
    {
        var between = _scene.Circle((0, 0), 1);
        var live = _scene.Live(() =>
        {
            var (above, below) = (_scene.Dot((1, 0)), _scene.Dot((2, 0)));
            (above.Layer, below.Layer) = (2, 0);

            return _scene.Group(above, below);
        });
        _scene.Add(live, between);
        between.Layer = 1;
        Assert.Equal([(2, 0), (0, 0), (1, 0)], Middles());

        // and that of the Live is added
        live.Layer = 1;
        Assert.Equal([(2, 0), (0, 0), (1, 0)], Middles());
        live.Layer = 2;
        Assert.Equal([(0, 0), (2, 0), (1, 0)], Middles());

        IEnumerable<Point> Middles() => _scene.PictureAt(0).Pieces.Select(piece => Box.Around(piece.Extent).Center);
    }

    [Fact]
    public void Live_WhenItMovesSomethingAfterReadingAPlace_ForgetsTheOldOne()
    {
        _scene.Add(_scene.Live(() =>
        {
            var (dot, end) = (_scene.Dot((0, 0), radius: 0), _scene.Dot((4, 0), radius: 0));
            var line = _scene.Segment(dot, end);
            Assert.Equal((2, 0), line.Center);
            dot.Center = (0, 2);
            Assert.Equal((2, 1), line.Center);

            return _scene.Group<Drawable>(dot, end, line);
        }));

        Near.Equal([(0, 2), (4, 0)], LinesAt(0)[0].Points);
    }

    [Fact]
    public void Live_ForOnePicture_AsksItsFunctionOnce()
    {
        var count = 0;
        var live = _scene.Live(() => { count++; return _scene.Dot((_x, 0)); });
        live.Label("P");
        _scene.Add(live, _scene.Segment(live, _scene.Dot((3, 3))));
        _ = _scene.PictureAt(0);

        count = 0;
        _ = _scene.PictureAt(0);

        // for the check, and for the dot, its label and the line to it together
        Assert.InRange(count, 1, 2);
    }

    [Fact]
    public void Live_WhenTheFunctionGivesWhatItCannot_SaysWhy()
    {
        var outside = _scene.Dot((1, 2));
        var plane = _scene.Plane();
        Drawable? kept = null;

        AssertRefused("gives null", () => null!);
        AssertRefused("gives the Dot at (1, 2), which it did not make", () => outside);
        AssertRefused("which it did not make", () => new Scene().Dot((0, 0)));
        AssertRefused("gives a label", () => _scene.Dot((0, 0)).Label("a"));
        AssertRefused("on a plane that it makes as well", () => _scene.Plane().Dot((0, 0)));
        AssertRefused("is in the Group at (1, 0). Give the group", () =>
        {
            var (a, b) = (_scene.Dot((0, 0)), _scene.Dot((2, 0)));
            _scene.Group(a, b);

            return a;
        });
        Assert.Contains(
            "no words",
            Assert.Throws<InvalidOperationException>(() => _scene.Text((0, 0), () => null!)).Message);
        Assert.Throws<ArgumentNullException>(() => _scene.Live(null!));
        Assert.Throws<ArgumentNullException>(() => _scene.Text((0, 0), (Func<string>)null!));
        Assert.Throws<ArgumentNullException>(() => outside.Label((Func<string>)null!));

        // these start well, and are found when they are asked again
        AssertRefused("gives the Dot at (0, 0), which it did not make", () => kept ??= _scene.Dot((0, 0)));
        var wanders = _scene.Live(() => _x < 1 ? _scene.Dot((0, 0)) : plane.Dot((3, 0)));
        _x.Value = 1;
        var error = Assert.Throws<InvalidOperationException>(() => wanders.Center);
        Assert.Contains("Live that first gave the Dot at (0, 0) gives the Dot at (3, 0) at 0 s, which", error.Message);

        void AssertRefused(string message, Func<Drawable> draw) => Assert.Contains(
            message, Assert.Throws<InvalidOperationException>(() => _scene.Live(draw)).Message);
    }

    [Fact]
    public void MoveBy_WhenItShowsSomethingThatFollowsOthers_Throws()
    {
        var (a, b) = (_scene.Dot((0, 0), radius: 0), _scene.Dot((4, 0), radius: 0));
        var line = _scene.Live(() => _scene.Segment(a, b));
        _scene.Add(line);
        Near.Equal((2, 0), line.Center);

        // with one end of its own it can, and the other end stays
        var both = _scene.Live(() =>
        {
            var own = _scene.Dot((0, 2), radius: 0);

            return _scene.Group<Drawable>(own, _scene.Segment(own, b));
        });
        _scene.Add(both);
        _scene.Play(both.MoveBy((0, 1)));
        Near.Equal([(0, 3), (4, 0)], LinesAt(1)[^1].Points);

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(line.MoveBy((0, 1))));
        Assert.Contains("because the Segment between the Dot at (0, 0) and the Dot at (4, 0) follows", error.Message);
    }

    [Fact]
    public void Live_WhenItNeedsItself_SaysWhichWay()
    {
        // directly, which takes a variable that is filled later
        Live? self = null;
        self = _scene.Live(() => _scene.Dot(self is null ? (0, 0) : self.Center + (1, 0)));
        AssertNeedsItself("The Live that first gave the Dot at (0, 0) needs its own answer. Work", self);

        // at an earlier time each time, which would go on and on
        Live? past = null;
        past = _scene.Live(() => _scene.Dot(
            past is null || _scene.Time < 0.001 ? (0, 5) : _scene.At(_scene.Time - 0.001, () => past.Center)));
        _scene.Add(past);
        Assert.Contains(
            "needs its own answer", Assert.Throws<InvalidOperationException>(() => _scene.Wait(100)).Message);
    }

    [Fact]
    public void Live_WhenItNeedsItselfThroughOthers_SaysWhichWay()
    {
        // through another function
        Live? b = null;
        var a = _scene.Live(() => _scene.Dot(b is null ? (1, 1) : b.Center));
        b = _scene.Live(() => _scene.Dot(a.Center + (1, 0)));
        AssertNeedsItself(
            "Dot at (1, 1) needs its own answer, by way of the Live that first gave the Dot at (2, 1). Work", a);

        // through something that stands beside it
        var box = _scene.Rectangle((0, 0), 1, 1);
        var beside = _scene.Live(() => _scene.Dot(box.Center + (7, 0)));
        box.NextTo(beside, Side.Right);
        AssertNeedsItself("Dot at (7, 0) needs its own answer", beside);
        AssertNeedsItself("Dot at (7, 0) needs its own answer", box);

        // through the group it is in, which stands beside something. The order in which they are asked does not matter
        var dot = _scene.Dot((0, 0));
        var member = _scene.Live(() => _scene.Dot(dot.Center + (0, 9)));
        var group = _scene.Group<Drawable>(dot, member);
        Near.Equal((0, 9), member.Center);
        group.NextTo(_scene.Dot((5, 5)), Side.Right);
        AssertNeedsItself("Dot at (0, 9) needs its own answer", member);
        AssertNeedsItself("Dot at (0, 9) needs its own answer", dot);
        AssertNeedsItself("Dot at (0, 9) needs its own answer", group);
    }

    private static void AssertNeedsItself(string message, Drawable drawable)
    {
        Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => drawable.Center).Message);
        Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => drawable.Bounds).Message);
    }

    private static string Write(Number number) => number.ToString("F1", CultureInfo.InvariantCulture);

    private Line[] LinesAt(double time) => [.. _scene.PictureAt(time).Pieces.OfType<Line>()];
}
