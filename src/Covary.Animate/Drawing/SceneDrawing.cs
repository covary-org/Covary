using Covary.Animate.Geometry;
using Covary.Animate.Placing;
using Covary.Animate.Shapes;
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
            .. FindLayered(stage.Cast.ByArrival)
                .OrderBy(it => it.Layer)
                .ThenBy(it => it.Rank)
                .ThenBy(it => it.IsInFront)
                .SelectMany(it => it.Pieces)
                .Select(piece => piece.Map(camera))
                .Where(IsVisible)
        ];
    });

    /// <summary>What a part looks like now if it neither comes nor goes, in units of the scene.</summary>
    public static IEnumerable<Piece> DrawInFull(Drawable part) =>
        Finish(part, part.PutOnScene(part.OwnPieces()), Appearance.InFull(default))
            .Select(piece => piece with { Angle = part.Placement.OnScene.Angle });

    /// <summary>
    /// The arrival of whatever is furthest to the front among all that is on a thing in its layer, or else its own. A
    /// Live comes in as one, with all that it draws.
    /// </summary>
    public static Arrival FindTopOn(Drawable canvas, Arrival own) => canvas.Stage.Cast.ByArrival
        .Where(it => it.Surroundings.Carriers.Contains(canvas)
            && it.Surroundings.LayerOnScene == canvas.Surroundings.LayerOnScene)
        .Select(it => it.Presence.Now.Arrival)
        .LastOrDefault(own);

    private static IEnumerable<Layered> FindLayered(IEnumerable<Drawable> drawables)
    {
        var changes = new HashSet<Transformation>();
        foreach (var drawable in drawables)
        {
            // what turns into something else is drawn as that from the start on, even if that cannot be seen yet
            var appearance = drawable.Presence.Now;
            if ((appearance.TurnsInto ?? appearance.ComesFrom) is { HasBegun: true } change)
            {
                if (changes.Add(change))
                    foreach (var it in change.PiecesNow) yield return it;
            }
            else if (appearance is { ComesFrom: null, CanBeSeen: true, Arrival.Origin: not { IsUnseen: true } }
                && drawable.Surroundings.OpacityOnScene != 0)
            {
                foreach (var part in drawable.Contents.Parts)
                {
                    var (layer, rank) = (part.Surroundings.LayerOnScene, appearance.Arrival.Place);
                    var pieces = DrawPart(part, appearance).ToLookup(piece => piece.IsInFront);
                    yield return new Layered(layer, rank, IsInFront: false, pieces[false]);
                    if (!pieces.Contains(true)) continue;
                    var top = FindTopOn(part, appearance.Arrival);
                    yield return new Layered(layer, top.Place, IsInFront: true, pieces[true]);
                }
            }
        }
    }

    private static IEnumerable<Piece> DrawPart(Drawable part, Appearance appearance) =>
        Finish(part, FindPieces(part, appearance), appearance);

    /// <summary>What there is of it now, without what is in it, in units of the scene.</summary>
    private static IEnumerable<Piece> FindPieces(Drawable part, Appearance appearance)
    {
        var zoom = part.Stage.Camera.Zoom;
        if (appearance.Drawn == 1) return part.PiecesOnPicture(zoom);
        if (part is not Part || appearance.DrawnWith != part) return part.PiecesDrawn(zoom, appearance.Drawn);

        // words that come out of a text alone do not wait for the letters before them
        return part.PiecesOnPicture(zoom)
            .Select(piece => piece is Silhouette words ? words with { InWhole = null } : piece)
            .SelectMany(piece => Pen.FirstPart(piece, appearance.Drawn));
    }

    private static IEnumerable<Piece> Finish(Drawable part, IEnumerable<Piece> pieces, Appearance appearance)
    {
        var opacity = part.Surroundings.OpacityOnScene * appearance.Opacity;
        var size = FindSizeOfNow(part, appearance);

        return pieces.Select(piece => piece.Map(size) with { Opacity = piece.Opacity * opacity });
    }

    /// <summary>
    /// How much larger or smaller it looks for a while: it swells with its groups and its plane, and when it comes in
    /// it may grow, alone or with a group. The label of a bar that is being drawn is on its way up. Nobody else sees
    /// this, so an arrow to it does not follow.
    /// </summary>
    private static Similarity FindSizeOfNow(Drawable drawable, Appearance appearance)
    {
        var size = appearance.GrowsWith is { } root
            ? Similarity.ScaleAbout(root.GrowsFrom, appearance.Grown)
            : Similarity.Identity;

        foreach (var it in drawable.Surroundings.Carriers)
        {
            if (it.Placement is FreePlacement { Attachment.Beside: { IsLabel: true } place })
                size = Similarity.MoveBy(place.OffsetWhileDrawn).After(size);
        }

        foreach (var carrier in drawable.Surroundings.Carriers.Where(carrier => carrier.Swelling != 1))
            size = Similarity.ScaleAbout(carrier.Placement.CenterOnScene, carrier.Swelling).After(size);

        return size;
    }

    // a line of no length would still leave a spot as wide as the pen. It is one between two things that touch, or on a
    // plane that has been pressed flat. What lies outside of its axes has an opacity of 0
    private static bool IsVisible(Piece piece) => piece switch
    {
        { Opacity: 0 } => false,
        Line line => line.Points.Any(p => p != line.Points[0]),
        Silhouette silhouette => silhouette.Parts.Count > 0,
        _ => true,
    };
}

/// <summary>
/// Pieces with their place from the back to the front: by layer, then by rank, and last by whether they are in front of
/// whatever has that rank.
/// </summary>
internal readonly record struct Layered(int Layer, Rank Rank, bool IsInFront, IEnumerable<Piece> Pieces);
