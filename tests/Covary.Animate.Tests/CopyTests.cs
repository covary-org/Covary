using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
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
            _scene.Arrow((0, 0), (1, 3), SceneColor.Blue, lineWidth: 7),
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
    public void Copy_WhenALabelIsOnALowerLayer_KeepsTheLayersAndTheOrder()
    {
        var circle = _scene.Circle((0, 0), 1);
        var word = circle.Label("a", Side.Inside);
        _scene.Add(circle);
        word.Layer = -1;

        circle.Copy();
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
}
