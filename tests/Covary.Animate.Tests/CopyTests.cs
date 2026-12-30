using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Animate.Tests.Staging;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests;

public class CopyTests
{
    private readonly Scene _scene = new();

    [Fact]
    public void Copy_OfAnyKind_LooksTheSame()
    {
        var target = _scene.Circle((-5, 3), 0.5);
        Shape[] lines =
        [
            _scene.Dot((1, 2), SceneColor.Rust, radius: 0.3),
            _scene.Segment((0, 0), (1, 3), SceneColor.Blue, lineWidth: 7, dashed: true),
            _scene.Arrow((0, 0), (1, 3), SceneColor.Blue, lineWidth: 7, dashed: true),
            _scene.Curve([(0, 0), (1, 3), (5, 2)], SceneColor.Green, lineWidth: 2, dashed: true, arrow: true),
            _scene.Text((1, 2), "two\nlines", SceneColor.Red, size: 0.8, anchor: Side.Left),
        ];
        FilledShape[] shapes =
        [
            _scene.Circle((1, 2), 0.7, SceneColor.Blue),
            _scene.Rectangle((1, 2), 3, 1, outline: SceneColor.Red),
            _scene.Polygon([(0, 0), (1, 3), (5, 2)], SceneColor.Blue, SceneColor.Red, dashed: true),
        ];
        var plane = _scene.Plane(x: (0, 3), y: (0, 1), color: SceneColor.Blue, center: (1, 1), unit: 2);
        var axes = _scene.Axes((-1, 2), (0, 3), width: 5, height: 4, xLabel: "x", xNames: ["a", "b"]);
        var hidden = _scene.Axes((-1, 2), (0, 3));
        shapes =
        [
            .. shapes,
            hidden.FillBetween(x => x, x => 5, SceneColor.Blue, from: 0),
            hidden.Bars([1], [2]).Members[0].Copy(),
        ];
        lines = [.. lines, hidden.Function(x => 1 / x, SceneColor.Blue, to: 1.5, lineWidth: 7, dashed: true)];
        foreach (var shape in shapes) shape.LineWidth = 9;
        Drawable[] movable = [.. lines, .. shapes, plane, axes];
        foreach (var it in movable)
        {
            it.Center = (0.5, 0.25);
            it.Angle = 0.4;
            it.Scale = 1.5;
            it.Opacity = 0.8;
            it.Layer = 2;
            it.Pinned = true;
        }

        _scene.Add(plane);
        _scene.Play(plane.Apply(Matrix<double>.From([[1, 1], [0, 1]])));
        Drawable[] all = [.. movable, _scene.Arrow(target, lines[0]), _scene.Rectangle(target, margin: 0.4)];
        _scene.Add(all.Except([plane]));

        foreach (var original in all)
        {
            var copy = original.Copy();

            Assert.Equal(original.GetType(), copy.GetType());
            Assert.Equal(
                (original.Center, original.Angle, original.Scale, original.Opacity, original.Layer, original.Pinned),
                (copy.Center, copy.Angle, copy.Scale, copy.Opacity, copy.Layer, copy.Pinned));

            Assert.Equal(DrawAlone(original), DrawAlone(copy));
        }

        string DrawAlone(Drawable drawable)
        {
            _scene.Wait();
            _scene.Remove(_scene.Shown.Except([drawable]));
            var picture = _scene.PictureAt(_scene.Time);
            Assert.NotEmpty(picture.Pieces);
            _scene.Add(_scene.At(_scene.Time - 0.5, () => _scene.Shown).Except([drawable]));

            return picture.ToSvg();
        }
    }

    [Fact]
    public void Copy_WhenOneOfThemMoves_LeavesTheOther()
    {
        var dot = _scene.Dot((1, 2));
        _scene.Add(dot);
        _scene.Play(dot.MoveTo((3, 2)));
        var copy = dot.Copy();
        Assert.Equal([dot, copy], _scene.Shown);
        Assert.Equal([dot], _scene.At(0.5, () => _scene.Shown));

        _scene.Play(copy.MoveBy((0, 1)));

        Assert.Equal((3, 2), dot.Center);
        Assert.Equal((3, 3), copy.Center);
    }

