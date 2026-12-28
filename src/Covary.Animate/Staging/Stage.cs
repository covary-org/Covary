using Covary.Animate.Scheduling;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>What everything of one scene shares: its time, its animations, its theme, and who is on it.</summary>
internal sealed class Stage
{
    // whatever has come in at least once
    private readonly HashSet<Drawable> _everyone = [];
    private int _arrivals;

    public Stage(Theme theme)
    {
        Theme = theme;
        Animator = new Animator(Clock);
    }

    public Theme Theme { get; }

    public Clock Clock { get; } = new();

    public Animator Animator { get; }

    /// <summary>
    /// What is on the scene now, in the order it is drawn: by layer, and within a layer by when it came in.
    /// </summary>
    public IReadOnlyList<Drawable> Shown =>
    [
        .. _everyone
            .Select(drawable => (Drawable: drawable, Appearance: drawable.Presence.Now))
            .Where(it => it.Appearance.IsThere)
            .OrderBy(it => it.Drawable.Layer)
            .ThenBy(it => it.Appearance.Arrival)
            .Select(it => it.Drawable)
    ];

    /// <summary>Notes that something comes in at a time, perhaps not for the first time.</summary>
    public Arrival Welcome(Drawable drawable, Moment time)
    {
        _everyone.Add(drawable);

        return new Arrival(time, _arrivals++);
    }
}
