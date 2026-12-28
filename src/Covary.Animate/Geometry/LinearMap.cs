using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Geometry;

/// <summary>
/// A 2 by 2 matrix, kept as its two columns. They are where it takes (1, 0) and (0, 1), and every other point follows
/// from them: (x, y) goes to x times the first and y times the second.
/// </summary>
internal readonly record struct LinearMap(Point First, Point Second)
{
    public static LinearMap Identity { get; } = new((1, 0), (0, 1));

    /// <summary>By how much it stretches an area. At 0 it puts the plane on a line.</summary>
    public double Determinant => First.Cross(Second).Z;

    /// <summary>Throws unless it is 2 by 2 and finite.</summary>
    public static LinearMap From(Matrix<double> matrix, string name)
    {
        ArgumentNullException.ThrowIfNull(matrix, name);
        if (matrix.Rows != 2 || matrix.Columns != 2)
            throw new ArgumentException($"{name} is {matrix.Rows} by {matrix.Columns}, but must be 2 by 2", name);

        var map = new LinearMap((matrix[0, 0], matrix[1, 0]), (matrix[0, 1], matrix[1, 1]));
        Point.CheckFlat(map.First, $"{name}, column 0,");
        Point.CheckFlat(map.Second, $"{name}, column 1,");

        return map;
    }

    public Matrix<double> ToMatrix() => Matrix<double>.From([[First.X, Second.X], [First.Y, Second.Y]]);

    public Point Map(Point point) => point.X * First + point.Y * Second;

    /// <summary>The point that is mapped to this one, by Cramer's rule. The determinant must not be 0.</summary>
    public Point MapBack(Point point) =>
        new Point(point.Cross(Second).Z, First.Cross(point).Z) / Determinant;

    /// <summary>Another one first, and then this: the matrix product.</summary>
    public LinearMap After(LinearMap first) => new(Map(first.First), Map(first.Second));

    /// <summary>Part of the way to another, on which every point goes in a straight line.</summary>
    public static LinearMap Lerp(LinearMap from, LinearMap to, double t) =>
        new(Point.Lerp(from.First, to.First, t), Point.Lerp(from.Second, to.Second, t));
}
