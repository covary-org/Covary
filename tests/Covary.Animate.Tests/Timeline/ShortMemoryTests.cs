using Covary.Animate.Timeline;

namespace Covary.Animate.Tests.Timeline;

public class ShortMemoryTests
{
    private readonly Clock _clock = new();
    private readonly ShortMemory _memory;
    private int _count;

    public ShortMemoryTests() => _memory = new ShortMemory(_clock);

    [Fact]
    public void Once_InOneQuestion_WorksItOutOnce()
    {
        Assert.Equal((1, 1), _memory.Answer(() => (Count(), Count())));
    }

    [Fact]
    public void Once_InTheNextQuestion_WorksItOutAgain()
    {
        Assert.Equal((1, 2), (Count(), Count()));
        Assert.Equal(3, _memory.Answer(Count));

        // also after one that failed
        Assert.Throws<FormatException>(() => _memory.Answer<int>(() => throw new FormatException($"{Count()}")));
        Assert.Equal(5, Count());
    }

    [Fact]
    public void Once_AtAnotherMomentOrForAnotherThing_IsAnotherValue()
    {
        Assert.Equal((1, 2, 3, 1), _memory.Answer(() => (
            Count(),
            _clock.At(Moment.FromSeconds(1), Count),
            _memory.Once("another", "Count", () => ++_count),
            Count())));
    }

    [Fact]
    public void Once_WhenItUsedAnAssumption_IsWorkedOutAgainWithoutIt()
    {
        var (assumed, inside, outside, plain) = _memory.Answer(() => (
            _memory.Assume(this, () => (Place(), Place(), Count())),
            _memory.Assume(this, Place),
            Place(),
            Count()));

        Assert.Equal(("assumed", "assumed", 1), assumed);
        Assert.Equal(("assumed", "real"), (inside, outside));

        // this one had nothing to do with it, and is remembered
        Assert.Equal(1, plain);

        // whoever asks for the place rests on the assumption too
        string Place() => _memory.Once("whoever", "Place", PlaceOfTheThing);

        string PlaceOfTheThing() =>
            _memory.Once("the thing", "Place", () => _memory.IsAssumed(this) ? "assumed" : "real");
    }

    [Fact]
    public void Forget_InTheMiddleOfAQuestion_WorksItOutAgain()
    {
        _memory.Forget(); // there is nothing yet

        Assert.Equal((1, 2), _memory.Answer(() =>
        {
            var before = Count();
            _memory.Forget();

            return (before, Count());
        }));
    }

    [Fact]
    public void Once_OnAnotherThread_IsNotWhatThisOneRemembers()
    {
        var other = 0;
        _memory.Answer(() =>
        {
            Count();
            var thread = new Thread(() => other = Count());
            thread.Start();
            thread.Join();

            return Count();
        });

        Assert.Equal((2, 2), (other, _count));
    }

    /// <summary>1 the first time that it is worked out, 2 the second time, and so on.</summary>
    private int Count() => _memory.Once(this, "Count", () => ++_count);
}
