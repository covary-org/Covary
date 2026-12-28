using Covary.Animate.Drawing;
using Covary.Animate.Rendering;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>One picture of a film. It has been worked out already, and never changes.</summary>
public sealed class Picture
{
    internal Picture(IReadOnlyList<Piece> pieces, Scene scene, int height)
    {
        ValueChecks.CheckPositive(height, nameof(height));

        Pieces = pieces;
        Theme = scene.Theme;
        Height = height;
        PixelsPerUnit = height / scene.Height;
        Width = Math.Max(1, (int)Math.Round(scene.Width * PixelsPerUnit));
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
}
