using Covary.Animate.Morphing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// Which members of one group turn into which of another. If one has fewer, those of the other are dealt out over them
/// in order.
/// </summary>
internal static class Pairing
{
    /// <summary>
    /// Pairs members with members, until there is only one thing left on a side. The pieces of a formula stay
    /// together, as their letters say which word goes where.
    /// </summary>
    /// <param name="first">What goes.</param>
    /// <param name="second">What comes.</param>
    /// <param name="leaves">What is there of the first. Some members may not have come in yet, or be gone.</param>
    public static IEnumerable<(Drawable[] From, Drawable[] To)> Of(
        Drawable first, Drawable second, IReadOnlySet<Drawable> leaves)
    {
        return Pair([first], [second]);

        IEnumerable<(Drawable[] From, Drawable[] To)> Pair(Drawable[] from, Drawable[] to)
        {
            Drawable[] mine = [.. from.SelectMany(it => it.Contents.Leaves).Where(leaves.Contains)];
            Drawable[] its = [.. to.SelectMany(it => it.Contents.Leaves)];
            if (mine.Concat(its).All(leaf => leaf is Text or Part)) return [(mine, its)];

            // one card into a row of them: only the row is taken apart, so that the card goes to each
            var (some, others) = (MembersOf(from), MembersOf(to));
            var (isRow, isOtherRow) = (IsRow(some), IsRow(others));
            if (isRow != isOtherRow) return Pair(isRow ? some[0] : from, isOtherRow ? others[0] : to);

            // then its picture goes to the pictures of all, and its words to all words
            if ((from.Length == 1 || to.Length == 1)
                && some.Concat(others).Select(members => members.Length).Distinct().ToArray() is [> 0 and var count])
            {
                return Enumerable.Range(0, count).SelectMany(
                    k => Pair([.. some.Select(members => members[k])], [.. others.Select(members => members[k])]));
            }

            // otherwise a single group is taken apart, until there is none
            if (some is not [{ Length: > 0 }] && others is not [{ Length: > 0 }]) return [(mine, its)];
            if (some is [{ Length: > 0 } only]) from = only;
            if (others is [{ Length: > 0 } single]) to = single;

            return Morph.Share(from, to).SelectMany(both => Pair(both.From, both.To));
        }

        Drawable[][] MembersOf(Drawable[] all) =>
        [
            .. all.Select(it => it is Group group
                ? group.Members.Where(member => member.Contents.Leaves.Any(IsThere)).ToArray()
                : []),
        ];

        // all of the second is there once it has come
        bool IsThere(Drawable leaf) => leaves.Contains(leaf) || !first.Contents.Leaves.Contains(leaf);

        static bool IsRow(Drawable[][] members) =>
            members is [{ Length: > 0 } only] && only.All(member => member is Group);
    }
}
