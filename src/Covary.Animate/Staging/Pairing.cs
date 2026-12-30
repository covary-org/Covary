using Covary.Animate.Drawing;
using Covary.Animate.Morphing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// Which members of some things turn into which of another. Members that are alike go to members in order, so that a
/// row of cards goes card by card, and one card into three goes to each of them. If there are more on one side, those
/// that say the same go to each other, and so do shapes without words that have as many corners. Everything else is
/// left together, and <see cref="Morph"/> takes each piece of that to its own kind.
/// </summary>
internal static class Pairing
{
    /// <summary>Which things go to which, and whether there are cards, which words have to stay on.</summary>
    /// <param name="first">What goes.</param>
    /// <param name="second">What comes.</param>
    /// <param name="parts">What takes part. Some members may not have come in yet, or be gone.</param>
    /// <param name="draw">What something that comes and goes by itself looks like.</param>
    public static IEnumerable<(Drawable[] From, Drawable[] To, bool AreOnShapes)> Of(
        IEnumerable<Drawable> first,
        Drawable second,
        IReadOnlySet<Drawable> parts,
        Func<Drawable, IEnumerable<Piece>> draw)
    {
        var (from, to) = (Join(first.Select(TreeOf)), TreeOf(second));
        var areOnShapes = from.Kinds.Contains(Kind.Closed) && to.Kinds.Contains(Kind.Closed);

        return Pair(from, to).Select(it => (it.From.Leaves, it.To.Leaves, areOnShapes));

        // a label is like another member of a group
        Tree TreeOf(Drawable drawable)
        {
            var own = drawable is Group { Members.Count: > 0 } group
                ? group.Members.Select(TreeOf)
                : [LeafOf([.. drawable.Contents.Leaves.Where(parts.Contains)])];

            // those of words that have been taken out of a text are its own, as those words are read with the rest
            Drawable[] labeled = [drawable, .. (drawable as Text)?.TakenOut ?? []];
            var labels = labeled.SelectMany(it => it.Surroundings.Labels);

            return Join(own.Concat(labels.Select(TreeOf)));
        }

        Tree LeafOf(Drawable[] leaves)
        {
            Piece[] pieces = [.. leaves.SelectMany(draw)];

            // the same letter has the same lines wherever it is
            return new Tree(
                leaves,
                pieces.Select(Kinds.KindOf).ToHashSet(),
                [.. pieces.OfType<Silhouette>().SelectMany(text => text.Parts).Select(letter => letter.Lines)],
                [.. pieces.Where(piece => piece is not Silhouette).Select(it => (it.GetType(), CornersOf(it)))],
                []);
        }
    }

    private static int CornersOf(Piece piece) => piece switch
    {
        Area area => area.Corners.Count,
        Line line => line.Points.Count,
        _ => 0,
    };

    // one that is alone in a group is not taken for a row
    private static Tree Join(IEnumerable<Tree> parts) => parts.Where(part => part.Leaves.Length > 0).ToArray() switch
    {
        [var only] => only,
        var all => new Tree(
            [.. all.SelectMany(part => part.Leaves)],
            all.SelectMany(part => part.Kinds).ToHashSet(),
            [.. all.SelectMany(part => part.Letters)],
            [.. all.SelectMany(part => part.Shapes)],
            all),
    };

    private static IEnumerable<(Tree From, Tree To)> Pair(Tree from, Tree to)
    {
        // a kind that the other side does not have makes no difference, as it finds no partner in any order. Words
        // that have only words to go to may go to any of them, like the pieces of a formula
        var both = from.Kinds.Intersect(to.Kinds).ToHashSet();
        if (from.Parts.Length == 0 || to.Parts.Length == 0 || both.SetEquals([Kind.Words])) return [(from, to)];

        var pairs = Share(from.Parts, to.Parts).Select(it => (From: Join(it.From), To: Join(it.To))).ToArray();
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

    /// <summary>
    /// Deals out the longer of two rows over the shorter in order. As many as can be go to one that is the same, and
    /// the rest is dealt out as evenly as that allows.
    /// </summary>
    private static IEnumerable<(Tree[] From, Tree[] To)> Share(Tree[] from, Tree[] to)
    {
        if (from.Length == to.Length) return Morph.Share(from, to);
        if (from.Length > to.Length) return Share(to, from).Select(it => (it.To, it.From));
        int[] even = [.. Morph.Share(from, to).SelectMany((it, k) => Enumerable.Repeat(k, it.To.Length))];

        // the best for the first of them up to number i, if that one goes to number k. The next goes to k as well, or
        // to the one after it
        var best = new (int Same, int Off)[to.Length, from.Length];
        for (var i = 0; i < to.Length; i++)
        {
            for (var k = 0; k < from.Length; k++)
            {
                var before = (i, k) switch
                {
                    (0, 0) => default,
                    (0, _) => Impossible,
                    (_, 0) => best[i - 1, 0],
                    _ => Better(best[i - 1, k], best[i - 1, k - 1]),
                };
                var same = from[k].IsSameAs(to[i]) ? 1 : 0;
                best[i, k] = (before.Same + same, before.Off - Math.Abs(k - even[i]));
            }
        }

        var partners = new int[to.Length];
        partners[^1] = from.Length - 1;
        for (var i = to.Length - 1; i > 0; i--)
        {
            var k = partners[i];
            partners[i - 1] = k > 0 && best[i - 1, k - 1].CompareTo(best[i - 1, k]) > 0 ? k - 1 : k;
        }

        return from.Select((it, k) => (new[] { it }, to.Where((_, i) => partners[i] == k).ToArray()));

        static (int Same, int Off) Better((int Same, int Off) one, (int Same, int Off) other) =>
            one.CompareTo(other) >= 0 ? one : other;
    }

    // far below anything that can be reached, and far above where an int ends
    private static (int Same, int Off) Impossible => (int.MinValue / 2, 0);

    /// <summary>A thing with what is in it.</summary>
    /// <param name="Leaves">What comes and goes by itself.</param>
    /// <param name="Kinds">Those of all of them.</param>
    /// <param name="Letters">What all of them say.</param>
    /// <param name="Shapes">What is not a letter, with the number of its corners.</param>
    /// <param name="Parts">Its members and labels, or none for a leaf.</param>
    private sealed record Tree(
        Drawable[] Leaves, IReadOnlySet<Kind> Kinds, object[] Letters, (Type, int)[] Shapes, Tree[] Parts)
    {
        /// <summary>Whether both say the same or, if neither says anything, have the same shapes.</summary>
        public bool IsSameAs(Tree other) => Letters.SequenceEqual(other.Letters)
            && (Letters.Length > 0 || Shapes.SequenceEqual(other.Shapes));
    }
}
