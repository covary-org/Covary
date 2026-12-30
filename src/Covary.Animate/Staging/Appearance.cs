using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Staging;

/// <summary>How much of a thing is there at one moment, while it comes, stays and goes.</summary>
/// <param name="IsThere">Whether it is on the scene, even if it cannot be seen yet.</param>
/// <param name="Arrival">When it came in. This has no meaning if it is not there.</param>
/// <param name="Opacity">From 0 to 1, on top of the opacity that the thing has itself.</param>
/// <param name="Drawn">The part of its lines that a pen has drawn, from 0 to 1.</param>
/// <param name="Grown">Its size as a part of the full one. It can be above 1 for a moment.</param>
/// <param name="GrowsWith">What it grows with: itself or its group. Null if it is not growing.</param>
/// <param name="DrawnWith">What a pen draws it with, in the same way.</param>
/// <param name="TurnsInto">The change in which it turns into something else, or null.</param>
/// <param name="ComesFrom">The change in which something else turns into it, or null.</param>
internal readonly record struct Appearance(
    bool IsThere,
    Arrival Arrival,
    double Opacity,
    double Drawn,
    double Grown,
    Drawable? GrowsWith = null,
    Drawable? DrawnWith = null,
    Transformation? TurnsInto = null,
    Transformation? ComesFrom = null)
{
    public static Appearance Gone => default;

    /// <summary>Whether it is there and neither comes nor goes.</summary>
    public bool IsInFull => IsThere && (Opacity, Drawn, Grown) == (1, 1, 1)
        && TurnsInto is null && ComesFrom is null;

    /// <summary>False if nothing has been drawn of it yet, or if it has not begun to fade in or to grow.</summary>
    public bool CanBeSeen => Opacity != 0 && Drawn != 0 && Grown != 0;

    public static Appearance InFull(Arrival arrival) => new(IsThere: true, arrival, Opacity: 1, Drawn: 1, Grown: 1);

    /// <summary>
    /// What a thing in full looks like when a pen has drawn a part of it. This and the next two are ways to come in
    /// and, backwards, to go.
    /// </summary>
    public static Appearance DrawPart(Appearance full, double fraction, Drawable root) =>
        full with { Drawn = Easing.WithoutRounding(fraction), DrawnWith = root };

    public static Appearance FadePart(Appearance full, double fraction) =>
        full with { Opacity = Easing.WithoutRounding(fraction) };

    /// <summary>Its size is that part of the full one, about the point that it grows from, or its group does.</summary>
    public static Appearance GrowPart(Appearance full, double fraction, Drawable root) =>
        full with { Grown = Easing.WithoutRounding(fraction), GrowsWith = root };

    /// <summary>For what comes or goes in no time.</summary>
    public static Appearance AtOnce(Appearance full, double _) => full;

    /// <summary>Throws if an easing has gone too far, and names what a script would call it.</summary>
    public static void Check(Appearance appearance, string owner)
    {
        ValueChecks.CheckFromZeroToOne(appearance.Opacity, $"{owner}.{nameof(Drawable.Opacity)}");
        ValueChecks.CheckFromZeroToOne(appearance.Drawn, $"{owner}.{nameof(Drawable.Draw)}");
        ValueChecks.CheckNotNegative(appearance.Grown, $"{owner}.{nameof(Drawable.Grow)}");
    }
}

/// <summary>When something came in.</summary>
/// <param name="Time">When it did.</param>
/// <param name="Rank">Its place from the back to the front among all that has come in.</param>
/// <param name="Origin">What it is a copy of, if it is one that lay on the original when it was made.</param>
internal readonly record struct Arrival(Moment Time, Rank Rank, Origin? Origin = null)
{
    /// <summary>Its place from the back to the front now, which for a copy goes by where it is.</summary>
    public Rank Place => Origin is { } origin ? origin.PlaceOf(Rank, origin.IsClear) : Rank;
}

/// <summary>
/// A place from the back to the front within a layer: what came in later is further to the front. What another thing
/// turns into takes the place of that.
/// </summary>
/// <param name="Time">When it came in.</param>
/// <param name="Number">Among those that came together.</param>
/// <param name="Within">The place of what turned into this one, which it may share with others.</param>
internal sealed record Rank(Moment Time, int Number, Rank? Within = null) : IComparable<Rank>
{
    // from the first that came in down to this one
    private IEnumerable<(Moment, int)> Path => (Within?.Path ?? []).Append((Time, Number));

    public int CompareTo(Rank? other)
    {
        if (other is null) return 1;
        if (Within == other.Within) return (Time, Number).CompareTo((other.Time, other.Number));

        // the outermost places decide, and only for equal ones those within them
        return Path.Zip(other.Path, (mine, its) => mine.CompareTo(its))
            .Append(Path.Count() - other.Path.Count())
            .First(order => order != 0);
    }
}
