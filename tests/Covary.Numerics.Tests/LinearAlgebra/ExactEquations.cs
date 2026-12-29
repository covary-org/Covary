using Covary.Numerics.Arithmetic;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Numerics.Tests.LinearAlgebra;

/// <summary>Linear equations in fractions, where nothing is rounded.</summary>
internal static class ExactEquations
{
    /// <summary>The x where A * x = b, for the numbers as they are stored. Null if A is singular.</summary>
    public static Fraction[]? Solve(Matrix<double> a, ReadOnlySpan<double> b)
    {
        var right = b.ToArray();
        return Solve([.. right.Select((value, i) =>
            a.Row(i).ToArray().Append(value).Select(entry => (Fraction)entry).ToArray())]);
    }

    /// <summary>
    /// Gaussian elimination, in place. The last column is the right-hand side. Null without a single solution.
    /// </summary>
    public static Fraction[]? Solve(Fraction[][] rows)
    {
        for (var column = 0; column < rows.Length; column++)
        {
            var pivot = Array.FindIndex(rows, column, row => row[column] != 0);
            if (pivot < 0) return null;
            (rows[column], rows[pivot]) = (rows[pivot], rows[column]);

            for (var i = column + 1; i < rows.Length; i++)
            {
                if (rows[i][column] == 0) continue;
                var factor = rows[i][column] / rows[column][column];
                rows[i] = [.. rows[i].Zip(rows[column], (value, above) => above == 0 ? value : value - factor * above)];
            }
        }

        // back substitution, from the last unknown to the first
        var x = new Fraction[rows.Length];
        for (var i = x.Length - 1; i >= 0; i--)
        {
            var rest = rows[i][^1];
            for (var j = i + 1; j < x.Length; j++)
            {
                if (rows[i][j] != 0) rest -= rows[i][j] * x[j];
            }

            x[i] = rest / rows[i][i];
        }

        return x;
    }
}
