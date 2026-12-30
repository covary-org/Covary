namespace Covary.Typesetting;

/// <summary>
/// A cubic Bezier curve, which is one piece of an outline. It leaves From towards Control1 and arrives at To from the
/// direction of Control2. A straight piece has its control points at its ends.
/// </summary>
public readonly record struct CubicBezier(
    (double X, double Y) From, (double X, double Y) Control1, (double X, double Y) Control2, (double X, double Y) To)
{
    internal static CubicBezier Straight((double X, double Y) from, (double X, double Y) to) => new(from, from, to, to);
}
