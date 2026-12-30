using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests;

/// <summary>Compares places on a scene, where rounding is far below anything that can be seen.</summary>
internal static class Near
{
    private const double Tolerance = 1e-12;

    public static void Equal(Point expected, Point actual) =>
        Assert.True((expected - actual).Length <= Tolerance, $"Expected {expected}, but got {actual}");

    public static void Equal(IReadOnlyList<Point> expected, IReadOnlyList<Point> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++) Equal(expected[i], actual[i]);
    }

    public static void Equal(Box expected, Box actual)
    {
        Equal((expected.Left, expected.Bottom), (actual.Left, actual.Bottom));
        Equal((expected.Right, expected.Top), (actual.Right, actual.Top));
    }

    public static void Equal(double[,] rows, Matrix<double> actual)
    {
        Assert.Equal((rows.GetLength(0), rows.GetLength(1)), (actual.Rows, actual.Columns));
        for (var i = 0; i < actual.Rows; i++)
        {
            for (var j = 0; j < actual.Columns; j++) Assert.Equal(rows[i, j], actual[i, j], Tolerance);
        }
    }
}
