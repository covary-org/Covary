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
internal readonly record struct Appearance(
    bool IsThere,
    Arrival Arrival,
    double Opacity,
    double Drawn,
    double Grown,
    Drawable? GrowsWith = null)
{
    public static Appearance Gone => default;

    /// <summary>Whether it is there and neither comes nor goes.</summary>
    public bool IsInFull => IsThere && (Opacity, Drawn, Grown) == (1, 1, 1);

    public static Appearance InFull(Arrival arrival) => new(IsThere: true, arrival, Opacity: 1, Drawn: 1, Grown: 1);

    /// <summary>
    /// What a thing in full looks like when a pen has drawn a part of it. This and the next three are ways to come in
    /// and, backwards, to go.
    /// </summary>
    public static Appearance DrawPart(Appearance full, double fraction) =>
        full with { Drawn = Easing.WithoutRounding(fraction) };

    public static Appearance FadePart(Appearance full, double fraction) =>
        full with { Opacity = Easing.WithoutRounding(fraction) };

    /// <summary>Its size is that part of the full one, about the point that it grows from, or its group does.</summary>
    public static Appearance GrowPart(Appearance full, double fraction, Drawable root) =>
        full with { Grown = Easing.WithoutRounding(fraction), GrowsWith = root };

    /// <summary>For what comes or goes in no time.</summary>
    public static Appearance AtOnce(Appearance full, double _) => full;

    public static void Check(Appearance appearance, string name)
    {
        ValueChecks.CheckFromZeroToOne(appearance.Opacity, $"{name}.Opacity");
        ValueChecks.CheckFromZeroToOne(appearance.Drawn, $"{name}.Drawn");
        ValueChecks.CheckNotNegative(appearance.Grown, $"{name}.Grown");
    }
}

/// <summary>When something came in, and its number among all arrivals, for those that came together.</summary>
internal readonly record struct Arrival(Moment Time, int Number) : IComparable<Arrival>
{
    public int CompareTo(Arrival other) => (Time, Number).CompareTo((other.Time, other.Number));
}
