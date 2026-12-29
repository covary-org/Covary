using Covary.Animate.Morphing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// Which members of one group turn into which of another. If one has fewer, those of the other are dealt out over them
/// in order.
/// </summary>
internal static class Pairing
{
    /// <summary>Pairs members with members, until there is only one thing left on a side.</summary>
    public static IEnumerable<(Drawable[] From, Drawable[] To)> Of(
        Drawable[] from, Drawable[] to, IReadOnlySet<Drawable> leaves)
    {
        // some members may not have come in yet, or be gone already
        Drawable[][] mine = [.. from.Select(it => MembersOf(it, leaves.Contains))];
        Drawable[][] its = [.. to.Select(it => MembersOf(it, _ => true))];
        var count = mine.Concat(its).Select(members => members.Length).Distinct().ToArray();

        // one card into three: its picture goes to the pictures of all three, and its words to all words
        if ((from.Length == 1 || to.Length == 1) && count is [> 0 and var same])
        {
            return Enumerable.Range(0, same).SelectMany(k => Of(
                [.. mine.Select(members => members[k])], [.. its.Select(members => members[k])], leaves));
        }

        if (from.Length == 1 && mine[0].Length > 0) from = mine[0];
        if (to.Length == 1 && its[0].Length > 0) to = its[0];
        if (from.Length > 1 && to.Length > 1)
            return Morph.Share(from, to).SelectMany(both => Of(both.From, both.To, leaves));

        return
        [
            ([.. from.SelectMany(it => it.Contents.Leaves).Where(leaves.Contains)],
                [.. to.SelectMany(it => it.Contents.Leaves)]),
        ];

        static Drawable[] MembersOf(Drawable drawable, Func<Drawable, bool> isWanted) => drawable is Group group
            ? [.. group.Members.Where(member => member.Contents.Leaves.Any(isWanted))]
            : [];
    }
}
