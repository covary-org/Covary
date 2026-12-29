using Covary.Animate.Morphing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// Which members of some things turn into which of another. Members that are alike go to members in order, so that a
/// row of cards goes card by card, and one card into three goes to each of them. Everything else is left together, and
/// <see cref="Morph"/> takes each piece of that to its own kind.
/// </summary>
internal static class Pairing
{
    /// <summary>Which things go to which, and whether there are cards, which words have to stay on.</summary>
    /// <param name="first">What goes.</param>
    /// <param name="second">What comes.</param>
    /// <param name="there">What is there of the first. Some members may not have come in yet, or be gone.</param>
    /// <param name="kindsOf">What there is in something that comes and goes by itself.</param>
    public static IEnumerable<(Drawable[] From, Drawable[] To, bool AreOnShapes)> Of(
        IEnumerable<Drawable> first,
        Drawable second,
        IReadOnlySet<Drawable> there,
        Func<Drawable, IEnumerable<Kind>> kindsOf)
    {
        var (from, to) = (Join(first.Select(it => TreeOf(it, there.Contains))), TreeOf(second, _ => true));
        var areOnShapes = from.Kinds.Contains(Kind.Closed) && to.Kinds.Contains(Kind.Closed);

        return Pair(from, to).Select(it => (it.From.Leaves, it.To.Leaves, areOnShapes));

        // a label is like another member of a group
        Tree TreeOf(Drawable drawable, Func<Drawable, bool> isThere)
        {
            var own = drawable is Group { Members.Count: > 0 } group
                ? group.Members.Select(member => TreeOf(member, isThere))
                : [LeafOf([.. drawable.Contents.Leaves.Where(isThere)])];

            // those of words that have been taken out of a text are its own, as those words are read with the rest
            Drawable[] labeled = [drawable, .. (drawable as Text)?.TakenOut ?? []];
            var labels = labeled.SelectMany(it => it.Surroundings.Labels);

            return Join(own.Concat(labels.Select(label => TreeOf(label, isThere))));
        }

        Tree LeafOf(Drawable[] leaves) => new(leaves, leaves.SelectMany(kindsOf).ToHashSet(), []);
    }

    // one that is alone in a group is not taken for a row
    private static Tree Join(IEnumerable<Tree> parts) => parts.Where(part => part.Leaves.Length > 0).ToArray() switch
    {
        [var only] => only,
        var all => new Tree(
            [.. all.SelectMany(part => part.Leaves)], all.SelectMany(part => part.Kinds).ToHashSet(), all),
    };

    private static IEnumerable<(Tree From, Tree To)> Pair(Tree from, Tree to)
    {
        // a kind that the other side does not have makes no difference, as it finds no partner in any order. Words
        // that have only words to go to may go to any of them, like the pieces of a formula
        var both = from.Kinds.Intersect(to.Kinds).ToHashSet();
        if (from.Parts.Length == 0 || to.Parts.Length == 0 || both.SetEquals([Kind.Words])) return [(from, to)];

        var pairs = Morph.Share(from.Parts, to.Parts).Select(it => (From: Join(it.From), To: Join(it.To))).ToArray();
        var alike = pairs.Count(AreAlike);
        if (alike == pairs.Length || (from.Parts.Length == to.Parts.Length && 2 * alike > pairs.Length))
            return pairs.SelectMany(it => Pair(it.From, it.To));

        // one card into a row of them, or a row into one: its first member goes to the first of each, and so on
        if (to.Parts.All(card => IsLike(from, card)))
            return from.Parts.SelectMany((part, k) => Pair(part, Join(to.Parts.Select(card => card.Parts[k]))));
        if (from.Parts.All(card => IsLike(card, to)))
            return to.Parts.SelectMany((part, k) => Pair(Join(from.Parts.Select(card => card.Parts[k])), part));

        return [(from, to)];

        bool AreAlike((Tree From, Tree To) it) =>
            it.From.Kinds.Intersect(both).ToHashSet().SetEquals(it.To.Kinds.Intersect(both));

        bool IsLike(Tree card, Tree other) =>
            card.Parts.Length == other.Parts.Length && card.Parts.Zip(other.Parts).All(AreAlike);
    }

    /// <summary>A thing with what is in it.</summary>
    /// <param name="Leaves">What comes and goes by itself.</param>
    /// <param name="Kinds">Those of all of them.</param>
    /// <param name="Parts">Its members and labels, or none for a leaf.</param>
    private sealed record Tree(Drawable[] Leaves, IReadOnlySet<Kind> Kinds, Tree[] Parts);
}
