using Covary.Animate.Functions;
using Covary.Animate.Scheduling;
using Covary.Animate.Timeline;

namespace Covary.Animate.Tests;

/// <summary>
/// When each change happens, without anything that changes: every animation here only writes down the time it is given.
/// </summary>
public class AnimationTests
{
    private readonly Clock _clock = new();
    private readonly Animator _animator;
    private readonly Dictionary<string, Timing> _times = [];

    public AnimationTests() => _animator = new Animator(_clock, new FunctionCheck(_clock, new ShortMemory(_clock)));

    [Fact]
    public void Play_WhenNothingIsSaid_TakesOneSmoothSecond()
    {
        _animator.Play(Make("a"));

        Assert.Equal((0, 1), TimeOf("a"));
        Assert.Equal(Easing.Smooth, _times["a"].Ease);
    }

    [Fact]
    public void Play_WhenTheScriptHasGotFurther_StartsThereAndLetsNoTimePass()
    {
        _clock.AdvanceTo(Moment.FromSeconds(5));
        var a = Make("a").After(1).Over(2);

        _animator.Play(a);

        Assert.Equal((6, 8), TimeOf("a"));
        Assert.Equal(8, a.End?.Seconds);
        Assert.Equal(5, _clock.Reached.Seconds);
    }

    [Fact]
    public void OverAndAfter_WhenWrittenInEitherOrder_MeanTheSame()
    {
        _animator.Play(Animation.Together(Make("a").Over(3).After(1), Make("b").After(1).Over(3)));

        Assert.Equal((1, 4), TimeOf("a"));
        Assert.Equal((1, 4), TimeOf("b"));
    }

    [Fact]
    public void OverAndAfter_WhenWrittenTwice_TakeTheLastLengthAndBothWaits()
    {
        _animator.Play(Make("a").Over(3).Over(2).After(1).After(0.5));

        Assert.Equal((1.5, 3.5), TimeOf("a"));
    }

    [Fact]
    public void Over_WhenCalled_LeavesTheOldOneAsItWas()
    {
        var a = Make("a");
        a.Over(3);

        _animator.Play(a);

        Assert.Equal((0, 1), TimeOf("a"));
    }

    [Fact]
    public void Together_WhenPartsDiffer_StartsAllAtOnceAndEndsWithTheLongest()
    {
        var both = Animation.Together(Make("a").Over(3), Make("b"));
        _animator.Play(both);

        Assert.Equal((0, 3), TimeOf("a"));
        Assert.Equal((0, 1), TimeOf("b"));
        Assert.Equal(3, both.End?.Seconds);
    }

    [Fact]
    public void InTurn_WhenAPartWaits_StartsTheNextOneAfterIt()
    {
        _animator.Play(Animation.InTurn(Make("a").Over(2), Make("b").After(0.5), Make("c")));

        Assert.Equal((0, 2), TimeOf("a"));
        Assert.Equal((2.5, 3.5), TimeOf("b"));
        Assert.Equal((3.5, 4.5), TimeOf("c"));
    }

    [Fact]
    public void Staggered_WhenPartsAreLongerThanTheGap_Overlaps()
    {
        var all = Animation.Staggered(0.25, Make("a"), Make("b").Over(3), Make("c"));
        _animator.Play(all);

        Assert.Equal((0, 1), TimeOf("a"));
        Assert.Equal((0.25, 3.25), TimeOf("b"));
        Assert.Equal((0.5, 1.5), TimeOf("c"));
        Assert.Equal(3.25, all.End?.Seconds); // the last to end, and not the last to start
    }

    [Fact]
    public void Over_WhenThereAreSeveral_StretchesTheWholeInProportion()
    {
        // 1 + 1 + 2 = 4 seconds become 8, and the wait inside doubles too. The wait outside does not
        var all = Animation.InTurn(Make("a"), Make("b").After(1), Make("c")).Over(8).After(10);
        _animator.Play(all);

        Assert.Equal((10, 12), TimeOf("a"));
        Assert.Equal((14, 16), TimeOf("b"));
        Assert.Equal((16, 18), TimeOf("c"));
        Assert.Equal(18, all.End?.Seconds);
    }

    [Fact]
    public void Over_WhenPartsAreStaggered_StretchesTheGapsToo()
    {
        _animator.Play(Animation.Staggered(0.5, Make("a"), Make("b")).Over(3)); // from 1.5 seconds

        Assert.Equal((0, 2), TimeOf("a"));
        Assert.Equal((1, 3), TimeOf("b"));
    }

