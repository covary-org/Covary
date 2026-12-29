using Covary.Animate.Placing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// Copies a thing with everything in it. Copies belong to each other as the originals do: an arrow between two members
/// of a group joins the copies of them, and what is on a plane in the group is on the copy of that plane.
/// </summary>
internal sealed class Copier
{
    private readonly HashSet<Drawable> _originals = [];
    private readonly Dictionary<Drawable, Drawable> _copies = [];

    private Copier(Drawable original) => Note(original);

    /// <summary>
    /// A copy as it is now. Whatever of the original is on the scene comes in, in the same order. Throws if one of
    /// those is coming or going.
    /// </summary>
    public static Drawable Copy(Drawable original)
    {
        var copier = new Copier(original);
        var copy = copier.CopyOrSame(original);

        // the labels, and the words of a text, which nothing else asks for
        foreach (var it in copier._originals) copier.CopyOrSame(it);
        foreach (var (from, to) in copier._copies)
        {
            // only now are the copies in their groups
            if ((from.Placement, to.Placement) is (FreePlacement its, FreePlacement mine)) mine.StartAsLargeAs(its);
        }

        var stage = original.Stage;
        Drawable[] there =
        [
            .. copier._originals
                .Where(it => it.Presence.Now.IsThere)
                .OrderBy(it => it.Presence.Now.Arrival.Place),
        ];
        if (there.Length > 0) stage.Clock.RefuseWhileDrawing("Copying something that is on the scene");
        if (Array.Find(there, it => !it.Presence.Now.IsInFull) is { } partial)
        {
            throw new InvalidOperationException(
                $"The {partial.Description} is coming or going at {stage.Clock.Now}, and a copy of it would neither "
                + "come nor go. Copy it before or after that");
        }

        if (there.Length > 0) stage.Cast.ShowCopy(original, copy, [.. there.Select(copier.CopyOrSame)]);

        return copy;
    }

    public bool Copies(Drawable drawable) => _originals.Contains(drawable);

    /// <summary>The one copy of something that is to be copied, and anything else as it is.</summary>
    public T CopyOrSame<T>(T drawable) where T : Drawable
    {
        if (!Copies(drawable)) return drawable;
        if (!_copies.TryGetValue(drawable, out var copy)) _copies[drawable] = copy = MakeCopy(drawable);

        return (T)copy;
    }

    public ICanvas CopyOrSame(ICanvas canvas) =>
        canvas is Drawable drawable ? (ICanvas)CopyOrSame(drawable) : canvas;

    /// <summary>A copy that is not on the scene yet. If its group is not copied too, it is in none.</summary>
    private Drawable MakeCopy(Drawable original)
    {
        var copy = original.CopyShape(this);
        if (original.Placement is FreePlacement { Attachment.Beside: { } place })
            copy.Placement.Free.StartBeside(place.Copy(copy, this));
        StartLike(original, copy);
        original.Stage.Cast.NoteUse(original);

        // a label is copied with its owner. The copy of one alone is another label of the same owner
        if (original.Surroundings.Owner is { } owner)
        {
            var newOwner = CopyOrSame(owner);
            if (!newOwner.IsFromHere) copy.Stage.Clock.RefuseWhileDrawing("Copying a label that was made elsewhere");
            newOwner.Surroundings.Add(copy);
        }

        return copy;
    }

    /// <summary>
    /// Gives a copy the place, the opacity and the layer of the original. If there is no copy of its group, it also
    /// gets what the original has from that.
    /// </summary>
    private void StartLike(Drawable original, Drawable copy)
    {
        var from = original.Surroundings;
        var withGroup = from.Container is not { } group || Copies(group);

        copy.StartAt(
            withGroup ? original.Opacity : from.OpacityOnCanvas,
            withGroup ? original.Layer : from.LayerOnCanvas);
        if (copy.Placement is FreePlacement mine && original.Placement is FreePlacement its)
            mine.StartAt(withGroup ? its.Own : its.Alone, withGroup ? original.Pinned : from.IsPinnedOnCanvas);
    }

    private void Note(Drawable drawable)
    {
        _originals.Add(drawable);
        foreach (var label in drawable.Surroundings.Labels) Note(label);
        foreach (var part in (drawable as Text)?.TakenOut ?? []) Note(part);
        if (drawable is not Group group) return;
        foreach (var member in group.Members) Note(member);
    }
}
