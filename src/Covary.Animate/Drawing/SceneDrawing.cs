using Covary.Animate.Geometry;
using Covary.Animate.Staging;

namespace Covary.Animate.Drawing;

/// <summary>Turns what is on a scene into pieces, as the camera sees it at the time of the clock.</summary>
internal static class SceneDrawing
{
    /// <summary>All pieces of the picture, from the back to the front.</summary>
    public static IReadOnlyList<Piece> Draw(Stage stage) => stage.Memory.Answer<IReadOnlyList<Piece>>(() =>
    {
        var camera = stage.Camera.ToPicture;

        // by layer after a Live has been taken apart, as its function can put something on a layer of its own
        return
        [
            .. stage.Cast.ByArrival
                .SelectMany(FindParts)
                .OrderBy(it => it.Part.Surroundings.LayerOnScene)
                .SelectMany(it => Draw(it.Part, it.Appearance))
                .Select(piece => piece.Map(camera))
                .Where(IsVisible)
        ];
    });

    private static IEnumerable<(Drawable Part, Appearance Appearance)> FindParts(Drawable drawable)
    {
        var appearance = drawable.Presence.Now;
        var opacity = drawable.Surroundings.OpacityOnScene * appearance.Opacity;
        if (opacity == 0 || appearance.Drawn == 0 || appearance.Grown == 0) return [];

        return drawable.Contents.Parts.Select(part => (part, appearance));
    }

    private static IEnumerable<Piece> Draw(Drawable part, Appearance appearance)
    {
        var opacity = part.Surroundings.OpacityOnScene * appearance.Opacity;
        var size = FindSizeOfNow(part, appearance);

        return part.PiecesOnPicture(part.Stage.Camera.Zoom)
            .SelectMany(piece => Pen.FirstPart(piece, appearance.Drawn))
            .Select(piece => piece.Map(size) with { Opacity = piece.Opacity * opacity });
    }

    /// <summary>
    /// How much larger or smaller it looks for a while: it swells with its groups and its plane, and when it comes in
    /// it may grow, alone or with a group. Nobody else sees this, so an arrow to it does not follow.
    /// </summary>
    private static Similarity FindSizeOfNow(Drawable drawable, Appearance appearance)
    {
        var size = appearance.GrowsWith is { } root
            ? Similarity.ScaleAbout(root.GrowsFrom, appearance.Grown)
            : Similarity.Identity;

        foreach (var carrier in drawable.Surroundings.Carriers.Where(carrier => carrier.Swelling != 1))
            size = Similarity.ScaleAbout(carrier.Placement.CenterOnScene, carrier.Swelling).After(size);

        return size;
    }

    // a line of no length would still leave a spot as wide as the pen. It is one between two things that touch, or on a
    // plane that has been pressed flat
    private static bool IsVisible(Piece piece) => piece switch
    {
        Line line => line.Points.Any(p => p != line.Points[0]),
        Silhouette silhouette => silhouette.Parts.Count > 0,
        _ => true,
    };
}
