namespace Covary.Animate.Morphing;

/// <summary>
/// The rotation about (0, 0) that brings some points closest to others, by least squares. In mathematics this is the
/// orthogonal Procrustes problem.
/// </summary>
/// <param name="Angle">In radians, anticlockwise.</param>
/// <param name="Plain">The sum of the dot products of each pair, before any rotation.</param>
/// <param name="Turned">The same after it, which is the most that a rotation can reach.</param>
/// <param name="Likeness">1 if the ones are then the others but for their size, and less if not.</param>
internal readonly record struct RotationFit(double Angle, double Plain, double Turned, double Likeness)
{
    public static RotationFit Of(ReadOnlySpan<Point> from, ReadOnlySpan<Point> to)
    {
        // rotated by w, a pair has the dot product cos(w) a.b + sin(w) |a x b|, and the largest sum of those is at the
        // angle of the two sums
        var (cos, sin, mine, its) = (0.0, 0.0, 0.0, 0.0);
        for (var k = 0; k < from.Length; k++)
        {
            cos += from[k].Dot(to[k]);
            sin += from[k].Cross(to[k]).Z;
            mine += from[k].Dot(from[k]);
            its += to[k].Dot(to[k]);
        }

        var turned = Math.Sqrt(cos * cos + sin * sin);
        var size = Math.Sqrt(mine * its);

        return new RotationFit(Math.Atan2(sin, cos), cos, turned, size > 0 ? turned / size : 0);
    }
}
