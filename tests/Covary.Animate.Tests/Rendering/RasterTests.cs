using Covary.Animate.Rendering;
using Covary.Plots;

namespace Covary.Animate.Tests.Rendering;

public class RasterTests
{
    private static readonly PlotColor White = new(255, 255, 255);
    private static readonly PlotColor Black = new(0, 0, 0);

    [Fact]
    public void Raster_WhenThereAreMorePixelsThanAnArrayCanHold_SaysHowMany()
    {
        // 53333 * 30000 * 4 is more than twice what an int can count, and would come out as a small number
        var error = Assert.Throws<ArgumentException>(() => new Raster(53333, 30000));

        Assert.Contains("53333 by 30000 pixels is too large", error.Message);
        Assert.Throws<ArgumentException>(() => new Raster(1, Array.MaxLength / 4 + 1));
    }

    [Fact]
    public void Fill_WhenAnEdgeIsBetweenTwoPixels_ColorsAllOfOneAndNoneOfTheOther()
    {
        var pixels = OnWhite(6, 4);

        pixels.Fill([Rectangle(1, 1, 3, 2)], Black, opacity: 1);

        Assert.Equal([255, 0, 0, 255, 255, 255], Row(pixels, 1));
        Assert.Equal([255, 255, 255, 255, 255, 255], Row(pixels, 0));
        Assert.Equal([255, 255, 255, 255, 255, 255], Row(pixels, 2));
    }

    [Theory]
    [InlineData(1.5, 0, 2.5, 4)] // half a pixel to the right
    [InlineData(0, 1.5, 4, 2.5)] // and half a pixel down
    public void Fill_WhenAPixelIsHalfInside_GivesItHalfOfTheColor(double left, double top, double right, double bottom)
    {
        var pixels = OnWhite(4, 4);

        pixels.Fill([Rectangle(left, top, right, bottom)], Black, opacity: 1);

        // 127.5, which is rounded up
        Assert.Equal(128, Red(pixels, 1, 1));
        Assert.Equal(128, Red(pixels, 2, 2));
        Assert.Equal(255, Red(pixels, 0, 0));
    }

    [Fact]
    public void Fill_WhenTheShapeIsATriangle_CoversItsArea()
    {
        var pixels = new Raster(40, 30);

        // half of base times height: 30 * 20 / 2
        pixels.Fill([[(3.3, 4.7), (33.3, 4.7), (12.1, 24.7)]], Black, opacity: 1);

        Assert.Equal(300, Area(pixels), tolerance: 0.5);
    }

    [Theory]
    [InlineData(0.4)]
    [InlineData(3)]
    [InlineData(20.3)]
    public void Fill_WhenTheShapeIsADisc_CoversPiTimesTheRadiusSquared(double radius)
    {
        var pixels = new Raster(50, 50);

        pixels.Fill([WideLine.Disc((24.7, 25.2), radius)], Black, opacity: 1);

        Assert.InRange(Area(pixels) / (Math.PI * radius * radius), 0.97, 1.01);
    }

    [Fact]
    public void Fill_WhenALineInsideGoesTheOtherWayRound_LeavesAHole()
    {
        var pixels = OnWhite(10, 10);

        pixels.Fill([Rectangle(1, 1, 9, 9), [.. Rectangle(3, 3, 7, 7).Reverse()]], Black, opacity: 1);

        Assert.Equal([255, 0, 0, 255, 255, 255, 255, 0, 0, 255], Row(pixels, 5));
    }

    [Fact]
    public void Fill_WhenOutlinesOverlap_IsNoDarkerThere()
    {
        var pixels = OnWhite(6, 3);

        pixels.Fill([Rectangle(0, 0, 4, 3), Rectangle(2, 0, 6, 3)], Black, opacity: 0.4);

        Assert.All(Row(pixels, 1), red => Assert.Equal(153, red)); // 0.6 * 255
    }

