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

    public static Appearance InFull(Arrival arrival) => new(IsThere: true, arrival, Opacity: 1, Drawn: 1, Grown: 1);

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
