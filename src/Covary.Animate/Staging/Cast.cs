using Covary.Animate.Shapes;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// Who is on one scene, and who comes and goes. When a group or a plane does, this knows whom that concerns. Whether
/// one thing is there is decided by its <see cref="Presence"/>.
/// </summary>
internal sealed class Cast(Clock clock)
{
    // whatever has come in at least once. Of a group, its members are in it, and the
    // group itself only if it has none
    private readonly HashSet<Drawable> _everyone = [];
    private int _arrivals;

    // when each was last told to go with all that is in it or on it. A group has no Presence that could say so
    private readonly Dictionary<Drawable, Timing> _departures = [];

    /// <summary>
    /// Who is there now, by when each came in. It has the members of a group one by one, so making a group changes
    /// nothing.
    /// </summary>
    public IEnumerable<Drawable> ByArrival => _everyone
        .Select(drawable => (Drawable: drawable, Appearance: drawable.Presence.Now))
        .Where(it => it.Appearance.IsThere)
        .OrderBy(it => it.Appearance.Arrival)
        .Select(it => it.Drawable);

    /// <summary>The same from the back to the front: by layer, and within a layer by when each came in.</summary>
    public IReadOnlyList<Drawable> Everyone => [.. ByArrival.OrderBy(drawable => drawable.Surroundings.LayerOnScene)];

    /// <summary>The same without what goes away with a plane that is there, and with groups for members.</summary>
    public IReadOnlyList<Drawable> Shown =>
    [
        .. Everyone
            .Where(drawable => !drawable.Surroundings.Carriers.Skip(1).Any(carrier => carrier.Presence.Now.IsThere))
            .Select(drawable => drawable.Surroundings.OutermostGroup)
            .Distinct()
    ];

    /// <summary>
    /// Lets things come in, of which none is a group with members. See <see cref="Contents.WithLabels"/> for all that
    /// comes with one.
    /// </summary>
    public void Enter(IEnumerable<Drawable> drawables, Func<Appearance, double, Appearance> partly, Timing timing)
    {
        foreach (var drawable in drawables)
        {
            if (drawable.IsForOnePicture)
            {
                throw new InvalidOperationException(
                    $"The {drawable.Description} was made in a function that draws, and is gone after that. Make it in "
                    + "the script");
            }

            drawable.Presence.Enter(partly, _arrivals++, timing);
            _everyone.Add(drawable);
        }
    }

    /// <summary>Shows things at once, at the time that the script has reached.</summary>
    public void Show(IReadOnlyList<Drawable> drawables)
    {
        Enter(drawables, Appearance.AtOnce, Timing.Jump(clock.Reached));
        CheckCarriersStay(drawables, clock.Reached);
    }

    /// <summary>Makes a thing a label of something, and shows it if that is there.</summary>
    public void AddLabel(Drawable owner, Drawable label)
    {
        if (owner.Contents.Leaves.Any(it => it.Presence.IsStillToCome(clock.Reached)))
        {
            throw new InvalidOperationException(
                $"The {owner.Description} has been told to come in already, and will do so without this label. Write "
                + "the label first");
        }

        owner.Surroundings.Add(label);
        if (IsThere(owner, clock.Reached)) Show([label]);
    }

    /// <summary>
    /// Throws if something came in on a plane or in a group that is about to go. That has taken along what was there
    /// when it was told to, so this would stay behind. A label also needs its owner to be there.
    /// </summary>
    public void CheckCarriersStay(IEnumerable<Drawable> drawables, Moment arrival)
    {
        foreach (var drawable in drawables)
        {
            if (drawable.Surroundings.Owner is { } owner && !IsThere(owner, arrival))
            {
                throw new InvalidOperationException(
                    $"The {drawable.Description} is a label of something that is not on the scene at {arrival}, and "
                    + "comes in with that. NextTo is for words that come by themselves");
            }
        }

        foreach (var drawable in drawables)
        {
            foreach (var carrier in drawable.Surroundings.Carriers.Skip(1))
            {
                if (_departures.TryGetValue(carrier, out var departure)
                    && drawable.Presence.StaysPast(departure.End))
                {
                    throw new InvalidOperationException(
                        $"The {carrier.Description} goes {departure} and was to take along all that is in it or on "
                        + $"it, so the {drawable.Description} cannot come in at {arrival}. Write that first");
                }
            }
        }
    }

