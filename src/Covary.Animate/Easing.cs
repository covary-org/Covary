namespace Covary.Animate;

/// <summary>
/// Ways to spread a change over its time, for <see cref="Animation.With"/>. The fraction of the time goes in, from 0 to
/// 1, and the fraction of the change comes out.
/// </summary>
public static class Easing
{
    /// <summary>Far more than rounding, and far less than anybody could see.</summary>
    internal const double Tolerance = 1e-9;

    /// <summary>
    /// Starts and stops gently: $6t^5 - 15t^4 + 10t^3$, with neither speed nor acceleration at either end. The default.
    /// </summary>
    public static double Smooth(double t) => t * t * t * (10 + t * (6 * t - 15));

    /// <summary>The same speed all the way.</summary>
    public static double Linear(double t) => t;

    /// <summary>Starts gently and stops at full speed: $t^3$.</summary>
    public static double SpeedUp(double t) => t * t * t;

    /// <summary>Starts at full speed and stops gently: $1 - (1 - t)^3$.</summary>
    public static double SlowDown(double t) => 1 - SpeedUp(1 - t);

    /// <summary>All the way by the middle, and back at the end. Nothing has changed afterwards.</summary>
    public static double ThereAndBack(double t) => Smooth(t < 0.5 ? 2 * t : 2 - 2 * t);

    /// <summary>
    /// The same fraction or, if only rounding has taken it out of 0 to 1, the end that it is at. A cosine can be
    /// 1.0000000000000002. One that is further out stays as it is, for somebody else to refuse.
    /// </summary>
    internal static double WithoutRounding(double fraction) => fraction switch
    {
        < 0 and > -Tolerance => 0,
        > 1 and < 1 + Tolerance => 1,
        _ => fraction,
    };
}
