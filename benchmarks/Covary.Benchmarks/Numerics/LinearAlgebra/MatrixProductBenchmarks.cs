using BenchmarkDotNet.Attributes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Benchmarks.Numerics.LinearAlgebra;

/// <summary>A product on both sides of the size where the plain loops end, and up to one that fills caches.</summary>
[MemoryDiagnoser]
public class MatrixProductBenchmarks
{
    private Matrix<double> _a = null!;

    [Params(4, 8, 32, 128, 512)]
    public int Size { get; set; }

    [GlobalSetup]
    public void Setup() => _a = Matrix<double>.Create(Size, Size, (i, j) => Math.Cos(i + 2 * j));

    [Benchmark]
    public Matrix<double> Multiply() => _a * _a;
}
