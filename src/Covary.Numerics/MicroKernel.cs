using System.Numerics;
using System.Runtime.CompilerServices;

namespace Covary.Numerics;

/// <summary>
/// The innermost loop of BlockProduct: 4 rows of A times a strip of B, whose rows fill 3 vectors of the processor.
/// </summary>
internal static class MicroKernel
{
    /// <summary>How many rows of A it takes at once.</summary>
    public const int Rows = 4;

    /// <summary>How many columns of B a strip has: 6 doubles on Arm, and 12 on most Intel and AMD processors.</summary>
    public static int Columns<T>() => 3 * Vector<T>.Count;

    public static bool IsSupported<T>() =>
        Vector.IsHardwareAccelerated && (typeof(T) == typeof(double) || typeof(T) == typeof(float));

    /// <summary>
    /// sums_{i,j} = sum_k(a_{i,k} * strip_{k,j}), where a0 to a3 are the rows of A. The strip and the sums are stored
    /// row by row.
    /// </summary>
    // a call is too short for .NET to replace its slow first version while it runs, so compile it fully at once
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Multiply<T>(
        ReadOnlySpan<T> a0, ReadOnlySpan<T> a1, ReadOnlySpan<T> a2, ReadOnlySpan<T> a3,
        ReadOnlySpan<T> strip, Span<T> sums) where T : INumberBase<T>
    {
        // x64 has 16 registers for vectors: 12 for the sums, 3 for a row of the strip and 1 for an entry of A. If the
        // loop calls a method that is not inlined, .NET keeps the sums in memory, and half of the speed is lost
        Vector<T> s00 = default, s01 = default, s02 = default;
        Vector<T> s10 = default, s11 = default, s12 = default;
        Vector<T> s20 = default, s21 = default, s22 = default;
        Vector<T> s30 = default, s31 = default, s32 = default;

        // with equal lengths, one check of k covers all four rows
        a1 = a1[..a0.Length];
        a2 = a2[..a0.Length];
        a3 = a3[..a0.Length];
        for (var k = 0; k < a0.Length; k++)
        {
            var (b0, b1, b2) = Load(strip);
            strip = strip[Columns<T>()..];

            var a = new Vector<T>(a0[k]);
            (s00, s01, s02) = (MultiplyAdd(a, b0, s00), MultiplyAdd(a, b1, s01), MultiplyAdd(a, b2, s02));
            a = new Vector<T>(a1[k]);
            (s10, s11, s12) = (MultiplyAdd(a, b0, s10), MultiplyAdd(a, b1, s11), MultiplyAdd(a, b2, s12));
            a = new Vector<T>(a2[k]);
            (s20, s21, s22) = (MultiplyAdd(a, b0, s20), MultiplyAdd(a, b1, s21), MultiplyAdd(a, b2, s22));
            a = new Vector<T>(a3[k]);
            (s30, s31, s32) = (MultiplyAdd(a, b0, s30), MultiplyAdd(a, b1, s31), MultiplyAdd(a, b2, s32));
        }

        Store(s00, s01, s02, sums);
        Store(s10, s11, s12, sums[Columns<T>()..]);
        Store(s20, s21, s22, sums[(2 * Columns<T>())..]);
        Store(s30, s31, s32, sums[(3 * Columns<T>())..]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (Vector<T>, Vector<T>, Vector<T>) Load<T>(ReadOnlySpan<T> row)
    {
        // once the length is known, .NET leaves out the checks of the three loads
        row = row[..Columns<T>()];
        return (
            new Vector<T>(row),
            new Vector<T>(row[Vector<T>.Count..]),
            new Vector<T>(row[(2 * Vector<T>.Count)..]));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Store<T>(Vector<T> s0, Vector<T> s1, Vector<T> s2, Span<T> row)
    {
        s0.CopyTo(row);
        s1.CopyTo(row[Vector<T>.Count..]);
        s2.CopyTo(row[(2 * Vector<T>.Count)..]);
    }

    /// <summary>x * y + z, in one instruction and with one rounding if the processor has that.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<T> MultiplyAdd<T>(Vector<T> x, Vector<T> y, Vector<T> z) => typeof(T) == typeof(double)
        ? Vector.MultiplyAddEstimate(x.As<T, double>(), y.As<T, double>(), z.As<T, double>()).As<double, T>()
        : Vector.MultiplyAddEstimate(x.As<T, float>(), y.As<T, float>(), z.As<T, float>()).As<float, T>();
}
