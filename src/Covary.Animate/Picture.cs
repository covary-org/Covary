using Covary.Animate.Drawing;
using Covary.Animate.Rendering;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>One picture of a film. It has been worked out already, and never changes.</summary>
public sealed class Picture
{
    internal Picture(IReadOnlyList<Piece> pieces, Scene scene, int height, bool isForVideo = false)
    {
        ValueChecks.CheckPositive(height, nameof(height));

        Pieces = pieces;
        Theme = scene.Theme;
        Height = height;
        PixelsPerUnit = height / scene.Height;
        Width = FindWidth(scene, height, isForVideo);
    }

    /// <summary>In pixels. It follows from the height and the shape of the scene.</summary>
    public int Width { get; }

    /// <summary>In pixels.</summary>
    public int Height { get; }

    /// <summary>What is in it, from the back to the front. The points are in units of the scene.</summary>
    internal IReadOnlyList<Piece> Pieces { get; }

    internal Theme Theme { get; }

    internal double PixelsPerUnit { get; }

    /// <summary>The picture as an SVG document, which a browser can show at any size.</summary>
    public string ToSvg() => SvgPicture.Write(this);

    /// <summary>
    /// The picture as a PNG file: <c>File.WriteAllBytes("picture.png", scene.PictureAt(2).ToPng())</c>. It has the
    /// background of the theme, and is the same on every computer.
    /// </summary>
    public byte[] ToPng()
    {
        var pixels = new Raster(Width, Height);
        PixelPicture.Draw(this, pixels);

        return PngFile.Write(pixels);
    }

    /// <summary>
    /// The nearest width in pixels that has the shape of the scene. In a video it has to be even, because four pixels
    /// share a colour there. So 480 rows get 854 columns and not 853.
    /// </summary>
    internal static int FindWidth(Scene scene, int height, bool isForVideo)
    {
        var step = isForVideo ? 2 : 1;

        return step * Math.Max(1, (int)Math.Round(scene.Width * height / scene.Height / step));
    }

    /// <summary>
    /// The place of a point in pixels. The scene has (0, 0) in the middle and y going up, and pixels are counted from
    /// the top left with y going down.
    /// </summary>
    internal Point ToPixels(Point point) => new(
        Width / 2.0 + PixelsPerUnit * point.X,
        Height / 2.0 - PixelsPerUnit * point.Y);

    /// <summary>The width of a line, or a length along it, which is in 1080ths of the height.</summary>
    internal double ToPixels(double lineWidth) => lineWidth * Height / 1080;
}
