using Covary.Animate.Following;
using Covary.Animate.Shapes;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// Who is on one scene, and who comes and goes. When a group or a plane does, this knows whom that concerns. Whether
/// one thing is there is decided by its <see cref="Presence"/>.
/// </summary>
internal sealed class Cast(Clock clock)
{
    // whatever has come in at least once. A group is only in it if it has no members, which are in it otherwise
    private readonly HashSet<Drawable> _everyone = [];
    private int _arrivals;

    // when each label came in that was made for something on the scene
    private readonly Dictionary<Drawable, Moment> _shownWithOwner = [];

    private readonly Departures _departures = new();

    // what was set on each thing that had turned into another one by then, for a message
    private readonly Dictionary<Drawable, string> _setInVain = [];

    /// <summary>
    /// Who is there now, by when each came in. It has the members of a group one by one, so making a group changes
    /// nothing.
    /// </summary>
    public IEnumerable<Drawable> ByArrival => _everyone
        .Select(drawable => (Drawable: drawable, Appearance: drawable.Presence.Now))
        .Where(it => it.Appearance.IsThere)
        .OrderBy(it => it.Appearance.Arrival.Place)
        .Select(it => it.Drawable);

    /// <summary>
    /// Who is there now, from the back to the front: by layer, and within a layer by when each came in.
    /// </summary>
    public IReadOnlyList<Drawable> Everyone => [.. ByArrival.OrderBy(drawable => drawable.Surroundings.LayerOnScene)];

