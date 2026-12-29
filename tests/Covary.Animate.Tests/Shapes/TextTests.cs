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
        Assert.Equal((0, 4), (longer.Bounds.Bottom, longer.Bounds.Top));

        Text Held(string words) => _scene.Text((1, 2), words, anchor: Side.Left);
    }

    [Theory]
    [InlineData(Side.Left, 1, 0)]
    [InlineData(Side.Right, -1, 0)]
    [InlineData(Side.Above, 0, -1)]
    [InlineData(Side.Below, 0, 1)]
    public void Center_WhenHeldAtASide_IsTheMiddleAndEverythingElseGoesByTheSide(Side anchor, int right, int up)
    {
        // from the side to the middle, for a size of 2
        var arm = new Point(right * Fox, up);
        var text = _scene.Text((1, 2), "fox", anchor: anchor);
        Near.Equal((1, 2) + arm, text.Center);

        text.Size = 4;
        Near.Equal((1, 2) + 2 * arm, text.Center);

        // a quarter of a turn about that side, and three times as large
        text.Angle = Math.PI / 2;
        text.Scale = 3;
        Near.Equal((1, 2) + 6 * arm.Rotated(Math.PI / 2), text.Center);
        Near.Equal(text.Center, text.Bounds.Center);

        text.Size = 2;
        Near.Equal((1, 2) + 3 * arm.Rotated(Math.PI / 2), text.Center);

        text.Center = (5, 5);
        Near.Equal((5, 5), text.Center);
        Near.Equal((5, 5), text.Bounds.Center);
        Near.Equal((5, 5), text.Copy().Center);
    }

    [Fact]
    public void MoveTo_ForWordsThatAreHeldAtASide_PutsTheirMiddleThere()
    {
        var card = _scene.Rectangle((4, 1), 5, 2);
        var word = _scene.Text((-3, 0), "fox", anchor: Side.Left);
        _scene.Add(card, word);

        _scene.Play(word.MoveTo(card.Center));

        Near.Equal(card.Center, word.Bounds.Center);
        Near.Equal(((-3 + Fox) / 2 + 2, 0.5), _scene.At(0.5, () => word.Center));

        // smaller and somewhere else in one go: the middle is taken there last
        _scene.Play(word.Change(w => { w.Size = 1; w.Center = (0, 0); }));
        Near.Equal((0, 0), word.Bounds.Center);
        Assert.Equal(Fox, word.Bounds.Width, 1e-12);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Rotate_ForWordsThatAreHeldAtASide_IsAboutThatOrThePointThatIsGiven(double seconds)
    {
        var word = _scene.Text((0, 0), "fox", anchor: Side.Left);
        _scene.Add(word);
        var middle = word.Center;

        // about its middle, and then twice as large as well, about its lower right corner
        for (var quarter = 0; quarter < 2; quarter++)
            _scene.Play(word.Rotate(Math.PI / 2, about: word.Center).Over(seconds));
        Near.Equal(middle, _scene.At(seconds / 3, () => word.Center));
        Near.Equal(new Box(0, -1, 2 * Fox, 1), word.Bounds);
        _scene.Play(word.ScaleBy(2, about: (2 * Fox, -1)).Over(seconds));
        Near.Equal(new Box(-2 * Fox, -1, 2 * Fox, 3), word.Bounds);

        // it is held at its right end by now, and grows from there
        _scene.Play(word.ChangeTo("foxfox"), word.ScaleBy(0.5).Over(seconds));
        Assert.Equal(2 * Fox, word.Bounds.Right, 1e-12);
        Near.Equal((2 * Fox - word.Bounds.Width / 2, 1), word.Center);
    }

    [Fact]
    public void ChangeTo_ForWordsThatAFunctionTurns_LeavesThemWhereTheyAreHeld()
    {
        var x = _scene.Number(0);
        var word = _scene.Text((1, 1), "hi", anchor: Side.Left).Bind(t => t.Angle = x);
        _scene.Add(word);
        _scene.Play(x.To(Math.PI / 2));
        _scene.Play(word.ChangeTo("hello there"));

        // they stand upright and get longer upwards
        foreach (var time in new[] { 1, 1.3, 1.6, 2 })
        {
            var box = _scene.At(time, () => word.Bounds);
            Assert.Equal((1, 1), (Math.Round(box.Center.X, 12), Math.Round(box.Bottom, 12)));
        }

        // a bound middle is where the function says, however they turn
        var other = _scene.Text((0, 0), "hi", anchor: Side.Left).Bind(t => t.Center = (x, 0));
        _scene.Add(other);
        _scene.Play(other.Rotate(2), other.ChangeTo("hello there"), x.To(0));
        foreach (var time in new[] { 2, 2.3, 2.6, 3 })
            Assert.Equal(_scene.At(time, () => x.Value), _scene.At(time, () => other.Bounds.Center.X), 1e-12);
    }

    [Fact]
    public void MoveTo_WhileWordsHeldAtASideChange_GoesStraightToThePoint()
    {
        var word = _scene.Text((0, 0), "fox", anchor: Side.Left);
        _scene.Add(word);

        _scene.Play(word.MoveBy((1, 0)), word.Change(w => w.Size = 4));
        Assert.Equal(1, word.Bounds.Left, 1e-12);

        var (start, before) = (_scene.Time, word.Center);
        _scene.Play(
            word.ScaleBy(0.2), word.Rotate(1), word.Change(w => w.Size = 2), word.ChangeTo("fo"), word.MoveTo((3, 4)));
        Near.Equal((before + (3, 4)) / 2, _scene.At(start + 0.5, () => word.Center));
        Near.Equal((3, 4), word.Bounds.Center);

        // and from there on it is held at its side again
        var side = word.Center - Point.Polar(word.Scale * _scene.Text((0, 0), "fo").Bounds.Width / 2, 1);
        _scene.Play(word.ScaleBy(5));
        Near.Equal(side, word.Center - Point.Polar(word.Scale * _scene.Text((0, 0), "fo").Bounds.Width / 2, 1));

        // without an anchor there is nothing in the way
        var other = _scene.Text((0, 0), "fox");
        _scene.Add(other);
        _scene.Play(other.MoveTo((3, 0)), other.Change(w => w.Size = 1));
        Near.Equal((3, 0), other.Bounds.Center);
    }

    [Fact]
    public void Center_WhenHeldAtASideOnAPlaneThatIsStretched_IsWhereOneSeesTheMiddle()
    {
        var plane = _scene.Plane((-9, 9), (-9, 9));
        var word = plane.Text((1, 1), "fox", anchor: Side.Left);
        _scene.Add(plane, word);

        // the side goes with the plane, and the words are as wide as before
        _scene.Play(plane.Apply(Matrix<double>.From([[2, 0], [0, 1]])));
        Assert.Equal(2, word.Bounds.Left, 1e-12);
        Near.Equal(plane.ToScene(word.Center), word.Bounds.Center);

        _scene.Play(word.MoveTo((3, 2)));
        Near.Equal((6, 2), word.Bounds.Center);

        // about that side, which goes up from its middle at (6, 2) by half a width, and then about the middle again
        _scene.Play(word.Rotate(Math.PI / 2));
        Near.Equal((6 - Fox, 2 + Fox), word.Bounds.Center);
        _scene.Play(word.Rotate(-Math.PI / 2, about: word.Center), word.FadeTo(0.5));
        Near.Equal((6 - Fox, 2 + Fox), _scene.At(3.4, () => word.Bounds.Center));
        Near.Equal((6 - Fox, 2 + Fox), word.Bounds.Center);

        // it is still drawn where nobody can tell which point of the plane is there
        _scene.Play(plane.Apply(Matrix<double>.From([[1, 0], [0, 0]])));
        Assert.Single(_scene.PictureAt(5).Pieces.OfType<Silhouette>());
        Assert.Throws<InvalidOperationException>(() => word.Center);
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Add(word));
        Assert.Contains("Text \"fox\" at (", error.Message);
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
    public void Text_InTheFontForCode_KeepsItsColumns()
    {
        var code = _scene.Text((0, 0), "if (i) {\n    iiii\n    WWWW", anchor: Side.Left, font: Font.Code);

        Near.Equal(code["iiii"].Bounds.Center - (0, code.Size), code["WWWW"].Bounds.Center);
        Assert.Equal(code["iiii"].Bounds.Left, code["i", 1].Bounds.Left, 1e-12);
    }

    [Fact]
    public void Text_InAnotherFont_KeepsItWhenItChangesAndIsCopied()
    {
        var text = _scene.Text((0, 0), "abc", font: Font.Bold);
        var bold = _scene.Text((0, 0), "abcd", font: Font.Bold).Bounds.Width;
        _scene.Add(text);

        _scene.Play(text.ChangeTo("abcd"));

        Assert.Equal(bold, text.Bounds.Width, 1e-12);
        var copy = text.Copy();
        _scene.Play(copy.ChangeTo("abc"));
        _scene.Play(copy.ChangeTo("abcd"));
        Assert.Equal(bold, copy.Bounds.Width, 1e-12);
        Assert.True(bold > _scene.Text((0, 0), "abcd").Bounds.Width);
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Text((0, 0), "a", font: (Font)7));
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
