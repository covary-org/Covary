using Covary.Animate.Drawing;
using Covary.Animate.Rendering;
using Covary.Animate.Tests.Staging;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Rendering;

public class PixelPictureTests
{
    // 10 pixels for each unit, with (0, 0) at (80, 45)
    private const int Height = 90;

    private readonly Scene _scene = new(Theme.Paper);

    [Fact]
    public void Draw_WhenThereIsADot_PutsItUpFromTheMiddle()
    {
        _scene.Add(_scene.Dot((1, 2), Rust, radius: 0.5));

        Assert.Equal(Seen(Rust), ColorAt((1, 2)));
        Assert.Equal(Seen(Background), ColorAt((1, -2)));
    }

    [Fact]
    public void Draw_WhenALineIsOnABoundary_IsAsWideAsItSays()
    {
        // 24 of 1080 are 2 pixels of 90: one above the middle and one below it
        _scene.Add(_scene.Segment((-1, 0), (1, 0), Rust, lineWidth: 24));

        var pixels = Draw();

        Color[] column = [.. Enumerable.Range(43, 4).Select(y => ColorOf(pixels, 80, y))];
        Assert.Equal([Seen(Background), Seen(Rust), Seen(Rust), Seen(Background)], column);
    }

    [Fact]
    public void Draw_WhenALineIsDashed_HasGapsWithStraightEnds()
    {
        // dashes of 3.5 widths and gaps of 2.5: 7 and 5 pixels
        _scene.Add(_scene.Segment((0, 0), (2, 0), Rust, lineWidth: 24, dashed: true));

        var pixels = Draw();

        var row = string.Concat(Enumerable.Range(80, 20).Select(x => ColorOf(pixels, x, 45) == Seen(Rust) ? 'x' : '.'));
        Assert.Equal("xxxxxxx.....xxxxxxx.", row);
    }

    [Theory]
    [InlineData(32, true)] // the last dash begins 120 pixels along the 128 and goes on round the corner
    [InlineData(34, false)] // the last one is over 2 pixels before the 136
    public void Draw_WhenAnOutlineIsDashed_HasARoundCornerWhereTheLastDashMeetsTheFirst(int side, bool isRound)
    {
        // a line of 4 pixels, with dashes of 14 and gaps of 10. It begins at the lower left corner
        _scene.Add(_scene.Rectangle((0, 0), side / 10.0, side / 10.0, outline: Rust, lineWidth: 48, dashed: true));

        // the pixel beyond the corner, on both of its outer sides
        var corner = ColorOf(Draw(), 80 - side / 2 - 1, 45 + side / 2);

        Assert.Equal(Seen(isRound ? Rust : Background), corner);
    }

    [Fact]
    public void Draw_WhenAShapeWithAnOutlineFades_FadesBothAsOne()
    {
        // 96 of 1080 are 8 pixels of 90, so the outline goes from 0.4 inside of the edge at 2 to 0.4 outside
        var square = _scene.Rectangle((0, 0), 4, 4, Rust, Blue, lineWidth: 96);
        square.Opacity = 0.5;
        _scene.Add(square);

        Assert.Equal(Mix(Background, Rust, 0.5), ColorAt((0, 0)));

        // on both sides of the edge the same, as the fill does not shine through
        Assert.Equal(Mix(Background, Blue, 0.5), ColorAt((1.8, 0)));
        Assert.Equal(Mix(Background, Blue, 0.5), ColorAt((2.2, 0)));
    }

    [Fact]
    public void Draw_WhenAnArrowFades_IsTheSameWhereItsPartsMeet()
    {
        var arrow = _scene.Arrow((-3, 0), (3, 0), Rust, lineWidth: 60);
        arrow.Opacity = 0.5;
        _scene.Add(arrow);

        var pixels = Draw();

        // the middle row, from the start to just before the tip
        Assert.All(
            Enumerable.Range(51, 54), x => Assert.Equal(Mix(Background, Rust, 0.5), ColorOf(pixels, x, 45)));
    }

    [Fact]
    public void Draw_WhenAnArrowIsBent_HasNoHoleWhereLineAndHeadOverlap()
    {
        // the last 2.5 units are the head, so it begins at (0.5, 0) and points to (1, 2). It lies over the upper half
        // of the end of the line, such as at (0.25, 0.2)
        var line = new Line([(-3, 0), (1, 0), (1, 2)], new Stroke(Rust, Width: 60), HeadSize: 1);
        var pixels = Draw(new Picture([line], _scene, Height));

        Assert.Equal(Seen(Rust), ColorOf(pixels, 82, 43));
    }

