using Covary.Animate.Scheduling;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// What everything of one scene shares: its time, its animations, its theme, its camera, and who is on it. When a group
/// or a plane comes or goes, this knows whom that concerns.
/// </summary>
internal sealed class Stage
{
    // whatever has come in at least once. Groups are not in it, only their members
    private readonly HashSet<Drawable> _everyone = [];
    private int _arrivals;

    public Stage(Theme theme, double width, double height)
    {
        Theme = theme;
        Animator = new Animator(Clock);
        Memory = new ShortMemory(Clock);
        Camera = new Camera(this, width, height);
    }

    public Theme Theme { get; }

    public Clock Clock { get; } = new();

    public Animator Animator { get; }

    public ShortMemory Memory { get; }

    public Camera Camera { get; }

    /// <summary>
    /// What there is to draw now, in that order: by layer, and within a layer by when it came in. It has the members of
    /// a group one by one, so making a group changes nothing.
    /// </summary>
    public IReadOnlyList<Drawable> Everyone =>
    [
        .. _everyone
            .Select(drawable => (Drawable: drawable, Appearance: drawable.Presence.Now))
            .Where(it => it.Appearance.IsThere)
            .OrderBy(it => it.Drawable.Surroundings.LayerOnCanvas)
            .ThenBy(it => it.Appearance.Arrival)
            .Select(it => it.Drawable)
    ];

    /// <summary>The same without what goes away with a plane that is there, and with groups for members.</summary>
    public IReadOnlyList<Drawable> Shown =>
    [
        .. Everyone
            .Where(drawable => !drawable.Surroundings.Carriers.Skip(1).Any(carrier => carrier.Presence.Now.IsThere))
            .Select(drawable => drawable.Surroundings.OutermostGroup)
            .Distinct()
    ];

    /// <summary>
    /// Lets things come in, of which none is a group. See <see cref="Drawable.WithLabels"/> for all that comes with
    /// one.
    /// </summary>
    public void Enter(IEnumerable<Drawable> drawables, Func<Appearance, double, Appearance> partly, Timing timing)
    {
        foreach (var drawable in drawables)
        {
            drawable.Presence.Enter(partly, _arrivals++, timing);
            _everyone.Add(drawable);
        }
    }

    /// <summary>Shows things at once, at the time that the script has reached.</summary>
    public void Show(IReadOnlyList<Drawable> drawables)
    {
        Enter(drawables, (full, _) => full, Timing.Jump(Clock.Reached));
        CheckCarriersStay(drawables, Clock.Reached);
    }

    /// <summary>Makes a text a label of something, and shows it if that is there.</summary>
    public void AddLabel(Drawable owner, Text label)
    {
        if (owner.Leaves.Any(it => it.Presence.ComesAfter(Clock.Reached)))
        {
            throw new InvalidOperationException(
                $"The {owner.Description} has been told to come in later, and will do so without this label. Write the "
                + "label first");
        }

        owner.Surroundings.Add(label);
        if (IsThere(owner, Clock.Reached)) Show([label]);
    }

    /// <summary>
    /// Throws if something came in on a plane that is about to go. The plane has taken along what was there when it was
    /// told to, so this would stay behind. A label also needs its owner to be there.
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

        foreach (var carrier in drawables.SelectMany(drawable => drawable.Surroundings.Carriers.Skip(1)))
        {
            if (carrier.Presence.LeavingAfter(arrival) is { } leaving)
            {
                throw new InvalidOperationException(
                    $"The {carrier.Description} goes {leaving} and takes along what is on it, so nothing can come in "
                    + $"on it at {arrival}");
            }
        }
    }

    /// <summary>Lets a thing go with everything that is in it or on it.</summary>
    public void Leave(Drawable drawable, Func<Appearance, double, Appearance> partly, Timing timing)
    {
        CheckThere(drawable, timing.Start, "go");

        // what has been told to go by itself does so in its own way
        Drawable[] leaving =
        [
            .. FindThere(drawable, timing.Start)
                .Where(it => it == drawable || it.Presence.LeavingAfter(timing.Start) is null)
        ];
        if (leaving.Length == 0)
        {
            throw new InvalidOperationException(
                $"Everything in the {drawable.Description} is going already at {timing.Start}");
        }

        foreach (var it in leaving) it.Presence.Leave(partly, timing);
    }

    /// <summary>Takes things away at once, with everything that is in them or on them.</summary>
    public void Remove(IReadOnlyList<Drawable> drawables, Moment time)
    {
        // all are checked first, because one may go with another
        foreach (var drawable in drawables) CheckThere(drawable, time, "go");

        Drawable[] leaving = [.. drawables.SelectMany(drawable => FindThere(drawable, time)).Distinct()];
        foreach (var it in leaving) it.Presence.Leave((full, _) => full, Timing.Jump(time));
    }

    /// <summary>Throws if neither a thing nor anything in it or on it is on the scene.</summary>
    /// <param name="drawable">The thing.</param>
    /// <param name="time">The time to look at.</param>
    /// <param name="what">What was going to happen to it, such as move.</param>
    public void CheckThere(Drawable drawable, Moment time, string what)
    {
        if (FindThere(drawable, time).Any()) return;

        var reason = _everyone.Any(it => it.Surroundings.Carriers.Contains(drawable) && it.Presence.HasGoneBy(time))
            ? "It has gone by then"
            : "Add it first, or bring it in with Draw, FadeIn or Grow";
        throw new InvalidOperationException(
            $"The {drawable.Description} is not on the scene at {time}, so it cannot {what}. {reason}");
    }

    // its labels do not count
    private static bool IsThere(Drawable drawable, Moment time) =>
        drawable.Leaves.Any(it => it.Presence.IsThereAt(time));

    private IEnumerable<Drawable> FindThere(Drawable drawable, Moment time) =>
        _everyone.Where(it => it.Surroundings.Carriers.Contains(drawable) && it.Presence.IsThereAt(time));
}
