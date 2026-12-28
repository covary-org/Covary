namespace Covary.Animate.Following;

/// <summary>
/// Which things have to be placed before which. Nothing may follow itself, not even through others: with a beside b and
/// b beside a, neither would have a place.
/// </summary>
/// <param name="leader">The one that others may go along with.</param>
internal sealed class FollowingOrder(Drawable leader)
{
    // what has been found out, so that many things in a row do not each go through all those before them
    private readonly Dictionary<Drawable, bool> _goesAlong = new() { [leader] = true };

    /// <summary>Throws if a thing cannot be put beside a target.</summary>
    public static void CheckCanFollow(Drawable thing, Drawable target)
    {
        if (thing == target)
            throw new ArgumentException($"The {thing.Description} cannot be put beside itself", nameof(target));

        var order = new FollowingOrder(thing);
        if (target.Contents.Leaves.Any(order.GoesAlong))
        {
            throw new ArgumentException(
                $"The {target.Description} goes where the {thing.Description} goes, so that cannot follow it as well",
                nameof(target));
        }

        // such an arrow would stay behind, and there is no one box to put beside the target
        if (order.FindOneThatStays() is { } stays && stays != thing)
        {
            throw new ArgumentException(
                $"The {stays.Description} is in the {thing.Description} and follows something outside of it, so they "
                + "cannot be put beside anything together",
                nameof(thing));
        }
    }

    /// <summary>
    /// What stays behind when a thing goes somewhere, because it follows something else: the thing or a member of it.
    /// </summary>
    public static Drawable? FindOneThatStays(Drawable thing) => new FollowingOrder(thing).FindOneThatStays();

    private Drawable? FindOneThatStays() => leader.Contents.Leaves.FirstOrDefault(
        it => it.Placement.Followed.SelectMany(other => other.Contents.Leaves).Any(other => !GoesAlong(other)));

    /// <summary>Whether a thing goes where the leader goes.</summary>
    private bool GoesAlong(Drawable thing)
    {
        if (_goesAlong.TryGetValue(thing, out var known)) return known;

        // what follows others goes nowhere with its group or its plane
        var followed = thing.Placement.Followed.SelectMany(source => source.Contents.Leaves).ToArray();
        var before = followed.Length > 0 ? followed : thing.Surroundings.Carriers.Skip(1).Take(1);

        return _goesAlong[thing] = before.Any(GoesAlong);
    }
}