    [Fact]
    public void Play_WhenCopiesWaitForTheirTurn_ShowsNothingOfThemUntilThen()
    {
        // tiles that one can see through would be twice as strong with a copy on top, and one over the words hides them
        var chips = Enumerable.Range(0, 3).Select(k => Chip(k, SceneColor.Blue.WithOpacity(0.4))).ToArray();
        _scene.Add(chips);
        var before = _scene.PictureAt(0).ToSvg();
        _scene.Wait();
        _scene.Play(Animation.Staggered(1, chips.Select((chip, k) => k switch
        {
            0 => chip.Members[0].Copy().MoveBy((0, -3)),
            1 => chip.Members[0].Copy().TurnInto(_scene.Circle((0, -3), 1)),
            _ => chip.Copy().FadeOut(),
        })));

        Assert.Equal(before, _scene.PictureAt(1).ToSvg());

        // from then on there is one more in the picture each time
        double[] times = [1, 1.5, 2.5, 3.5, 4];
        Assert.Equal([6, 7, 8, 10, 8], times.Select(time => _scene.PictureAt(time).Pieces.Count));
    }

    [Fact]
    public void TurnInto_OfACopyThatOneCanSeeThrough_DoesNotJump()
    {
        var glass = _scene.Rectangle((-1, 0), 3, 3, SceneColor.Blue.WithOpacity(0.4));
        _scene.Add(glass);
        _scene.Play(glass.Copy().TurnInto(_scene.Circle((1, 0), 1, SceneColor.Red)));

        Eye.AssertLooksAlike(_scene.PictureAt(0), _scene.PictureAt(0.001), "a copy of glass");
    }

    [Fact]
    public void TurnInto_OfACopy_GoesOverWhatItPasses()
    {
        var tile = _scene.Rectangle((0, 3), 2, 1, SceneColor.Blue);
        var bar = _scene.Rectangle((0, 0), 8, 1, SceneColor.Red);
        _scene.Add(tile, bar);
        var row = _scene.Group(Enumerable.Range(0, 3).Select(k => _scene.Dot((k - 1, -3), SceneColor.Green)));
        _scene.Play(tile.Copy().TurnInto(row).With(Easing.Linear));

        // halfway all three are over the bar
        var pieces = _scene.PictureAt(0.5).Pieces;
        Assert.Equal(5, pieces.Count);
        Assert.Equal(new Box(-4, -0.5, 4, 0.5), Box.Around(pieces[1].Extent));
    }

    [Fact]
    public void Copy_UntilItIsClearOfTheOriginal_StaysUnderWhatIsOnTopOfThat()
    {
        // the word of the first chip is over the copy of its tile, and the second chip is not
        var (first, second) = (Chip(0, SceneColor.Blue), Chip(1, SceneColor.Red));
        _scene.Add(first, second);
        var copy = first.Members[0].Copy();
        _scene.Play(copy.MoveBy((4, 0)).With(Easing.Linear)); // the chips are 4 apart, and the tiles are 2 wide

        Assert.Equal([first.Members[0], copy, first.Members[1], .. second.Members], EveryoneAt(0.4));
        Assert.Equal([.. first.Members, .. second.Members, copy], EveryoneAt(0.6));

        // it was made at that place, wherever the original goes
        var scene = new Scene();
        var card = scene.Rectangle((0, 0), 2, 1);
        var word = scene.Text((0, 0), "word");
        scene.Add(card, word);
        var stays = card.Copy();
        scene.Play(card.MoveBy((5, 0)));
        Assert.Equal([card, stays, word], scene.Everyone());
        Assert.Equal(3, scene.PictureAt(1).Pieces.Count);

        IEnumerable<Drawable> EveryoneAt(double time) => _scene.At(time, _scene.Everyone);
    }

    [Fact]
    public void Copy_OfAGroup_IsOnTopOfTheWholeOriginal()
    {
        var chip = Chip(0, SceneColor.Blue);
        _scene.Add(chip);
        var copy = chip.Copy();
        _scene.Play(copy.MoveBy((0.5, 0)));

        Assert.Equal([.. chip.Members, .. copy.Members], _scene.Everyone());
        Assert.Equal(4, _scene.PictureAt(1).Pieces.Count);
    }

    [Fact]
    public void Copy_AsSoonAsEitherChanges_IsSeen()
    {
        Action<Rectangle, Rectangle>[] changes =
        [
            (original, _) => original.Fill = SceneColor.Red,
            (original, _) => original.Opacity = 0.5,
            (_, copy) => copy.Width = 3,
            (_, copy) => copy.Layer = 1,
            (_, copy) => copy.LineWidth = 9,
            (_, copy) => copy.Label("a"),
        ];
        foreach (var change in changes)
        {
            var scene = new Scene();
            var tile = scene.Rectangle((0, 0), 2, 1, SceneColor.Blue, SceneColor.Ink);
            scene.Add(tile);
            var copy = tile.Copy();
            Assert.Single(scene.PictureAt(0).Pieces);

            change(tile, copy);
            Assert.Equal(2, scene.PictureAt(0).Pieces.OfType<Area>().Count());
        }
    }

