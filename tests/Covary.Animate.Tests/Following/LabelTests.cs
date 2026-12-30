using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;
using Covary.Plots;

namespace Covary.Animate.Tests.Following;

public class LabelTests
{
    // fox is 2998 units wide in the font, and a line is 2478 high. So this is its width in a text of size 1
    private const double Fox = 2998 / 2478.0;
    private const double Gap = 0.2;

    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });
    private readonly Rectangle _box;

    public LabelTests() => _box = _scene.Rectangle((1, 2), width: 4, height: 2, SceneColor.Apricot, SceneColor.Rust);

    [Theory]
    [InlineData(null, 0, 1 + Gap + 0.5)]
    [InlineData(Side.Above, 0, 1 + Gap + 0.5)]
    [InlineData(Side.Below, 0, -1 - Gap - 0.5)]
    [InlineData(Side.Left, -2 - Gap - Fox / 2, 0)]
    [InlineData(Side.Right, 2 + Gap + Fox / 2, 0)]
    [InlineData(Side.Inside, 0, 0)]
    public void Label_OnEachSide_IsThatFarFromTheMiddle(Side? side, double x, double y)
    {
        var label = _box.Label("fox", side);

        Near.Equal((1 + x, 2 + y), label.Center);
        Assert.Equal(side == Side.Inside ? SceneColor.Background : SceneColor.Rust, label.Color);
        Assert.Equal((SceneColor.Blue, 0.3), Look(_box.Label("fox", side, SceneColor.Blue, 0.3)));

        static (SceneColor, double) Look(Text text) => (text.Color, text.Size);
    }

    [Theory]
    [InlineData("#ffffff", "#000000", "#ffffff")] // on black, white
    [InlineData("#ffffff", "#767676", "#000000")] // 4.54 against white and 4.62 against black, by WCAG
    [InlineData("#ffffff", "#757575", "#ffffff")] // 4.61 against white and 4.56 against black
    public void Label_InsideAFill_IsInWhicheverStandsOutMore(string background, string fill, string expected)
    {
        var theme = new Theme { Background = PlotColor.FromHex(background), Ink = PlotColor.FromHex("#000000") };
        var scene = new Scene(theme);
        var label = scene.Circle((0, 0), 1, SceneColor.FromHex(fill)).Label("a", Side.Inside);

        Assert.Equal(expected, label.Color.In(scene.Theme).Color.ToString());
    }

    [Theory]
    [InlineData("#949494", "#949494")] // 3.03 against white, by WCAG
    [InlineData("#959595", "#000000")] // 2.99
    [InlineData("#ffffff", "#000000")] // the background itself, as for the gaps between the keys of a piano
    public void Label_BesideAShape_HasItsColourIfThatCanBeRead(string outline, string expected)
    {
        var (white, black) = (PlotColor.FromHex("#ffffff"), PlotColor.FromHex("#000000"));
        var scene = new Scene(new Theme { Background = white, Ink = black });
        var circle = scene.Circle((0, 0), 1, SceneColor.Blue, outline: SceneColor.FromHex(outline));

        Assert.Equal(expected, circle.Label("a").Color.In(scene.Theme).Color.ToString());
        Assert.Equal(expected, circle.Label(() => "a").Given.ColorOfLabel.In(scene.Theme).Color.ToString());
        Assert.Equal(SceneColor.Faint, circle.Label("a", color: SceneColor.Faint).Color);
    }

    [Fact]
    public void Label_BesideAShapeThatOneSeesThrough_IsReadable()
    {
        // Blue is easy to read in full, and Faint is not even then
        var (blue, faint) = (SceneColor.Blue.WithOpacity(0.2), SceneColor.Faint.WithOpacity(0.2));

        Assert.Equal(SceneColor.Blue, _scene.Circle((0, 0), 1, blue).Label("a").Color);
        Assert.Equal(SceneColor.Ink, _scene.Circle((0, 0), 1, faint).Label("a").Color);
        Assert.Equal(SceneColor.Red, _scene.Circle((0, 0), 1, blue, SceneColor.Red).Label("a").Color);
    }

    [Fact]
    public void Label_Inside_GoesByWhatOneSeesThere()
    {
        Assert.Equal(SceneColor.Background, _scene.Dot((0, 0), SceneColor.Blue, 1).Label("a", Side.Inside).Color);
        Assert.Equal(SceneColor.Background, _box.Label(() => "a", Side.Inside).Given.ColorOfLabel);

        // a Live is filled with whatever its function gives
        var live = _scene.Live(() => _scene.Dot((0, 0), SceneColor.Blue, 1));
        Assert.Equal(SceneColor.Background, live.Label("a", Side.Inside).Color);

        // these are far larger than the spot and the box, and the rest of them is on the background
        Assert.Equal(SceneColor.Ink, _scene.Dot((0, 0), SceneColor.Blue).Label("a", Side.Inside).Color);
        Assert.Equal(SceneColor.Ink, _box.Label("four words and more", Side.Inside).Color);
        Assert.Equal(SceneColor.Ink, _box.Label(() => "four words and more", Side.Inside).Given.ColorOfLabel);

        // a label grows with its owner, so one that is too wide is so at any scale. The a is 0.6 wide and the spot 0.4
        var spot = _scene.Dot((0, 0), SceneColor.Blue, 0.2);
        spot.Scale = 2;
        Assert.Equal(SceneColor.Ink, spot.Label("a", Side.Inside).Color);

        // an outline has nothing in it, and a faint fill is nearly the background
        Assert.Equal(SceneColor.Ink, _scene.Circle((0, 0), 1).Label("a", Side.Inside).Color);
        Assert.Equal(
            SceneColor.Ink, _scene.Circle((0, 0), 1, SceneColor.Blue.WithOpacity(0.2)).Label("a", Side.Inside).Color);
        Assert.Equal(SceneColor.Red, _box.Label("a", Side.Inside, SceneColor.Red).Color);
    }

    [Fact]
    public void Label_OfWhatOneCanSeeThrough_IsInItsColorInFull()
    {
        var axes = _scene.Axes((-1, 1), (0, 1));

        Assert.Equal(SceneColor.Blue, axes.FillUnder(x => x * x).Label("area").Color); // at an opacity of 0.35
        Assert.Equal(SceneColor.Red, axes.Function(x => x, SceneColor.Red.WithOpacity(0.5)).Label("line").Color);

        var faint = SceneColor.Red.WithOpacity(0.5);
        Assert.Equal(faint, axes.Dot((0, 0)).Label("a", color: faint).Color); // as the script says
    }

    [Fact]
    public void Label_OfWhatIsThere_CanComeInByItselfIfItIsToldToAtOnce()
    {
        _scene.Add(_box);
        _scene.Wait();
        var (one, other) = (_box.Label("fox"), _box.Label("dog", Side.Below));

        _scene.Play(Animation.Staggered(1, one.FadeIn(), other.FadeIn()));

        Assert.Empty(_scene.PictureAt(1).Pieces.OfType<Silhouette>());
        Assert.Equal([0.5], _scene.PictureAt(1.5).Pieces.OfType<Silhouette>().Select(piece => piece.Opacity));
        Assert.Equal([1, 0.5], _scene.PictureAt(2.5).Pieces.OfType<Silhouette>().Select(piece => piece.Opacity));
        _scene.Play(_box.FadeOut());
        Assert.Empty(_scene.PictureAt(4).Pieces);
    }

    [Fact]
    public void Label_ThatHasBeenSeen_CannotComeInAgain()
    {
        _scene.Add(_box);
        var label = _box.Label("fox");
        _scene.Wait(0.1);

        Assert.Throws<InvalidOperationException>(() => _scene.Play(label.FadeIn()));

        // and Add has nothing to add
        Assert.Throws<InvalidOperationException>(() => _scene.Add(_box.Label("dog")));
    }

    [Fact]
    public void Label_OfAnArrow_IsBeyondItsTipWithoutTouchingIt()
    {
        var arrow = _scene.Arrow((3, 0), SceneColor.Green);
        var label = arrow.Label("fox");
        Assert.Equal(SceneColor.Green, label.Color);
        Near.Equal((3 + Gap + Fox / 2, 0), label.Center);

        arrow.To = (0, -3);
        Near.Equal((0, -3 - Gap - 0.5), label.Center);

        // at 45 degrees a corner of the box is straight behind its middle, or closer
        arrow.To = (1, 1);
        Near.Equal((1, 1) + (Gap + (Fox + 1) / 2 / Math.Sqrt(2)) * Point.Polar(1, Math.PI / 4), label.Center);

        // with no length it points nowhere, so the label is above
        arrow.To = (0, 0);
        Near.Equal((0, Gap + 0.5), label.Center);
    }

    [Fact]
    public void Label_OfACurve_IsAtTheEndThatIsFurtherRight()
    {
        var curve = _scene.Curve([(2, 1), (0, 5), (-1, 0)]);
        var label = curve.Label("fox");
        Near.Equal((2 + Gap + Fox / 2, 1), label.Center);

        curve.Angle = Math.PI;

        // half a turn about (0.5, 2.5) takes (-1, 0) to (2, 5)
        Near.Equal((2 + Gap + Fox / 2, 5), label.Center);
    }

    [Fact]
    public void Label_WhenItsOwnerMovesTurnsAndGrows_StaysUprightAndGrowsAlong()
    {
        var label = _box.Label("fox", Side.Right);
        var group = _scene.Group(_box);
        _scene.Add(group);

        _scene.Play(_box.MoveBy((1, 0)), _box.Rotate(Math.PI / 2), group.ScaleBy(2));

        // the box is 4 wide and 8 high around (3, 2), and the gap and the word are twice as large
        Near.Equal((3, 2), _box.Center);
        Near.Equal((5 + 2 * Gap + Fox, 2), label.Center);
        Assert.Equal((0, 2), (label.Angle, label.Scale));
        Near.Equal(new Box(5 + 2 * Gap, 1, 5 + 2 * Gap + 2 * Fox, 3), label.Bounds);

        // it can be moved out of the way, by as much as that says
        _scene.Play(label.MoveBy((0, 1)));
        Near.Equal((5 + 2 * Gap + Fox, 3), label.Center);
    }

    [Fact]
    public void Label_OnAPlaneThatIsStretchedAndPressedFlat_StaysReadable()
    {
        var plane = _scene.Plane(x: (-3, 3), y: (-3, 3), unit: 2);
        var dot = plane.Dot((1, 1), radius: 0.5);
        var label = dot.Label("fox", Side.Below);
        _scene.Add(plane, dot);
        Near.Equal(new Box(2 - Fox / 2, 0.3, 2 + Fox / 2, 1.3), label.Bounds);

        // (1, 1) goes to (3, 0), which is (6, 0) on the scene
        _scene.Play(plane.Apply(Matrix<double>.From([[2, 1], [0, 0]])));
        Near.Equal(new Box(6 - Fox / 2, -1.7, 6 + Fox / 2, -0.7), label.Bounds);

        // 1/z takes 2 to 0.5, and the middle of the limits, which is 2, is at (0, 0) of the scene
        var bent = _scene.Plane(x: (1, 3), y: (-1, 1));
        var word = bent.Dot((2, 0)).Label("fox", Side.Inside);
        _scene.Add(bent);
        _scene.Play(bent.Apply(z => 1 / z));
        Near.Equal((-1.5, 0), word.Bounds.Center);
        Assert.Equal(1, word.Bounds.Height, 1e-12);
    }

    [Fact]
    public void Label_WhenItsOwnerIsPinned_KeepsItsSizeAndDistanceOnThePicture()
    {
        _box.Pinned = true;
        _box.Label("fox", Side.Below);
        _scene.Add(_box);

        _scene.Play(_scene.Camera.ZoomTo((3, 1), width: 4));

        Assert.Equal(PlaceAt(0).Scale, PlaceAt(1).Scale, 1e-12);
        Near.Equal(PlaceAt(0).Center, PlaceAt(1).Center);
        Near.Equal((1, 2 - 1.7), PlaceAt(1).Center);
    }

    [Theory]
    [InlineData("Add")]
    [InlineData("FadeIn")]
    [InlineData("Draw")]
    [InlineData("Grow")]
    public void Label_ComesAndGoesWithItsOwner(string how)
    {
        var label = _box.Label("fox");
        Assert.Empty(_scene.Everyone());

        if (how == "Add") _scene.Add(_box);
        else _scene.Play(how == "Draw" ? _box.Draw() : how == "Grow" ? _box.Grow() : _box.FadeIn());

        Assert.Equal([_box, label], _scene.Everyone());
        Assert.Equal([_box], _scene.Shown);

        _scene.Play(how == "Draw" ? _box.Erase() : _box.FadeOut());
        Assert.Empty(_scene.Everyone());

        _scene.Add(_box);
        Assert.Equal([_box, label], _scene.Everyone());
        _scene.Remove(_box);
        Assert.Empty(_scene.Everyone());
    }

    [Fact]
    public void Label_WhileItsOwnerGrowsOrFades_DoesTheSame()
    {
        _box.Label("fox", Side.Below);
        _scene.Play(_box.Grow());
        _scene.Play(_box.FadeTo(0.5));
        _scene.Play(_box.Pulse(), _box.Change(b => b.Layer = 2));

        // half as large, about the middle of the box
        Assert.Equal(0.5, PlaceAt(0.5).Scale, 1e-12);
        Near.Equal((1, 2 - 0.85), PlaceAt(0.5).Center);
        Assert.Equal(0.5, _scene.PictureAt(2).Pieces[1].Opacity);
        Assert.Equal(1.2, PlaceAt(2.5).Scale, 1e-12);

        _scene.Add(_scene.Dot((0, 0)));
        Assert.IsType<Silhouette>(_scene.PictureAt(3).Pieces[^1]); // it is in the layer of its owner
    }

    [Fact]
    public void Label_WhenItsOwnerIsThereAlready_ShowsAtOnce()
    {
        _scene.Add(_box);
        _scene.Wait();

        var label = _box.Label("fox");

        Assert.Equal([_box, label], _scene.Everyone());
        Assert.Equal([_box], _scene.At(0.5, _scene.Everyone));
    }

    [Fact]
    public void Label_WhenItIsToGoAlone_LeavesItsOwner()
    {
        var label = _box.Label("fox");
        _scene.Add(_box);

        _scene.Play(label.FadeOut(), _box.MoveBy((1, 0)));
        Assert.Equal([_box], _scene.Everyone());

        _scene.Play(label.FadeIn());
        Assert.Equal([_box, label], _scene.Everyone());
        _scene.Play(label.MoveBy((0, 0.5)));
        Near.Equal((2, 4.2), label.Center);
    }

    [Fact]
    public void Label_WhenItCannotComeWithItsOwner_Throws()
    {
        var label = _box.Label("fox");

        // by itself, and before its owner
        var alone = Assert.Throws<InvalidOperationException>(() => _scene.Play(label.FadeIn()));
        Assert.Contains("Text \"fox\" beside the Rectangle at (1, 2) is a label", alone.Message);

        // too late for one that is on its way, and for one that is to come
        var dot = _scene.Dot((0, 0));
        _scene.Start(dot.FadeIn().After(1));
        Assert.Contains(
            "Write the label first", Assert.Throws<InvalidOperationException>(() => dot.Label("a")).Message);
        _scene.Wait(1);
        Assert.Throws<InvalidOperationException>(() => dot.Label("a"));
        _scene.Wait(0.5);
        Assert.Throws<InvalidOperationException>(() => dot.Label("a"));
        _scene.Wait(0.5);
        dot.Label("a");
        _scene.Start(dot.FadeOut());
        Assert.Contains("goes from 2 s to 3 s", Assert.Throws<InvalidOperationException>(() => dot.Label("b")).Message);
    }

    [Fact]
    public void Label_OfAGroupAndOfItsMembers_ComeWithIt()
    {
        var (a, b) = (_scene.Dot((-1, 0), radius: 0.5), _scene.Dot((1, 0), radius: 0.5));
        var group = _scene.Group(a, b);
        var (ofA, ofGroup) = (a.Label("a", Side.Below), group.Label("fox"));
        Assert.Equal(SceneColor.Ink, ofGroup.Color);
        Near.Equal((0, 0.5 + Gap + 0.5), ofGroup.Center);
        Near.Equal(new Box(-1.5, -0.5, 1.5, 0.5), group.Bounds); // without the words

        _scene.Play(group.FadeIn());

        Assert.Equal([a, b, ofA, ofGroup], _scene.Everyone());
        Assert.Equal([group], _scene.Shown);
    }

    [Fact]
    public void Label_InAGroup_Throws()
    {
        var label = _box.Label("fox");

        var error = Assert.Throws<ArgumentException>(() => _scene.Group(_box, label));

        Assert.Contains("Put the Rectangle at (1, 2) in the group", error.Message);
    }

    [Fact]
    public void Label_WhenItsOwnerIsCopied_IsCopiedToo()
    {
        var label = _box.Label("fox");
        _scene.Add(_box);

        var copy = _box.Copy();
        copy.Center = (-3, 0);

        Assert.Equal(4, _scene.Everyone().Count);
        Assert.Equal([_box, copy], _scene.Shown);
        Near.Equal((1, 3.7), label.Center);
        Near.Equal((-3, 1.7), ((Text)_scene.Everyone()[^1]).Center);

        // also before anything is on the scene
        var dot = _scene.Dot((6, 0));
        dot.Label("dot");
        var another = dot.Copy();
        _scene.Add(another);
        Assert.Equal(6, _scene.Everyone().Count);
        _scene.Remove(another);

        // of a label alone, it is another one of the same owner
        var second = label.Copy();
        _scene.Play(_box.FadeOut());
        Assert.DoesNotContain(second, _scene.Everyone());
        Assert.Equal(2, _scene.Everyone().Count);
    }

    [Fact]
    public void Label_WhenItCannotBeWritten_Throws()
    {
        Assert.Throws<ArgumentException>(() => _box.Label("\u2207"));
        Assert.Throws<ArgumentNullException>(() => _box.Label((string)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => _box.Label("a", (Side)5));
        Assert.Throws<ArgumentOutOfRangeException>(() => _box.Label("a", size: 0));
        Assert.Throws<InvalidOperationException>(() => _scene.Plane().Label("a")); // it has no edge to be beside
        Assert.Throws<InvalidOperationException>(() => _scene.At(0, () => _box.Label("a")));

        _scene.Add(_box);
        Assert.Equal([_box], _scene.Everyone()); // none of them has left anything behind
        Near.Equal((0, 0.7 + 0.09), _scene.At(0, () => _scene.Dot((0, 0)).Label("a").Center));
    }

    /// <summary>Where the only words are in the picture.</summary>
    private Similarity PlaceAt(double time) => _scene.PictureAt(time).Pieces.OfType<Silhouette>().Single().Place;
}
