using Covary.Animate.Drawing;

namespace Covary.Animate.Staging;

/// <summary>
/// What a copy was made of. It lies right on top of the original, below whatever is on top of that. Once it is clear of
/// the place where it was made, it is in front of all that was there before it.
/// </summary>
/// <param name="original">What was copied, with everything in it.</param>
/// <param name="copy">The copy of all of that.</param>
/// <param name="top">The place of the original from the back to the front.</param>
internal sealed class Origin(Drawable original, Drawable copy, Rank top)
{
    // in the coordinates of the canvas, or null if there was nothing to see
    private readonly Box? _place = BoxAround(original.PiecesOnCanvas());

    /// <summary>
    /// Whether one cannot tell the copy from the original, as neither has changed. It is not drawn then, or a colour
    /// that one can see through would be there twice.
    /// </summary>
    public bool IsUnseen => copy.Stage.Memory.Once(this, nameof(IsUnseen), () =>
    {
        if (!IsWhole(original) || !IsWhole(copy)) return false;
        var (first, second) = (Draw(original), Draw(copy));

        return first.Length == second.Length && first.Zip(second).All(it =>
            it.First.Layer == it.Second.Layer && it.First.Piece.LooksLike(it.Second.Piece));
    });

    /// <summary>Whether the copy is clear of its place now.</summary>
    public bool IsClear =>
        copy.Stage.Memory.Once(this, nameof(IsClear), () => IsClearOfPlace(copy.PiecesOnScene()));

    /// <summary>The same for some pieces that it is turning into something else with, in units of the scene.</summary>
    public bool IsClearOfPlace(IEnumerable<Piece> pieces)
    {
        if (_place is not { } place || BoxAround(pieces) is not { } now) return false;
        var before = Box.Around([.. place.Corners.Select(copy.Canvas.OnScene.Map)]);

        return now.Left > before.Right || now.Right < before.Left
            || now.Bottom > before.Top || now.Top < before.Bottom;
    }

    /// <summary>A place among all that has come in, or right on top of the original.</summary>
    public Rank PlaceOf(Rank rank, bool isClear) => isClear ? rank : rank with { Within = top };

    private static Box? BoxAround(IEnumerable<Piece> pieces) =>
        pieces.SelectMany(piece => piece.Extent).ToArray() is { Length: > 0 } points ? Box.Around(points) : null;

    /// <summary>Whether nothing of it comes, goes or turns into something else.</summary>
    private static bool IsWhole(Drawable drawable) => drawable.Contents.WithLabels
        .Select(leaf => leaf.Presence.Now)
        .All(it => !it.IsThere || it.IsInFull || it is { TurnsInto.HasBegun: false, ComesFrom: null });

    private static (int Layer, Piece Piece)[] Draw(Drawable drawable) =>
    [
        .. drawable.Contents.WithLabels
            .Where(leaf => leaf.Presence.Now.IsThere)
            .SelectMany(leaf => leaf.Contents.Parts)
            .SelectMany(part => SceneDrawing.DrawInFull(part)
                .Select(piece => (part.Surroundings.LayerOnScene, piece))),
    ];
}