    [Fact]
    public void Draw_WhenALetterHasAHole_OneSeesWhatIsBehindIt()
    {
        _scene.Add(_scene.Text((0, 0), "O", Rust, size: 6));

        Assert.Equal(Seen(Background), ColorAt((0, 0)));
        Assert.Contains(Seen(Rust), Enumerable.Range(0, 30).Select(k => ColorAt((k / 10.0, 0))));
    }

    [Fact]
    public void Draw_WhenThereIsNoBackground_LeavesTheRestEmpty()
    {
        _scene.Add(_scene.Dot((0, 0), Rust, radius: 1));
        var picture = _scene.PictureAt(0, Height);
        var pixels = new Raster(picture.Width, picture.Height);
        pixels.Clear(Theme.Paper.Ink); // from a picture before

        PixelPicture.Draw(picture, pixels, hasBackground: false);

        Assert.Equal(0, pixels.Pixels[3]);
        Assert.Equal(255, pixels.Pixels[4 * (45 * 160 + 80) + 3]);
    }

    [Fact]
    public void Draw_WhenTheCameraIsVeryClose_IsStillQuickAndRight()
    {
        // dashes 20 billion pixels long, and a grid with lines as far out
        _scene.Add(_scene.Plane(color: Blue), _scene.Segment((-1, 0), (1, 0), Rust, lineWidth: 24, dashed: true));
        _scene.Camera.Width = 1e-8;

        var pixels = Draw();

        var row = Enumerable.Range(0, 160).Select(x => ColorOf(pixels, x, 45)).ToArray();
        Assert.InRange(row.Count(color => color == Seen(Rust)), 80, 110); // 7 of every 12
    }

    /// <summary>
    /// Eye works out what one sees at a point from the pieces, by distances and winding numbers, and never fills
    /// anything. Wherever it sees one colour all over a pixel, the pixel has that.
    /// </summary>
    [Fact]
    public void Draw_WhenManyThingsLieOverEachOther_ShowsTheirColorsAwayFromTheEdges()
    {
        var blue = _scene.Rectangle((-3, 1), 6, 4, Blue.WithOpacity(0.4), Ink);
        var word = _scene.Text((0, -1), "Words", Green, size: 4);
        var star = _scene.Polygon([(-2, -3), (0, 4), (2, -3), (-3, 1), (3, 1)], Red.WithOpacity(0.7), Quiet);
        var curve = _scene.Curve(x => (x, 3 * Math.Sin(x)), -7, 7, Rust, lineWidth: 40);
        _scene.Add(blue, word, star, curve, _scene.Dot((3, 2), Apricot, radius: 1.5));
        word.Opacity = 0.6;
        _scene.Wait(1);
        var picture = _scene.PictureAt(0, Height);
        var (pixels, eye) = (Draw(), new Eye(picture));

        var checks = 0;
        for (var x = 0; x < picture.Width; x += 5)
        {
            for (var y = 0; y < picture.Height; y += 5)
            {
                Point[] places = [(x, y), (x + 1, y), (x + 0.5, y + 0.5), (x, y + 1), (x + 1, y + 1)];
                var seen = places.Select(it => eye.LookAt((it.X / 10 - 8, 4.5 - it.Y / 10))).Distinct().ToArray();
                if (seen.Length > 1) continue;

                var drawn = ColorOf(pixels, x, y);
                Assert.Equal(seen[0].Red, drawn.Red, tolerance: 2);
                Assert.Equal(seen[0].Green, drawn.Green, tolerance: 2);
                Assert.Equal(seen[0].Blue, drawn.Blue, tolerance: 2);
                checks++;
            }
        }

        Assert.InRange(checks, 300, 576);
    }

    private Raster Draw() => Draw(_scene.PictureAt(0, Height));

    private static Raster Draw(Picture picture)
    {
        var pixels = new Raster(picture.Width, picture.Height);
        PixelPicture.Draw(picture, pixels);

        return pixels;
    }

    private Color ColorAt(Point point) => ColorOf(Draw(), (int)(80 + 10 * point.X), (int)(45 - 10 * point.Y));

    private static Color ColorOf(Raster pixels, int x, int y)
    {
        var pixel = pixels.Pixels.Slice(4 * (y * pixels.Width + x), 3);

        return new Color(pixel[0], pixel[1], pixel[2]);
    }

    private static Color Seen(SceneColor color)
    {
        var (seen, _) = color.In(Theme.Paper);

        return new Color(seen.R, seen.G, seen.B);
    }

    private static Color Mix(SceneColor under, SceneColor over, double opacity)
    {
        var (a, b) = (Seen(under), Seen(over));

        return new Color(Between(a.Red, b.Red), Between(a.Green, b.Green), Between(a.Blue, b.Blue));

        int Between(int from, int to) => (int)Math.Floor(from + (to - from) * opacity + 0.5);
    }

    private readonly record struct Color(int Red, int Green, int Blue);
}