    /// <summary>Lets a thing go with everything that is in it or on it.</summary>
    public void Leave(Drawable drawable, Func<Appearance, double, Appearance> partly, Timing timing)
    {
        CheckThere(drawable, timing.Start, "go");
        var isGoing = _departures.TryGetValue(drawable, out var before) && before.End > timing.Start;
        _departures[drawable] = timing;

        // what has been told to go by itself does so in its own way
        Drawable[] all = [.. FindIn(drawable)];
        var there = all.Where(it => it.Presence.IsThereAt(timing.Start));
        Drawable[] leaving =
            [.. there.Where(it => it == drawable || it.Presence.LeavingAfter(timing.Start) is null)];

        // if all of them do, there is nothing left for this. That is only meant if it is written beside them
        if (leaving.Length == 0 && (isGoing || !there.All(it => IsToldBeside(it, timing))))
        {
            throw new InvalidOperationException(
                $"Everything in the {drawable.Description} is going already at {timing.Start}");
        }

        foreach (var it in leaving) it.Presence.Leave(partly, timing);
        if (all.FirstOrDefault(it => it.Presence.StaysPast(timing.End) && !CanOutlast(drawable, it, timing))
            is { } stays)
        {
            throw new InvalidOperationException(
                $"The {drawable.Description} goes {timing} with everything in it or on it, but the "
                + $"{stays.Description} has been told to be there longer. Let it go by then as well");
        }
    }

    /// <summary>Takes things away at once, with everything that is in them or on them.</summary>
    public void Remove(IReadOnlyList<Drawable> drawables, Moment time)
    {
        // all are checked first, because one may go with another
        foreach (var drawable in drawables) CheckThere(drawable, time, "go");

        Drawable[] leaving = [.. drawables.SelectMany(drawable => FindThere(drawable, time)).Distinct()];
        foreach (var it in leaving) it.Presence.Leave(Appearance.AtOnce, Timing.Jump(time));
    }

    /// <summary>Throws if neither a thing nor anything in it or on it is on the scene.</summary>
    /// <param name="drawable">The thing.</param>
    /// <param name="time">The time to look at.</param>
    /// <param name="what">What was going to happen to it, such as move.</param>
    public void CheckThere(Drawable drawable, Moment time, string what)
    {
        if (IsAnythingThere(drawable, time)) return;

        var reason = _everyone.Any(it => it.Surroundings.Carriers.Contains(drawable) && it.Presence.HasGoneBy(time))
            ? "It has gone by then"
            : "Add it first, or bring it in with Draw, FadeIn or Grow";
        throw new InvalidOperationException(
            $"The {drawable.Description} is not on the scene at {time}, so it cannot {what}. {reason}");
    }

    /// <summary>Whether a thing is on the scene at a time, or something in it or on it.</summary>
    public bool IsAnythingThere(Drawable drawable, Moment time) =>
        drawable.Presence.IsThereAt(time) || FindThere(drawable, time).Any();

    /// <summary>Whether a thing begins to go in the same Play as something else, and at the same moment.</summary>
    private static bool IsToldBeside(Drawable drawable, Timing other) =>
        drawable.Presence.LeavingAfter(other.Start) is { } its && its.IsInPlayOf(other) && its.Start == other.Start;

    /// <summary>
    /// Whether something may be there for longer than what it is in. In a group it may, if both begin side by side, but
    /// not on a plane that goes first, or as the label of something that does.
    /// </summary>
    private static bool CanOutlast(Drawable group, Drawable member, Timing timing)
    {
        if (group is not Group || !IsToldBeside(member, timing)) return false;
        var end = member.Presence.LeavingAfter(timing.Start)?.End;

        return member.Surroundings.Carriers.Skip(1)
            .TakeWhile(carrier => carrier != group)
            .All(carrier => carrier.Presence.LeavingAfter(timing.Start) is not { } its || its.End >= end);
    }

    // its labels do not count
    private static bool IsThere(Drawable drawable, Moment time) =>
        drawable.Contents.Leaves.Any(it => it.Presence.IsThereAt(time));

    private IEnumerable<Drawable> FindThere(Drawable drawable, Moment time) =>
        FindIn(drawable).Where(it => it.Presence.IsThereAt(time));

    /// <summary>All that has ever come in or been told to, and goes along with a thing.</summary>
    private IEnumerable<Drawable> FindIn(Drawable drawable) =>
        _everyone.Where(it => it.Surroundings.Carriers.Contains(drawable));
}
