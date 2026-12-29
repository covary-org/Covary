using System.Globalization;
using Covary.Animate.Graphs;
using Covary.Numerics.LinearAlgebra;
using Complex = System.Numerics.Complex;

namespace Covary.Animate;

/// <summary>
/// A point, or the arrow to it from (0, 0). A pair of numbers can be written instead: (1, 2).
/// </summary>
/// <param name="X">How far it is to the right of (0, 0).</param>
/// <param name="Y">How far it is above (0, 0).</param>
public readonly record struct Point(double X, double Y)
{
    // far below anything that can be seen, and far above rounding
    private const double Tolerance = 1e-9;

    // the axes that it was read on, if any
    private readonly Axes? _axes = null;

    private Point(double x, double y, Axes axes) : this(x, y) => _axes = axes;

    /// <summary>
    /// The point with these polar coordinates: a distance from (0, 0), and an angle in radians, anticlockwise from the
    /// x axis.
    /// </summary>
    public static Point Polar(double radius, double angle) => new(radius * Math.Cos(angle), radius * Math.Sin(angle));

    /// <summary>The distance from (0, 0).</summary>
    public double Length => Math.Sqrt(Dot(this));

    /// <summary>The dot product, which is 0 for two arrows at a right angle.</summary>
    public double Dot(Point other) => X * other.X + Y * other.Y;

    public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);

    public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);

    public static Point operator -(Point a) => new(-a.X, -a.Y);

    public static Point operator *(Point a, double scalar) => new(a.X * scalar, a.Y * scalar);

    public static Point operator *(double scalar, Point a) => a * scalar;

    public static Point operator /(Point a, double scalar) => new(a.X / scalar, a.Y / scalar);

    public static implicit operator Point((double X, double Y) point) => new(point.X, point.Y);

    /// <summary>The point with these coordinates. Throws unless the vector has 2 entries.</summary>
    public static implicit operator Point(Vector<double> vector)
    {
        ArgumentNullException.ThrowIfNull(vector);
        if (vector.Length != 2)
        {
            throw new ArgumentException(
                $"A point has 2 coordinates, but the vector has {vector.Length} entries", nameof(vector));
        }

        return new Point(vector[0], vector[1]);
    }

    /// <summary>The place of a complex number in the plane: x + iy is at (x, y).</summary>
    public static implicit operator Point(Complex number) => new(number.Real, number.Imaginary);

    /// <summary>As it is written in a script: (1, 2).</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"({X}, {Y})");

    /// <summary>Part of the way from one point to another in a straight line, and exactly the second at 1.</summary>
    internal static Point Lerp(Point from, Point to, double t) =>
        new(double.Lerp(from.X, to.X, t), double.Lerp(from.Y, to.Y, t));

    /// <summary>
    /// The cross product: the area of the parallelogram between two arrows, and below 0 if the second is clockwise from
    /// the first.
    /// </summary>
    internal double Cross(Point other) => X * other.Y - Y * other.X;

    /// <summary>
    /// The same point, which remembers that it is one of these axes. There (2, 1) is another place than on the scene,
    /// and somebody who mixes them up would only see a dot in the wrong place. What is worked out from it forgets that.
    /// </summary>
    internal Point ReadOn(ICanvas canvas) => canvas is Axes axes ? new Point(X, Y, axes) : this;

    /// <summary>Throws if it was read on other axes than this canvas.</summary>
    internal void CheckIsOn(ICanvas? canvas, string name)
    {
        if (_axes is null || _axes == canvas) return;

        throw new ArgumentException(
            $"{name} is the point {this} of the {_axes.Description}, which is another place on this canvas. Make the "
            + "thing on the axes, such as axes.Dot(graph.At(2)), or take axes.ToScene of the point", name);
    }

    /// <summary>Two points are equal if their coordinates are, wherever they were read.</summary>
    public bool Equals(Point other) => (X, Y) == (other.X, other.Y);

    public override int GetHashCode() => HashCode.Combine(X, Y);

    /// <summary>Rotated about (0, 0), anticlockwise.</summary>
    internal Point Rotated(double angle)
    {
        var (sin, cos) = Math.SinCos(angle);

        return new Point(cos * X - sin * Y, sin * X + cos * Y);
    }

    /// <summary>Whether it is the same place as another one, but for rounding.</summary>
    internal bool IsNear(Point other) =>
        (this - other).Length <= Tolerance * Math.Max(1, Math.Max(Length, other.Length));

    /// <summary>Whether both coordinates are finite.</summary>
    internal bool IsFinite => double.IsFinite(X) && double.IsFinite(Y);

    internal static void CheckFinite(Point point, string name)
    {
        if (!point.IsFinite) throw new ArgumentException($"{name} is {point}, but must be finite", name);
    }
}
