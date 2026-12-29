using System.Globalization;
using System.Xml.Linq;

namespace Covary.Animate.Tests.Rendering;

public class SvgPictureTests
{
    private readonly Scene _scene = new(Theme.Paper);

    [Fact]
    public void ToSvg_WhenNothingIsThere_IsTheBackground()
    {
        var picture = _scene.PictureAt(0, height: 540);
        Assert.Equal((960, 540), (picture.Width, picture.Height));

        var svg = XElement.Parse(picture.ToSvg());

        Assert.Equal("0 0 960 540", (string)svg.Attribute("viewBox")!);
        AssertHas(Assert.Single(svg.Elements()), ("width", "960"), ("height", "540"), ("fill", "#fffcf6"));
    }

    [Fact]
    public void ToSvg_WhenThereIsADot_PutsItUpFromTheMiddle()
    {
        // 120 pixels for each unit, from (960, 540)
        _scene.Add(_scene.Dot((1, 2), SceneColor.Rust, radius: 0.5));

        AssertHas(Drawn("circle"), ("cx", "1080"), ("cy", "300"), ("r", "60"), ("fill", "#b04c06"), ("opacity", null));
    }

    [Fact]
    public void ToSvg_WhenTheHeightIsHalf_HalvesTheLineWidthToo()
    {
        _scene.Add(_scene.Segment((0, 0), (1, 1), SceneColor.Blue, lineWidth: 6));

        AssertHas(
            Drawn("path", height: 540),
            ("d", "M480 270L540 210"),
            ("stroke", "#2f45b8"),
            ("stroke-width", "3"),
            ("stroke-linecap", "round"),
            ("stroke-dasharray", null));
    }

    [Fact]
    public void ToSvg_WhenALineIsDashed_ScalesTheDashesWithItsWidth()
    {
        _scene.Add(_scene.Segment((0, 0), (1, 0), lineWidth: 4, dashed: true));

        AssertHas(Drawn("path"), ("stroke-dasharray", "14 10"), ("stroke-linecap", null));
    }

    [Fact]
    public void ToSvg_WhenAnArrowIsDashed_HasDashesInItsLineAndAFullHead()
    {
        _scene.Add(_scene.Curve([(0, 0), (3, 0)], lineWidth: 4, dashed: true, arrow: true));

        var parts = Drawn("g").Elements().ToArray();
        AssertHas(parts[0], ("stroke-dasharray", "14 10"));
        AssertHas(parts[1], ("stroke-dasharray", null));
    }

    [Fact]
    public void ToSvg_WhenAnOutlineIsDashed_ScalesTheDashesInTheSameWay()
    {
        _scene.Add(_scene.Rectangle((0, 0), 1, 1, SceneColor.Blue, SceneColor.Ink, lineWidth: 8, dashed: true));

        AssertHas(Drawn("path"), ("stroke-dasharray", "28 20"), ("stroke-width", "8"));
    }

    [Fact]
    public void ToSvg_WhenAShapeIsFilledAndOutlined_KeepsTheirOpacitiesApart()
    {
        var square = _scene.Rectangle((0, 0), (1, 1), SceneColor.Apricot.WithOpacity(0.25), SceneColor.Rust);
        square.Opacity = 0.5;
        _scene.Add(square);

        AssertHas(
            Drawn("path"),
            ("d", "M960 540L1080 540L1080 420L960 420Z"),
            ("fill", "#ffd0a0"),
            ("fill-opacity", "0.25"),
            ("stroke", "#b04c06"),
            ("stroke-opacity", null),
            ("opacity", "0.5"));
    }

    [Fact]
    public void ToSvg_WhenAnArrowFades_FadesLineAndHeadAsOne()
    {
        var arrow = _scene.Arrow((1, 0), SceneColor.Green.WithOpacity(0.5), lineWidth: 6);
        arrow.Opacity = 0.5;
        _scene.Add(arrow);

        var group = Drawn("g");
        AssertHas(group, ("opacity", "0.25"));
        XElement[] parts = [.. group.Elements()];
        AssertHas(parts[0], ("d", "M960 540L1050 540"), ("stroke-width", "6"), ("opacity", null));
        AssertHas(parts[1], ("d", "M1080 540L1050 553.5L1050 526.5Z"), ("fill", "#128066"));
    }

    [Fact]
    public void ToSvg_WhenThereAreWords_DrawsThemAsPathsThatAScreenReaderCanRead()
    {
        // a line is 2478 units high in the font, so one of them is 0.12 pixels here. An l is a bar in the middle of
        // the line, 1490 units high and from 158 to 338 of its 496
        var text = _scene.Text((0, 0), "l", SceneColor.Blue, size: 2.478);
        text.Opacity = 0.5;
        _scene.Add(text);

        AssertHas(
            Drawn("path"),
            ("d", "M970.8 450.6L949.2 450.6L949.2 629.4L970.8 629.4L970.8 450.6Z"),
            ("fill", "#2f45b8"),
            ("opacity", "0.5"),
            ("role", "img"),
            ("aria-label", "l"));

        text = _scene.Text((0, 0), "a < b & \"o\"\nc");
        _scene.Remove(_scene.Shown);
        _scene.Add(text);
        var path = Drawn("path");
        AssertHas(path, ("aria-label", "a < b & \"o\"\nc"));
        Assert.Contains("C", (string)path.Attribute("d")!); // its curves stay curves
    }

    [Fact]
    public void ToSvg_WhenThingsOverlap_WritesTheTopOneLast()
    {
        var (below, above) = (_scene.Dot((0, 0), SceneColor.Blue), _scene.Dot((0, 0), SceneColor.Rust));
        _scene.Add(below, above);
        below.Layer = 1;

        var circles = XElement.Parse(_scene.PictureAt(0).ToSvg()).Elements().Skip(1);

        Assert.Equal(["#b04c06", "#2f45b8"], circles.Select(circle => (string)circle.Attribute("fill")!));
    }

    [Fact]
    public void ToSvg_WhenTheCultureWritesCommas_StillWritesPoints()
    {
        _scene.Add(_scene.Dot((0.01, 0)));
        var expected = _scene.PictureAt(0).ToSvg();
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal(expected, _scene.PictureAt(0).ToSvg());
            Assert.Contains("961.2", expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void ToSvg_WhenDrawnOnManyThreads_IsTheSameAsOneByOne()
    {
        var arrow = _scene.Arrow((2, 1));
        _scene.Play(arrow.Grow());
        _scene.Play(arrow.Rotate(2), arrow.MoveBy((1, 1)));
        double[] times = [.. Enumerable.Range(0, 21).Select(i => i / 10.0)];

        string[] together = [.. times.AsParallel().AsOrdered().Select(time => _scene.PictureAt(time).ToSvg())];

        Assert.Equal(times.Reverse().Select(time => _scene.PictureAt(time).ToSvg()).Reverse(), together);
    }

    /// <summary>The only thing in the picture beside its background.</summary>
    private XElement Drawn(string name, int height = 1080)
    {
        var drawn = Assert.Single(XElement.Parse(_scene.PictureAt(0, height).ToSvg()).Elements().Skip(1));
        Assert.Equal(name, drawn.Name.LocalName);

        return drawn;
    }

    private static void AssertHas(XElement element, params (string Name, string? Value)[] attributes)
    {
        foreach (var (name, value) in attributes) Assert.Equal((name, value), (name, (string?)element.Attribute(name)));
    }
}
