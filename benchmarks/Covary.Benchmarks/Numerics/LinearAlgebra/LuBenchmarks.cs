using System.Numerics;
using BenchmarkDotNet.Attributes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Benchmarks.Numerics.LinearAlgebra;

/// <summary>Factorising matrices of one panel, of 48 columns, and of several.</summary>
[MemoryDiagnoser]
[GenericTypeArguments(typeof(double))]
[GenericTypeArguments(typeof(float))]
[GenericTypeArguments(typeof(Complex))]
public class LuBenchmarks<T> where T : INumberBase<T>
{
    private Matrix<T> _a = null!;

    [Params(4, 8, 16, 32, 64, 128, 512)]
    public int Size { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        // without a large diagonal, most of the pivots need a swap
        var random = new Random(1);
        _a = Matrix<T>.Create(Size, Size, (_, _) => T.CreateChecked(random.NextDouble() - 0.5));
    }

    [Benchmark]
    public Lu<T> Factorize() => Lu<T>.Factorize(_a);
}
