using Covary.Tests;
using QuickCheck;

namespace Covary.Animate.Tests.Scripts;

/// <summary>
/// The order in which a script is written makes no difference to the film, as long as it says when things happen. One
/// order may be refused, but it never gives another picture without a word.
/// </summary>
public class ScriptRules
{
    // in units of the scene, which is far below a pixel and far above rounding
    private const double Tolerance = 1e-9;

    /// <summary>
    /// Changes that all start at another moment. At the same one, what is written first in two Starts comes first.
    /// </summary>
    private static Generator<Step[]> Spread { get; } =
        from steps in Steps(Hundredths(0, 400), Hundredths(0, 150))
        select steps.Select((step, k) => step with { Start = step.Start + k / 1000.0 }).ToArray();

    /// <summary>Changes that often start and end at the same moment, or take no time.</summary>
    private static Generator<Step[]> Crowded { get; } = Steps(
        Generate.Between(0, 2).Select(seconds => (double)seconds),
        Generate.Between(0, 2).Select(halves => halves / 2.0));

    [Fact]
    public void Start_WhenChangesAreWrittenBeforehandInAnyOrder_NeverGivesAnotherPicture() =>
        Property.ForAll(
            from steps in Spread
            from order in OrderOf(steps)
            select new Pair(
                new Script([.. steps.OrderBy(step => step.Start)], Way.InTime),
                new Script(order, Way.Beforehand)),
            pair =>
            {
                var (inTime, beforehand) = (pair.One.Watch(), pair.Other.Watch());

                Property.Cover(inTime is not null && beforehand is not null, 30, "neither is refused");
                if (inTime is not null && beforehand is not null) AssertSame(inTime, beforehand);
            }).CheckOn(10, turns: 2, maxShrinkAttempts: 1000);

    [Fact]
    public void Play_WhenItsAnimationsAreInAnotherOrder_GivesTheSamePicturesOrIsRefusedToo() =>
        Property.ForAll(
            from steps in Crowded
            from order in OrderOf(steps)
            select new Pair(new Script(steps, Way.SideBySide), new Script(order, Way.SideBySide)),
            pair =>
            {
                var (one, other) = (pair.One.Watch(), pair.Other.Watch());

                // side by side, two changes of one thing are often refused. It is about a third that is not
                Property.Cover(one is not null, 20, "not refused");
                Assert.Equal(one is null, other is null);
                if (one is not null) AssertSame(one, other!);
            }).CheckOn(20, turns: 2, maxShrinkAttempts: 1000);

    [Fact]
    public void Bind_WhateverElseTheScriptDoes_PutsThingsWhereTheirFunctionsSay() =>
        Property.ForAll(
            from steps in Spread
            select new Script([.. steps.OrderBy(step => step.Start)], Way.InTime),
            script =>
            {
                var misses = script.Watch((film, time) => film.FindMissAt(time));

                Property.Cover(misses is not null, 30, "not refused");
                if (misses is not null) Assert.All(misses, miss => Assert.Equal(0, miss, Tolerance));
            }).CheckOn(10, maxShrinkAttempts: 1000);

    private static void AssertSame(IReadOnlyList<Reading> one, IReadOnlyList<Reading> other)
    {
        Assert.Equal(one.Select(reading => reading.What), other.Select(reading => reading.What));
        foreach (var (a, b) in one.Zip(other))
        {
            var difference = Math.Abs(a.Value - b.Value);
            Assert.True(
                difference <= Tolerance * Math.Max(1, Math.Abs(a.Value)),
                $"At {a.Time} s, {a.What} is {a.Value} in one and {b.Value} in the other");
        }
    }

    private static Generator<Step[]> Steps(Generator<double> start, Generator<double> length) => (
        from change in Generate.Between(0, SmallFilm.CountOfChanges - 1)
        from thing in Generate.Between(0, SmallFilm.CountOfThings - 1)
        from other in Generate.Between(0, SmallFilm.CountOfThings - 1)
        from x in Generate.Between(-4, 4)
        from y in Generate.Between(-3, 3)
        from quarters in Generate.Between(2, 10)
        from startsAt in start
        from takes in length
        select new Step(change, thing, other, (x, y), quarters / 4.0, startsAt, takes)).Array(2, 5);

    private static Generator<Step[]> OrderOf(Step[] steps) =>
        from keys in Generate.Between(0, 1000).Array(steps.Length, steps.Length)
        select steps.Zip(keys).OrderBy(it => it.Second).Select(it => it.First).ToArray();

    private static Generator<double> Hundredths(int least, int most) =>
        Generate.Between(least, most).Select(k => k / 100.0);

    /// <summary>Two scripts that say the same. A failure prints both as programs.</summary>
    private sealed record Pair(Script One, Script Other)
    {
        public override string ToString() => $"\n{One}\n\n// ---- and in another order ----\n\n{Other}\n";
    }
}
