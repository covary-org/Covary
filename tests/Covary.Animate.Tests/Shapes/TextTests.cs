using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Shapes;

public class TextTests
{
    // fox is 2998 units wide in the font, and a line is 2478 high. So this is its width in a text of size 1
    private const double Fox = 2998 / 2478.0;

    private readonly Scene _scene = new(Theme.Night with { TextSize = 2 });

    [Fact]
    public void Text_WhenNothingIsSaid_IsInkWithItsMiddleAtThePoint()
    {
        var text = _scene.Text((1, 2), "fox");

        Assert.Equal((SceneColor.Ink, 2), (text.Color, text.Size));
        Near.Equal(new Box(1 - Fox, 1, 1 + Fox, 3), text.Bounds);
    }

    [Fact]
    public void Text_WhenHeldAtTheLeft_KeepsItsLeftEdgeHoweverLongItIs()
    {
        var (shorter, longer) = (Held("fo"), Held("fox jumps\nover"));

        Assert.Equal((1, 1), (shorter.Bounds.Left, longer.Bounds.Left));
        Assert.True(longer.Bounds.Width > 2 * shorter.Bounds.Width);
        Assert.Equal((1, 2), longer.Center);
        Assert.Equal((0, 4), (longer.Bounds.Bottom, longer.Bounds.Top));

        // it turns about that point too
        longer.Angle = Math.PI / 2;
        Assert.Equal(2, longer.Bounds.Bottom, 1e-12);

        Text Held(string words) => _scene.Text((1, 2), words, anchor: Side.Left);
    }

    [Fact]
    public void Text_WhenItsGroupGrowsAndTheCameraComesCloser_GrowsWithBoth()
    {
        var text = _scene.Text((0, 0), "fox", size: 0.5);
        var group = _scene.Group(text, _scene.Dot((0, 0)));
        _scene.Add(group);

        _scene.Play(group.ScaleBy(3), _scene.Camera.ZoomTo((0, 0), width: 8));

        Assert.Equal(1.5 * Fox, text.Bounds.Width, 1e-12);
        Assert.Equal(0.5, text.Size);
        Assert.Equal(3, PlaceAt(1).Scale, 1e-12); // 0.5 * 3 * 2
    }

    [Fact]
    public void Text_OnAPlane_KeepsItsShapeWhenThatIsStretchedAndTurnsWithIt()
    {
        var plane = _scene.Plane(unit: 2);
        var text = plane.Text((1, 1), "fox", size: 1);
        _scene.Add(plane, text);
        Near.Equal(new Box(2 - Fox / 2, 1.5, 2 + Fox / 2, 2.5), text.Bounds);

        _scene.Play(plane.Apply(Matrix<double>.From([[3, 1], [0, 1]])));
        Near.Equal((8, 2), PlaceAt(1).Center);
        Assert.Equal((0, 1), (PlaceAt(1).Angle, PlaceAt(1).Scale));

        _scene.Play(plane.Rotate(Math.PI / 2));
        Near.Equal((-2, 8), PlaceAt(2).Center);
        Assert.Equal((Math.PI / 2, 1), (PlaceAt(2).Angle, PlaceAt(2).Scale));
    }

    [Fact]
    public void Size_WhenItChanges_TakesEveryValueInBetween()
    {
        var text = _scene.Text((0, 0), "fox", size: 1);
        _scene.Add(text);

        _scene.Play(text.Change(t => t.Size = 3), text.Recolor(SceneColor.Rust));

        Assert.Equal(2 * Fox, _scene.At(0.5, () => text.Bounds.Width), 1e-12);
        Assert.Equal(SceneColor.Rust, ((Silhouette)_scene.PictureAt(1).Pieces[0]).Color);
    }

    [Fact]
    public void Text_WhenThereIsNothingToSee_IsNotDrawn()
    {
        // such as words that are typed, before the first letter
        _scene.Add(_scene.Text((0, 0), ""), _scene.Text((0, 0), " "));

        Assert.Empty(_scene.PictureAt(0).Pieces);
    }

    [Fact]
    public void Text_WhenItCannotBeWritten_Throws()
    {
        Assert.Contains(
            "'\u2207' (U+2207)", Assert.Throws<ArgumentException>(() => _scene.Text((0, 0), "\u2207f")).Message);
        Assert.Throws<ArgumentException>(() => _scene.Text((0, 0), "a", anchor: Side.Inside));
        Assert.Throws<ArgumentException>(() => _scene.Text((double.NaN, 0), "a"));
        Assert.Throws<ArgumentNullException>(() => _scene.Text((0, 0), (string)null!));
        foreach (var size in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Text((0, 0), "a", size: size));
        _scene.Text((0, 0), "a", size: 1e-6);
        _scene.Text((0, 0), "a", size: 1e6);
    }

    [Fact]
    public void Text_InAMessage_IsNamedByItsWords()
    {
        var text = _scene.Text((1, 2), "a sentence\nthat goes on and on and on");

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(text.FadeOut()));

        Assert.Contains("Text \"a sentence that goes on and on...\" at (1, 2)", error.Message);
    }

    /// <summary>Where the only text is in the picture.</summary>
    private Similarity PlaceAt(double time) => _scene.PictureAt(time).Pieces.OfType<Silhouette>().Single().Place;
}
