namespace Covary.Animate.Following;

/// <summary>
/// Which things have to be placed before which. Nothing may follow itself, not even through others: with a beside b and
/// b beside a, neither would have a place.
/// </summary>
internal static class FollowingOrder
{
    /// <summary>Throws if a thing cannot be put beside a target.</summary>
    public static void CheckCanFollow(Drawable thing, Drawable target)
    {
        if (thing == target)
            throw new ArgumentException($"The {thing.Description} cannot be put beside itself", nameof(target));
        if (IsPlacedBy(target, thing))
        {
            throw new ArgumentException(
                $"The {target.Description} goes where the {thing.Description} goes, so that cannot follow it as well",
                nameof(target));
        }

        // such an arrow would stay behind, and there is no one box to put beside the target
        var stays = thing.Leaves.FirstOrDefault(
            it => it.Placement.Followed.SelectMany(other => other.Leaves).Any(other => !IsPlacedBy(other, thing)));
        if (stays is not null && stays != thing)
        {
            throw new ArgumentException(
                $"The {stays.Description} is in the {thing.Description} and follows something outside of it, so they "
                + "cannot be put beside anything together",
                nameof(thing));
        }
    }

    /// <summary>Whether a thing, or a member of it, goes where another goes.</summary>
    private static bool IsPlacedBy(Drawable thing, Drawable other)
    {
        var seen = new HashSet<Drawable>();
        var waiting = new Stack<Drawable>(thing.Leaves);
        while (waiting.TryPop(out var it))
        {
            if (it == other) return true;
            if (!seen.Add(it)) continue;

            // what follows others goes nowhere with its group or its plane
            var followed = it.Placement.Followed.SelectMany(source => source.Leaves).ToArray();
            foreach (var source in followed.Length > 0 ? followed : it.Surroundings.Carriers.Skip(1).Take(1))
                waiting.Push(source);
        }

        return false;
    }
}
