using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// Whether one thing is on the scene, at any time. This alone decides it, and refuses to let it come in twice, or go
/// when it is not there. A group with members has no say here: it is there if one of those is.
/// </summary>
internal sealed class Presence(Drawable drawable, Properties properties)
{
    private readonly Track<Appearance> _appearance =
        properties.Add(
            "Appearance", Appearance.Gone, (_, to, _) => to, (it, _) => Appearance.Check(it, properties.Owner));

    // the last time it was told to come or to go, or null if it never was
    private Timing? _latest;

    // the last time it was told to go
    private Timing? _leaving;

    public Appearance Now => _appearance.Now;

    public bool IsThereAt(Moment time) => _appearance.At(time).IsThere;

    /// <summary>Its place from the back to the front. It has to be there at that time.</summary>
    public Rank RankAt(Moment time) => _appearance.At(time).Arrival.Rank;

    /// <summary>Whether it was there before a time, and is not any more.</summary>
    public bool HasGoneBy(Moment time) => _latest?.Start <= time && !IsThereAt(time);

    /// <summary>Whether it has been told to come, and is not there in full at a time.</summary>
    public bool IsStillToCome(Moment time) => _appearance.At(time) is { IsThere: true } appearance
        ? !appearance.IsInFull && LeavingAfter(time) is null
        : _latest?.Start > time;

    /// <summary>Whether it was there before a time, and still is then.</summary>
    public bool StaysPast(Moment time) =>
        _appearance.At(time) is { IsThere: true } appearance && appearance.Arrival.Time < time;

    /// <summary>When it will be gone, if it is there at this time and has been told to go. Otherwise null.</summary>
    public Timing? LeavingAfter(Moment time) => _leaving?.End > time && IsThereAt(time) ? _leaving : null;

    /// <summary>Lets it come in.</summary>
    /// <param name="partly">What it looks like in full goes in, and what it looks like at a fraction comes out.</param>
    /// <param name="rank">Its place from the back to the front.</param>
    /// <param name="timing">When it comes, and how fast.</param>
    /// <param name="origin">What it is a copy of, if it comes in on top of that.</param>
    public void Enter(
        Func<Appearance, double, Appearance> partly, Rank rank, Timing timing, Origin? origin = null)
    {
        CheckTiming(timing);
        if (IsThereAt(timing.Start))
        {
            throw new InvalidOperationException(
                $"The {drawable.Description} is on the scene already at {timing.Start}, so it cannot come in again. "
                + "One of Add, Draw, FadeIn, Grow and TurnInto is enough");
        }

        var full = Appearance.InFull(new Arrival(timing.Start, rank, origin));
        _appearance.Change((_, fraction) => partly(full, fraction), timing);
        _latest = timing;
    }

    /// <summary>For something that has come in at once at this moment, and is to come in another way instead.</summary>
    public void TakeBack(Moment time)
    {
        _appearance.ChangeTo(Appearance.Gone, Timing.Jump(time));
        _latest = null;
    }

    /// <summary>Lets it go, if it is there. The same function as for coming in is used backwards.</summary>
    public void Leave(Func<Appearance, double, Appearance> partly, Timing timing)
    {
        CheckTiming(timing);

        _appearance.Change((full, fraction) => partly(full, 1 - fraction), timing);
        _appearance.ChangeTo(Appearance.Gone, Timing.Jump(timing.End));
        _latest = timing;
        _leaving = timing;
    }

    private void CheckTiming(Timing timing)
    {
        // also if it is over before the other begins. Something that is to fade in later could be added now otherwise,
        // and would blink when that time comes
        if (_latest is { } other && (timing.Start < other.End || other.IsTogetherWith(timing)))
        {
            var advice = timing.Start < other.Start ? ". Write what happens first before the rest" : "";
            throw new InvalidOperationException(
                $"The {drawable.Description} already comes or goes {other}, so it cannot also do so {timing}{advice}");
        }

        if (timing.FractionAt(timing.End) < 0.5)
        {
            throw new InvalidOperationException(
                $"The {drawable.Description} comes or goes with an easing that ends at 0, so it would end as it began");
        }
    }
}