    [Fact]
    public void Fill_WhenTwoSeeThroughShapesOverlap_MixesTheirColors()
    {
        var pixels = OnWhite(3, 1);

        pixels.Fill([Rectangle(0, 0, 2, 1)], new PlotColor(0, 0, 255), opacity: 0.6);
        pixels.Fill([Rectangle(1, 0, 3, 1)], new PlotColor(255, 0, 0), opacity: 0.2);

        // each time what was there keeps 1 minus the opacity: 255 * 0.4 = 102, then 102 * 0.8 + 255 * 0.2 = 132.6
        Assert.Equal((102, 102, 255, 255), At(pixels, 0));
        Assert.Equal((133, 82, 204, 255), At(pixels, 1));
        Assert.Equal((255, 204, 204, 255), At(pixels, 2));
    }

    [Fact]
    public void Fill_WhenNothingIsBehindIt_KeepsTheColorAndNotesTheOpacity()
    {
        var pixels = new Raster(3, 1);

        pixels.Fill([Rectangle(0, 0, 2, 1)], new PlotColor(0, 0, 255), opacity: 0.5);
        pixels.Fill([Rectangle(1, 0, 2, 1)], new PlotColor(255, 0, 0), opacity: 0.5);

        // half of the light gets through each, so a quarter gets through both. Of the rest, the upper one gives twice
        // as much as the lower one: 170 and 85 of 255
        Assert.Equal((0, 0, 255, 128), At(pixels, 0));
        Assert.Equal((170, 0, 85, 192), At(pixels, 1));
        Assert.Equal((0, 0, 0, 0), At(pixels, 2));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1e6)]
    [InlineData(1e11)]
    public void Fill_WhenTheShapeGoesFarBeyondThePicture_FillsThePartThatIsSeen(double far)
    {
        var pixels = OnWhite(4, 4);

        pixels.Fill([Rectangle(-far, -far, 2, far)], Black, opacity: 1);

        for (var y = 0; y < 4; y++) Assert.Equal([0, 0, 255, 255], Row(pixels, y));
    }

    [Fact]
    public void Fill_WhenTheShapeIsBesideThePicture_ChangesNothing()
    {
        var pixels = OnWhite(4, 4);

        pixels.Fill(
            [Rectangle(-3, 0, 0, 4), Rectangle(4, 0, 9, 4), Rectangle(0, -3, 4, 0), Rectangle(0, 4, 4, 9)], Black, 1);

        for (var y = 0; y < 4; y++) Assert.Equal([255, 255, 255, 255], Row(pixels, y));
    }

    [Fact]
    public void Overlay_WhenTheSheetFades_FadesAllOnItAsOne()
    {
        var pixels = OnWhite(4, 2);
        var sheet = new Raster(2, 1);
        sheet.Fill([Rectangle(0, 0, 2, 1)], new PlotColor(255, 0, 0), opacity: 1);
        sheet.Fill([Rectangle(1, 0, 2, 1)], Black, opacity: 1);

        pixels.Overlay(sheet, column: 1, row: 1, opacity: 0.4);

        // no red shines through the black
        Assert.Equal([255, 255, 153, 255], Row(pixels, 1));
        Assert.Equal([255, 255, 255, 255], Row(pixels, 0));
    }

    private static Raster OnWhite(int width, int height)
    {
        var pixels = new Raster(width, height);
        pixels.Clear(White);

        return pixels;
    }

    private static Point[] Rectangle(double left, double top, double right, double bottom) =>
        [(left, top), (right, top), (right, bottom), (left, bottom)];

    private static int Red(Raster pixels, int x, int y) => pixels.Pixels[4 * (y * pixels.Width + x)];

    private static int[] Row(Raster pixels, int y) =>
        [.. Enumerable.Range(0, pixels.Width).Select(x => Red(pixels, x, y))];

    private static (int Red, int Green, int Blue, int Opacity) At(Raster pixels, int number)
    {
        var pixel = pixels.Pixels.Slice(4 * number, 4);

        return (pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    /// <summary>In pixels, if a shape without holes was drawn on nothing.</summary>
    private static double Area(Raster pixels)
    {
        var sum = 0.0;
        for (var i = 3; i < pixels.Pixels.Length; i += 4) sum += pixels.Pixels[i] / 255.0;

        return sum;
    }
}
