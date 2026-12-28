using Covary.Animate.Geometry;
using Covary.Animate.Staging;

namespace Covary.Animate.Drawing;

/// <summary>Turns what is on a scene into pieces, as it is at the time of the clock.</summary>
internal static class SceneDrawing
{
    /// <summary>All pieces of the picture, from the back to the front.</summary>
    public static IReadOnlyList<Piece> Draw(Stage stage) => [.. stage.Shown.SelectMany(Draw)];

    /// <summary>The smallest box around a thing when it has fully come in. A Pulse is left out too.</summary>
    public static Box FindBounds(Drawable drawable)
    {
        var toCanvas = drawable.Placement.ToCanvas;

        return Box.Around([.. drawable.OwnPieces().SelectMany(piece => piece.Map(toCanvas).Extent)]);
    }

    private static IEnumerable<Piece> Draw(Drawable drawable)
    {
        var appearance = drawable.Presence.Now;
        var opacity = drawable.Opacity * appearance.Opacity;

        // a line of no length would still leave a spot as wide as the pen
        if (opacity == 0 || appearance.Drawn == 0 || appearance.Grown == 0) return [];

        // it grows and swells in its own coordinates, before it is put in its place
        var growth = Similarity.ScaleAbout(drawable.GrowsFrom, appearance.Grown);
        var swelling = Similarity.ScaleAbout((0, 0), drawable.Swelling);
        var toCanvas = drawable.Placement.ToCanvas.After(swelling).After(growth);

        return drawable.OwnPieces()
            .SelectMany(piece => Pen.FirstPart(piece, appearance.Drawn))
            .Select(piece => piece.Map(toCanvas) with { Opacity = piece.Opacity * opacity });
    }
}
