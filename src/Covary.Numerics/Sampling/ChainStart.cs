using Covary.Numerics.Distributions;
using Covary.Numerics.LinearAlgebra;
using static Covary.Numerics.ValueChecks;

namespace Covary.Numerics.Sampling;

/// <summary>Where the chains of a sampler start: around a guess for each unknown, inside its limits.</summary>
internal sealed class ChainStart
{
    // each starts somewhere else. If they end in different places, none of them can be trusted
    public const int Chains = 4;

    private readonly Vector<double> _initial;
    private readonly Vector<double> _initialSpread;

    private ChainStart(Vector<double> initial, Vector<double> initialSpread, Limits limits)
    {
        _initial = initial;
        _initialSpread = initialSpread;
        Limits = limits;
    }

    public Limits Limits { get; }

    /// <summary>The start that the caller describes, with the same names.</summary>
    public static ChainStart Checked(
        ReadOnlySpan<double> initial,
        ReadOnlySpan<double> initialSpread,
        ReadOnlySpan<double> lower,
        ReadOnlySpan<double> upper)
    {
        CheckValues(initial, nameof(initial));
        if (initialSpread.Length != initial.Length)
            throw new ArgumentException(
                $"Expected {initial.Length} values, but got {initialSpread.Length}", nameof(initialSpread));
        CheckFinite(initialSpread, nameof(initialSpread));
        CheckPositive(initialSpread, nameof(initialSpread));
        CheckMovesInitial(initial, initialSpread);

        var limits = Limits.Checked(initial, lower, upper);
        limits.CheckDistance(initial, initialSpread);

        return new ChainStart(Vector<double>.From(initial), Vector<double>.From(initialSpread), limits);
    }

    /// <summary>Refuses a spread that rounding hides, because all chains would start in the same place.</summary>
    private static void CheckMovesInitial(ReadOnlySpan<double> initial, ReadOnlySpan<double> initialSpread)
    {
        for (var i = 0; i < initial.Length; i++)
        {
            // doubles near 1e6 are 1.2e-10 apart, so 1e6 + 1e-12 is 1e6
            var size = Math.Abs(initial[i]);
            var gap = Math.BitIncrement(size) - size;
            if (initialSpread[i] < gap)
                throw new ArgumentException(
                    $"initialSpread[{i}] is {initialSpread[i]}, but doubles near initial[{i}] are {gap:G2} apart, so " +
                    "every chain would start in the same place. Give a larger spread",
                    nameof(initialSpread));
        }
    }

    /// <summary>A random position near the guess, without limits, where the density is not 0.</summary>
    public Vector<double> DrawPosition(Func<Vector<double>, double> logDensity, Random random)
    {
        const int tries = 100;
        for (var i = 0; i < tries; i++)
        {
            // of 20 unknowns above 0, some nearly always fall below it. Drawing them all again would hardly ever end
            var x = Limits.Reflect(Vector<double>.Create(
                _initial.Length, j => _initial[j] + _initialSpread[j] * Normal.Standard.Sample(random)));

            var y = Limits.ToFree(x);
            if (double.IsFinite(Limits.LogDensityAt(logDensity, y))) return y;
        }

        throw new CalculationException(
            $"The log density is minus infinity at {tries} points around initial. Give a better initial, or a " +
            "smaller initialSpread");
    }

    /// <inheritdoc cref="Limits.FirstSteps" />
    public Vector<double> FirstSteps(Vector<double> y) => Limits.FirstSteps(y, _initialSpread);
}
