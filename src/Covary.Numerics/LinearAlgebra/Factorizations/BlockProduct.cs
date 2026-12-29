using System.Numerics;

namespace Covary.Numerics.LinearAlgebra.Factorizations;

/// <summary>target += scale * A * B, the matrix product for large matrices.</summary>
/// <remarks>
/// Every entry is still a row of A times a column of B. The plain loops of Matrix read and write an entry of the target
/// for each multiplication, and a processor multiplies much faster than that. Here the sums of a tile of the target,
/// 4 rows by a few columns, stay in the registers of the processor, and are added to the target once at the end. This
/// is the method of Goto and van de Geijn (2008), but A is not copied, as its rows already lie in the order of use.
/// </remarks>
internal static class BlockProduct
{
    // a strip of 256 rows by 12 doubles takes 24 KB. With 4 rows of A, 8 KB, it fits in the first cache of a processor,
    // which has 32 KB or more
    private const int Depth = 256;

    /// <summary>False for types such as Complex, and where vectors are switched off.</summary>
    public static bool IsSupported<T>() => MicroKernel.IsSupported<T>();

    /// <summary>Adds scale * A * B to the target, which must not share entries with A or B.</summary>
    public static void Add<T>(Block<T> target, T scale, Block<T> a, Block<T> b) where T : INumberBase<T>
    {
        if (a.Rows != target.Rows || b.Rows != a.Columns || b.Columns != target.Columns)
            throw new ArgumentException("The blocks do not fit together");

        var width = MicroKernel.Columns<T>();
        var strip = new T[Math.Min(Depth, a.Columns) * width];
        var sums = new T[MicroKernel.Rows * width];

        // sum_k(a_{i,k} * b_{k,j}) is taken 256 terms at a time, as a longer strip would not stay in the cache
        for (var k = 0; k < a.Columns; k += Depth)
        {
            var depth = Math.Min(Depth, a.Columns - k);

            // a strip of B gives the same columns of the target:
            //   target   +=   A       *   B
            //   [ |x| ]     [ - - ]     [ |x| ]
            //   [ |x| ]     [ - - ]     [ |x| ]
            for (var j = 0; j < target.Columns; j += width)
            {
                // the rows of B are far apart in memory, so copy the strip, which is used again for all of A
                var columns = Math.Min(width, target.Columns - j);
                for (var row = 0; row < depth; row++)
                {
                    b.Row(k + row).Slice(j, columns).CopyTo(strip.AsSpan(row * width));
                }

                for (var i = 0; i < target.Rows; i += MicroKernel.Rows)
                {
                    // the last tile can have too few rows or columns. Then the last row of A is taken again, and the
                    // strip still has old numbers on its right. Those sums are not added to the target
                    var last = a.Rows - 1;
                    MicroKernel.Multiply<T>(
                        a.Row(i).Slice(k, depth),
                        a.Row(Math.Min(i + 1, last)).Slice(k, depth),
                        a.Row(Math.Min(i + 2, last)).Slice(k, depth),
                        a.Row(Math.Min(i + 3, last)).Slice(k, depth),
                        strip.AsSpan(0, depth * width),
                        sums);

                    for (var row = 0; row < MicroKernel.Rows && i + row < target.Rows; row++)
                    {
                        var entries = target.Row(i + row).Slice(j, columns);
                        Entries.MultiplyAdd(sums.AsSpan(row * width, columns), scale, entries, entries);
                    }
                }
            }
        }
    }
}