    /// <summary>
    /// What a script would say is there: groups and not their members, and nothing that goes away with a plane.
    /// </summary>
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
        foreach (var drawable in drawables) Enter(drawable, partly, new Rank(timing.Start, _arrivals++), timing);
    }

    /// <summary>
    /// Lets some things go and another come, with something between them on the way. The second takes the place of the
    /// first from the back to the front, so nothing jumps to the top. What is on a plane of the first fades.
    /// </summary>
    public void TurnInto(IReadOnlyList<Drawable> first, Drawable second, Timing timing)
    {
        foreach (var one in first) CheckThere(one, timing.Start, "turn into anything");

        // what has been told to go by itself does so in its own way
        var turning = first.SelectMany(one => one.Contents.WithLabels).Where(IsThereToStay).ToHashSet();
        Drawable[] coming = [.. second.Contents.WithLabels];
        var transformation = new Transformation(
            second.Stage, first, second, turning.Concat(coming).ToHashSet(), timing);

        // of several things it takes the place at the back, as others may lie on them, such as the words of cards. What
        // is on a plane is never behind that
        var (oldLabels, labels) = (first.SelectMany(LabelsOf).ToHashSet(), LabelsOf(second).ToHashSet());
        var own = first.Select(one => FindTop(one.Contents.Leaves.Where(turning.Contains))).Min();
        var planes = second.Contents.Leaves.SelectMany(it => it.Surroundings.Carriers.Skip(1));
        var rank = new[] { own, FindTop(planes) }.Max() ?? new Rank(timing.Start, _arrivals++);
        var rankOfLabels = FindTop(oldLabels) is { } top && top.CompareTo(rank) > 0 ? top : rank;

        foreach (var one in first)
            Leave(one, it => turning.Contains(it) ? transformation.Hide : Appearance.FadePart, timing, second);
        foreach (var (k, it) in coming.Index())
        {
            var place = new Rank(timing.Start, k, Within: labels.Contains(it) ? rankOfLabels : rank);
            Enter(it, transformation.Show, place, timing);
        }

        static IEnumerable<Drawable> LabelsOf(Drawable drawable) => drawable.Contents.Labels;

        bool IsThereToStay(Drawable it) =>
            it.Presence.IsThereAt(timing.Start) && it.Presence.LeavingAfter(timing.Start) is null;

        Rank? FindTop(IEnumerable<Drawable> drawables) => drawables
            .Where(it => it.Presence.IsThereAt(timing.Start))
            .Select(it => it.Presence.RankAt(timing.Start)).Max();
    }

    /// <summary>Shows things at once, at the time that the script has reached.</summary>
    public void Show(IReadOnlyList<Drawable> drawables)
    {
        Enter(drawables, Appearance.AtOnce, Timing.Jump(clock.Reached));
        CheckCarriersStay(drawables, clock.Reached);
    }

    /// <summary>Shows a copy of something at once, right on top of that.</summary>
    /// <param name="original">What it is a copy of.</param>
    /// <param name="copy">The copy, with everything in it.</param>
    /// <param name="drawables">What is there of the copy, in the order of the original.</param>
    public void ShowCopy(Drawable original, Drawable copy, IReadOnlyList<Drawable> drawables)
    {
        var top = original.Contents.WithLabels
            .Select(it => it.Presence.Now)
            .Where(it => it.IsThere)
            .Max(it => it.Arrival.Place)!;
        var origin = new Origin(original, copy, top);
        foreach (var it in drawables)
            Enter(it, Appearance.AtOnce, new Rank(clock.Reached, _arrivals++), Timing.Jump(clock.Reached), origin);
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
        if (!IsThere(owner, clock.Reached)) return;

        Show([label]);
        _shownWithOwner[label] = clock.Reached;
    }

    /// <summary>
    /// Takes back that a label has come in because its owner was there, if no time has passed since. It is told to come
    /// in by itself now, and nobody has seen it yet.
    /// </summary>
    public void TakeBackLabel(Drawable label)
    {
        if (_shownWithOwner.Remove(label, out var time) && time == clock.Reached) label.Presence.TakeBack(time);
    }

    /// <summary>
    /// Throws if a text comes or goes, or has been told to come. Words that are taken out of it now would do neither.
    /// </summary>
    public void CheckCanTakeWords(Drawable text)
    {
        if (text.Presence.IsStillToCome(clock.Reached) || text.Presence.Now is { IsThere: true, IsInFull: false })
        {
            throw new InvalidOperationException(
                $"The {text.Description} has been told to come or to go already, and will do so without its words as "
                + "a thing of their own. Take them before or after that");
        }
    }

    /// <summary>
    /// Shows some words of a text as a thing of their own from now on, in the place of the text from the back to the
    /// front, if that is there.
    /// </summary>
    public void AddWords(Drawable text, Drawable words)
    {
        if (text.Presence.Now is not { IsThere: true } now) return;

        var rank = new Rank(clock.Reached, _arrivals++, Within: now.Arrival.Rank);
        Enter(words, Appearance.AtOnce, rank, Timing.Jump(clock.Reached));
        CheckCarriersStay([words], clock.Reached);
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

        FollowingOrder.CheckLeaders(drawables, arrival);

        foreach (var drawable in drawables)
        {
            foreach (var carrier in drawable.Surroundings.Carriers.Skip(1))
            {
                if (_departures.Of(carrier) is { } departure && drawable.Presence.StaysPast(departure.End))
                {
                    throw new InvalidOperationException(
                        $"The {carrier.Description} goes {departure} and was to take along all that is in it or on "
                        + $"it, so the {drawable.Description} cannot come in at {arrival}. Write that first");
                }
            }
        }
    }

    /// <summary>Lets a thing go with everything that is in it or on it.</summary>
    public void Leave(Drawable drawable, Func<Appearance, double, Appearance> partly, Timing timing) =>
        Leave(drawable, _ => partly, timing, successor: null);

    private void Leave(
        Drawable drawable,
        Func<Drawable, Func<Appearance, double, Appearance>> partlyOf,
        Timing timing,
        Drawable? successor)
    {
        CheckThere(drawable, timing.Start, "go");
        var isGoing = _departures.Of(drawable)?.End > timing.Start;
        _departures.Note(drawable, timing, successor);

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

        foreach (var it in leaving) it.Presence.Leave(partlyOf(it), timing);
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

    /// <summary>
    /// Notes that the script sets something on a thing. If that has turned into another one, it is not seen unless it
    /// comes back.
    /// </summary>
    public void NoteSet(Drawable drawable, string property)
    {
        if (DescribeSuccessor(drawable, clock.Reached) is { } successor
            && !drawable.Contents.Leaves.Any(it => it.Presence.IsStillToCome(clock.Reached)))
        {
            _setInVain[drawable] =
                $"{property} was set at {clock.Reached}, but the {drawable.Description} had {successor}";
        }
    }

    /// <summary>Notes that something has been made of a thing that is not there, such as a copy.</summary>
    public void NoteUse(Drawable drawable) => _setInVain.Remove(drawable);

    /// <summary>Throws if something was set on a thing that has turned into another one and is not back.</summary>
    public void CheckNothingIsSetInVain()
    {
        if (_setInVain.Count > 0) throw new InvalidOperationException(_setInVain.Values.First());
    }

    /// <summary>Throws if neither a thing nor anything in it or on it is on the scene.</summary>
    /// <param name="drawable">The thing.</param>
    /// <param name="time">The time to look at.</param>
    /// <param name="what">What was going to happen to it, such as move.</param>
    public void CheckThere(Drawable drawable, Moment time, string what)
    {
        if (IsAnythingThere(drawable, time)) return;

        var reason = _everyone.Any(it => it.Surroundings.Carriers.Contains(drawable) && it.Presence.HasGoneBy(time))
            ? $"It {_departures.DescribeSuccessor(drawable, time) ?? "has gone by then"}"
            : "Add it first, or bring it in with Draw, FadeIn or Grow";
        throw new InvalidOperationException(
            $"The {drawable.Description} is not on the scene at {time}, so it cannot {what}. {reason}");
    }

    /// <summary>
    /// What to use in place of something that has turned into another thing by a time, for messages: turned into the
    /// Circle at (1, 2) at 3 s. Null if it has not, or if it is back.
    /// </summary>
    public string? DescribeSuccessor(Drawable drawable, Moment time) =>
        _departures.DescribeSuccessor(drawable, time) is { } successor && !IsAnythingThere(drawable, time)
            ? successor
            : null;

    /// <summary>Throws if anything on the scene follows one of some things that have turned into another one.</summary>
    public void CheckNothingFollows(IReadOnlyList<Drawable> gone, Moment time)
    {
        if (gone.Any(it => it.Followers.Any))
            FollowingOrder.CheckLeaders(_everyone.Where(it => it.Presence.IsThereAt(time)), time);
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

    private void Enter(
        Drawable drawable,
        Func<Appearance, double, Appearance> partly,
        Rank rank,
        Timing timing,
        Origin? origin = null)
    {
        if (drawable.IsForOnePicture)
        {
            throw new InvalidOperationException(
                $"The {drawable.Description} was made in a function that draws, and is gone after that. Make it in the "
                + "script");
        }

        drawable.Presence.Enter(partly, rank, timing, origin);
        _everyone.Add(drawable);
        foreach (var carrier in drawable.Surroundings.Carriers) NoteUse(carrier);
    }

    private IEnumerable<Drawable> FindThere(Drawable drawable, Moment time) =>
        FindIn(drawable).Where(it => it.Presence.IsThereAt(time));

    /// <summary>All that has ever come in or been told to, and goes along with a thing.</summary>
    private IEnumerable<Drawable> FindIn(Drawable drawable) =>
        _everyone.Where(it => it.Surroundings.Carriers.Contains(drawable));
}
