using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// When each thing was last told to go with all that is in it or on it, and what it turned into if it did. A group has
/// no <see cref="Presence"/> that could say so.
/// </summary>
internal sealed class Departures
{
    private readonly Dictionary<Drawable, (Timing Timing, string? Successor)> _latest = [];

    /// <param name="drawable">What goes.</param>
    /// <param name="timing">When it does.</param>
    /// <param name="successor">What it turns into, or null.</param>
    public void Note(Drawable drawable, Timing timing, Drawable? successor) =>
        _latest[drawable] = (timing, successor?.Description);

    /// <summary>When it goes or went, or null if the script has not said so.</summary>
    public Timing? Of(Drawable drawable) => _latest.TryGetValue(drawable, out var latest) ? latest.Timing : null;

    /// <summary>
    /// What to use in place of something that is gone at a time, for messages: it turned into the Circle at (1, 2) at
    /// 3 s. Null if neither it nor anything that it was in or on had turned into another by then.
    /// </summary>
    public string? DescribeSuccessor(Drawable drawable, Moment time)
    {
        foreach (var carrier in drawable.Surroundings.Carriers)
        {
            if (_latest.TryGetValue(carrier, out var latest) && latest.Timing.End <= time)
            {
                return latest.Successor is { } successor
                    ? $"turned into the {successor} at {latest.Timing.End}, so use that one"
                    : null;
            }
        }

        return null;
    }
}