    [Fact]
    public void Over_WhenSeveralAreInsideSeveral_StretchesEachByBoth()
    {
        // the inner two take 2 seconds in place of 4, and then everything takes 6 in place of 3
        var inner = Animation.InTurn(Make("a").Over(3), Make("b")).Over(2);
        _animator.Play(Animation.InTurn(inner, Make("c")).Over(6));

        Assert.Equal((0, 3), TimeOf("a"));
        Assert.Equal((3, 4), TimeOf("b"));
        Assert.Equal((4, 6), TimeOf("c"));
    }

    [Theory]
    [InlineData(128, 1.1)] // some parts end on half a microsecond, where the smallest error rounds to another one
    [InlineData(128, 0.3)]
    [InlineData(6, 1)]
    [InlineData(1000, 1)]
    public void InTurn_WhenTheTimeDoesNotDivide_LeavesNeitherAGapNorAnOverlap(int count, double seconds)
    {
        var pairs = Enumerable.Range(0, count / 2)
            .Select(i => Animation.InTurn(Make($"{2 * i}"), Make($"{2 * i + 1}")));
        _animator.Play(Animation.InTurn(pairs).Over(seconds));

        for (var i = 1; i < count; i++) Assert.Equal(_times[$"{i - 1}"].End, _times[$"{i}"].Start);
    }

    [Fact]
    public void Over_WhenNothingTakesTime_ThrowsUnlessItIsZero()
    {
        var jumps = Animation.Together(Make("a").Over(0), Make("b").Over(0));

        Assert.Contains("Together", Assert.Throws<InvalidOperationException>(() => jumps.Over(1)).Message);
        _animator.Play(jumps.Over(0));

        Assert.Equal((0, 0), TimeOf("a"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    public void Seconds_WhenAtLeastZero_AreAllowed(double seconds)
    {
        _animator.Play(Animation.Staggered(seconds, Make("a").Over(seconds), Make("b").After(seconds)));

        Assert.Equal((0, seconds), TimeOf("a"));
        Assert.Equal(2 * seconds, _times["b"].Start.Seconds);
    }

    [Theory]
    [InlineData(-1e-6)]
    [InlineData(-1)]
    [InlineData(-1e6)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Seconds_WhenNegativeOrNotFinite_Throw(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>("seconds", () => Make("a").Over(seconds));
        Assert.Throws<ArgumentOutOfRangeException>("seconds", () => Make("a").After(seconds));
        Assert.Throws<ArgumentOutOfRangeException>("secondsApart", () => Animation.Staggered(seconds, Make("a")));
    }

    [Fact]
    public void With_WhenThereAreSeveral_IsForThePartsThatHaveNoneYet()
    {
        var parts = Animation.Together(Make("a"), Make("b").With(Easing.SpeedUp));
        _animator.Play(Animation.InTurn(parts, Make("c")).With(Easing.Linear));

        Assert.Equal(Easing.Linear, _times["a"].Ease);
        Assert.Equal(Easing.SpeedUp, _times["b"].Ease);
        Assert.Equal(Easing.Linear, _times["c"].Ease);
    }

    [Fact]
    public void With_WhenTheEasingGoesFromZeroToOneOrBack_IsAllowed()
    {
        Make("a").With(Easing.ThereAndBack);
        Make("b").With(t => Math.Sin(Math.PI / 2 * t));
        Make("c").With(t => Math.Sin(Math.PI * t)); // 1e-16 at 1, and not 0
        Make("d").With(t => t * t * (2.7 * t - 1.7)); // below 0 first, to take a run-up
    }

    [Fact]
    public void With_WhenTheEasingStartsOrEndsElsewhere_SaysWhatItGives()
    {
        var a = Make("a");

        Assert.Contains("gives 1 at 0", Assert.Throws<ArgumentException>(() => a.With(t => 1 - t)).Message);
        Assert.Contains("gives 2 at 1", Assert.Throws<ArgumentException>(() => a.With(t => 2 * t)).Message);
        Assert.Contains("gives NaN at 0", Assert.Throws<ArgumentException>(() => a.With(t => t / t)).Message);
        Assert.Throws<ArgumentException>(() => a.With(t => 1.000001 * t));
    }

    [Fact]
    public void Together_WhenAPartIsMissing_SaysWhichOne()
    {
        var error = Assert.Throws<ArgumentException>(() => Animation.Together(Make("a"), null!));

        Assert.Contains("animations[1]", error.Message);
    }

    [Fact]
    public void Together_WhenItIsEmpty_TakesNoTime()
    {
        var nothing = Animation.Together();

        _animator.Play(nothing);

        Assert.Equal(0, nothing.End?.Seconds);
        Assert.Empty(_times);
    }

    private Animation Make(string name) => _animator.Make(name, timing => _times.Add(name, timing));

    private (double Start, double End) TimeOf(string name) => (_times[name].Start.Seconds, _times[name].End.Seconds);
}