    [Fact]
    public void Copy_WhenALabelIsOnALowerLayer_KeepsTheLayersAndTheOrder()
    {
        var circle = _scene.Circle((0, 0), 1);
        var word = circle.Label("a", Side.Inside);
        _scene.Add(circle);
        word.Layer = -1;

        circle.Copy().Center = (0.5, 0);
        Assert.Equal(["text", "text", "area", "area"], Kinds());

        // back in one layer, whatever came last is on top, as with the original
        foreach (var it in _scene.Everyone()) it.Layer = 0;
        Assert.Equal(["area", "text", "area", "text"], Kinds());

        IEnumerable<string> Kinds() =>
            _scene.PictureAt(0).Pieces.Select(piece => piece is Silhouette ? "text" : "area");
    }

    [Fact]
    public void Copy_WhileItComesOrGoes_ThrowsAndBeforeOrAfterDoesNot()
    {
        var (dot, line) = (_scene.Dot((1, 2)), _scene.Segment((0, 0), (1, 0)));
        dot.Copy();
        _scene.Add(line);
        _scene.Start(dot.FadeIn());
        Assert.Throws<InvalidOperationException>(() => dot.Copy());
        _scene.Wait(0.5);
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Group(dot, line).Copy());
        Assert.Contains("The Dot at (1, 2) is coming or going at 0.5 s", error.Message);
        line.Copy();

        // it is all there, and fades out from here, while the copy stays
        _scene.Wait(0.5);
        _scene.Start(dot.FadeOut());
        var copy = dot.Copy();
        _scene.Wait(0.5);
        Assert.Throws<InvalidOperationException>(() => dot.Copy());
        _scene.Wait(0.5);

        Assert.Contains(copy, _scene.Shown);
        Assert.DoesNotContain(dot, _scene.Shown);
        dot.Copy();
    }

    [Fact]
    public void Copy_WhenItIsNotOnTheScene_IsNotEither()
    {
        var copy = _scene.Dot((1, 2)).Copy();

        Assert.Empty(_scene.Shown);
        _scene.Play(copy.FadeIn());
    }

    [Fact]
    public void Copy_OfAMember_IsInNoGroupAndLooksTheSame()
    {
        var dot = _scene.Dot((1, 0));
        var group = _scene.Group(dot, _scene.Dot((3, 0)));
        _scene.Add(group);
        group.Center = (0, 0);
        group.Scale = 2;
        group.Opacity = 0.5;
        group.Layer = 3;

        var copy = dot.Copy();

        Assert.Equal(((-2, 0), 2, 0.5, 3), (copy.Center, copy.Scale, copy.Opacity, copy.Layer));
        _scene.Play(group.MoveBy((0, 4)));
        Assert.Equal((-2, 0), copy.Center);
    }

    [Fact]
    public void Copy_OfAGroup_JoinsTheCopiesAndNotTheOriginals()
    {
        var outside = _scene.Dot((0, -3), radius: 0);
        var (a, b) = (_scene.Circle((0, 0), 1), _scene.Circle((5, 0), 1));
        var group = _scene.Group<Drawable>(_scene.Segment(a, b), a, b, _scene.Segment(a, outside));
        _scene.Add(group);
        group.Angle = Math.PI / 2;
        a.Center = (0, 0);

        var copy = group.Copy();
        Assert.IsType<Group<Drawable>>(copy);
        Near.Equal(group.Center, copy.Center);
        Assert.Equal(group.Angle, copy.Angle);
        Near.Equal((0, 0), copy.Members[1].Center);

        copy.Members[1].Center = (10, 0);
        copy.Members[2].Center = (15, 0);

        var (joint, toOutside) = ((Segment)copy.Members[0], (Segment)copy.Members[3]);
        Near.Equal((11, 0), joint.From);
        Near.Equal((14, 0), joint.To);
        Near.Equal((0, -3), toOutside.To);
        Near.Equal((0, 0), a.Center);
    }

    [Fact]
    public void Copy_OfAPlaneInAGroup_TakesWhatIsInTheGroupAlong()
    {
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        var dot = plane.Dot((1, 0));
        var group = _scene.Group(plane, dot);
        _scene.Add(group);

        var copy = group.Copy();
        _scene.Play(copy.MoveBy((0, 3)));

        var discs = _scene.PictureAt(1).Pieces.OfType<Disc>().Select(disc => disc.Center);
        Near.Equal([(1, 0), (1, 3)], [.. discs]);
        Assert.Single(_scene.Group(plane.Copy()).Members);
    }

    private Group Chip(int k, SceneColor color) =>
        _scene.Group(_scene.Rectangle((4 * k - 4, 1), 2, 1, color), _scene.Text((4 * k - 4, 1), "chip"));
}
