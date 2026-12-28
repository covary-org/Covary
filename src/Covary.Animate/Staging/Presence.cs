using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// Whether one thing is on the scene, at any time. This alone decides it, and refuses to let it come in twice, or go
/// when it is not there.
/// </summary>
internal sealed class Presence(Drawable drawable, Stage stage, Properties properties)
{
    private readonly Track<Appearance> _appearance =
        properties.Add("Appearance", Appearance.Gone, (_, to, _) => to, Appearance.Check);

    // the start of the last coming or going, or null if there was none
    private Moment? _latest;

    public Appearance Now => _appearance.Now;

    /// <summary>Lets it come in.</summary>
    /// <param name="partly">What it looks like in full goes in, and what it looks like at a fraction comes out.</param>
    /// <param name="timing">When it comes, and how fast.</param>
    public void Enter(Func<Appearance, double, Appearance> partly, Timing timing)
    {
        CheckTiming(timing);
        if (_appearance.At(timing.Start).IsThere)
        {
            throw new InvalidOperationException(
                $"{drawable.Description} is on the scene already at {timing.Start}, so it cannot come in again");
        }

        var full = Appearance.InFull(stage.Welcome(drawable, timing.Start));
        _appearance.Change((_, fraction) => partly(full, fraction), timing);
        _latest = timing.Start;
    }

    /// <summary>Lets it go. The same function as for coming in is used backwards.</summary>
    public void Leave(Func<Appearance, double, Appearance> partly, Timing timing)
    {
        CheckTiming(timing);
        CheckThere(timing.Start, "go");

        _appearance.Change((full, fraction) => partly(full, 1 - fraction), timing);
        _appearance.ChangeTo(Appearance.Gone, Timing.Jump(timing.End));
        _latest = timing.Start;
    }

    /// <summary>Throws if it is not on the scene at a time.</summary>
    /// <param name="time">The time to look at.</param>
    /// <param name="what">What was going to happen to it, such as move.</param>
    public void CheckThere(Moment time, string what)
    {
        if (_appearance.At(time).IsThere) return;

        var reason = _latest <= time
            ? "It has gone by then"
            : "Add it first, or bring it in with Draw, FadeIn or Grow";
        throw new InvalidOperationException(
            $"{drawable.Description} is not on the scene at {time}, so it cannot {what}. {reason}");
    }

    private void CheckTiming(Timing timing)
    {
        // otherwise something that is to fade in later could be added now, and would blink when that time comes
        if (timing.Start < _latest)
        {
            throw new InvalidOperationException(
                $"{drawable.Description} already comes or goes at {_latest}, so it cannot do so at {timing.Start}. "
                + "Write what happens first before the rest");
        }

        if (timing.FractionAt(timing.End) < 0.5)
        {
            throw new InvalidOperationException(
                $"{drawable.Description} comes or goes with an easing that ends at 0, so it would end as it began");
        }
    }
}
