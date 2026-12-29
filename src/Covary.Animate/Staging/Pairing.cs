using Covary.Animate.Morphing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// Which members of some things turn into which of another. Members that are alike go to members in order, so that a
/// row of cards goes card by card. Everything else is left together, and <see cref="Morph"/> takes each piece of that
/// to its own kind.
/// </summary>
internal static class Pairing
{
    /// <param name="first">What goes.</param>
    /// <param name="second">What comes.</param>
    /// <param name="there">What is there of the first. Some members may not have come in yet, or be gone.</param>
    /// <param name="kindsOf">What there is in something that comes and goes by itself.</param>
    public static IEnumerable<(Drawable[] From, Drawable[] To)> Of(
        IEnumerable<Drawable> first,
        Drawable second,
        IReadOnlySet<Drawable> there,
        Func<Drawable, IEnumerable<Kind>> kindsOf)
    {
        return Pair(
            Join(first.Select(it => TreeOf(it, there.Contains))), Join([TreeOf(second, _ => true)]));

        // a label is like another member of a group
        Tree TreeOf(Drawable drawable, Func<Drawable, bool> isThere)
        {
            var own = drawable is Group { Members.Count: > 0 } group
                ? group.Members.Select(member => TreeOf(member, isThere))
                : isThere(drawable) ? [new Tree([drawable], kindsOf(drawable).ToHashSet(), [])] : [];

            return Join(own.Concat(drawable.Surroundings.Labels.Select(label => TreeOf(label, isThere))));
        }
    }

    // one that is alone in a group is not taken for a row
    private static Tree Join(IEnumerable<Tree> parts) => parts.Where(part => part.Leaves.Length > 0).ToArray() switch
    {
        [var only] => only,
        var all => new Tree(
            [.. all.SelectMany(part => part.Leaves)], all.SelectMany(part => part.Kinds).ToHashSet(), all),
    };

    private static IEnumerable<(Drawable[] From, Drawable[] To)> Pair(Tree from, Tree to)
    {
        var pairs = Morph.Share(from.Parts, to.Parts).Select(it => (From: Join(it.From), To: Join(it.To))).ToArray();

        // a kind that the other side does not have makes no difference, as it finds no partner in any order. Words
        // that have only words to go to may go to any of them, like the pieces of a formula
        var both = from.Kinds.Intersect(to.Kinds).ToHashSet();
        if (pairs.Length == 0 || both.SetEquals([Kind.Words])) return [(from.Leaves, to.Leaves)];

        var alike = pairs.Count(it => it.From.Kinds.Intersect(both).ToHashSet().SetEquals(it.To.Kinds.Intersect(both)));
        var isInOrder = alike == pairs.Length || (from.Parts.Length == to.Parts.Length && 2 * alike > pairs.Length);

        return isInOrder ? pairs.SelectMany(it => Pair(it.From, it.To)) : [(from.Leaves, to.Leaves)];
    }

    /// <summary>A thing with what is in it.</summary>
    /// <param name="Leaves">What comes and goes by itself.</param>
    /// <param name="Kinds">Those of all of them.</param>
    /// <param name="Parts">Its members and labels, or none for a leaf.</param>
    private sealed record Tree(Drawable[] Leaves, IReadOnlySet<Kind> Kinds, Tree[] Parts);
}
