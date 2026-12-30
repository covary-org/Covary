using Covary.Numerics.LinearAlgebra;
using Complex = System.Numerics.Complex;

namespace Covary.Numerics.Tests.LinearAlgebra;

/// <summary>Lu of more unknowns than fit in one panel, which has 48.</summary>
public class LuPanelTests
{
    [Theory]
    [InlineData(47)]
    [InlineData(48)]
    [InlineData(49)]
    [InlineData(96)]
    [InlineData(97)]
    public void Factorize_WhenBuiltFromItsFactors_FindsThemAgain(int size)
    {
        CheckFindsFactors<double>(size);
        CheckFindsFactors<float>(size);
        CheckFindsFactors<Complex>(size);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(47)]
    [InlineData(48)]
    [InlineData(96)]
    [InlineData(129)]
    public void Factorize_WhenAPivotIsZeroInAnyPanel_IsSingular(int k)
    {
        var (a, _) = FromFactors<double>(size: 130, zeroPivot: k);

        var lu = Lu<double>.Factorize(a);

        Assert.True(lu.IsSingular);
        Assert.Equal(0, lu.Determinant);
    }

    [Theory]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void Factorize_WhenTheLastRowIsAlmostASum_IsSingularOnlyToWithinRounding(double unit)
    {
        foreach (var size in (int[])[49, 60, 130])
        {
            var random = new Random(size);
            var a = Matrix<double>.Create(size, size, (_, _) => unit * (random.NextDouble() - 0.5));
            for (var j = 0; j < size; j++) a[size - 1, j] = a[0, j] + a[1, j];
            Assert.True(Lu<double>.Factorize(a).IsSingular);

            // one entry that differs in its ninth digit is far more than rounding
            a[size - 1, size - 1] += 1e-8 * unit;
            Assert.False(Lu<double>.Factorize(a).IsSingular);
        }
    }

    private static void CheckFindsFactors<T>(int size) where T : System.Numerics.INumberBase<T>
    {
        var (a, determinant) = FromFactors<T>(size);
        var x = Vector<T>.Create(size, i => T.CreateChecked(i % 7 - 3));

        var lu = Lu<T>.Factorize(a);

        // the determinant needs every pivot and swap, and x every entry of L and U
        Assert.Equal(determinant, lu.Determinant);
        Assert.False(lu.IsSingular);
        Assert.Equal(x.AsSpan().ToArray(), lu.SolveUnchecked(a * x).AsSpan().ToArray());
    }

    /// <summary>
    /// L * U with its rows shuffled, and its determinant. Every step of its elimination is exact, and has only one
    /// largest pivot.
    /// </summary>
    private static (Matrix<T> A, T Determinant) FromFactors<T>(int size, int? zeroPivot = null)
        where T : System.Numerics.INumberBase<T>
    {
        // below the pivot are at most halves of it, so nothing else can be chosen. The rest are small whole numbers
        var random = new Random(size);
        var l = Matrix<double>.Create(size, size, (i, j) => i == j ? 1 : i > j ? random.Next(-1, 2) / 2.0 : 0);
        var u = Matrix<double>.Create(size, size, (i, j) =>
            i < j ? random.Next(-2, 3) : i > j || i == zeroPivot ? 0 : random.Next(2) == 0 ? -1 : 2);

        var a = new Matrix<double>(size, size);
        for (var i = 0; i < size; i++)
        {
            for (var j = 0; j < size; j++)
            {
                for (var k = 0; k <= Math.Min(i, j); k++) a[i, j] += l[i, k] * u[k, j];
            }
        }

        var determinant = Enumerable.Range(0, size).Aggregate(1.0, (product, k) => product * u[k, k]);
        var places = Enumerable.Range(0, size).ToArray();
        for (var i = size - 1; i > 0; i--)
        {
            // each swap of two different rows changes the sign
            var other = random.Next(i + 1);
            if (other != i) determinant = -determinant;
            (places[i], places[other]) = (places[other], places[i]);
        }

        return (Matrix<T>.Create(size, size, (i, j) => T.CreateChecked(a[places[i], j])),
            T.CreateChecked(determinant));
    }
}
