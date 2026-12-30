using Covary.Animate.Timeline;

namespace Covary.Animate.Tests.Timeline;

public class TrackTests
{
    private readonly Clock _clock = new();
    private readonly Track<double> _track;

    public TrackTests() => _track = MakeTrack(_clock);

    [Fact]
    public void At_WhenItGoesFromOneValueToAnother_IsInBetweenOnTheWay()
    {
        // 10 until 1 s, then 4 more in each of 2 seconds
        _track.ChangeTo(18, Between(1, 3));

        Assert.Equal([10, 10, 12, 14, 18, 18], new[] { 0, 1, 1.5, 2, 3, 100 }.Select(ValueAt));
    }

    [Fact]
    public void At_WhenItHasAnEasing_FollowsIt()
    {
        _track.ChangeTo(20, Between(0, 1) with { Ease = Easing.SpeedUp });

        Assert.Equal(11.25, ValueAt(0.5)); // an eighth of the way
    }

    [Fact]
    public void At_WhenTheEasingComesBack_EndsWhereItStarted()
    {
        _track.ChangeTo(20, Between(0, 2) with { Ease = Easing.ThereAndBack });

        Assert.Equal([10, 20, 10, 10], new double[] { 0, 1, 2, 3 }.Select(ValueAt));
    }

    [Fact]
    public void Change_WhenItIsByAnAmount_StartsFromWhereTheOneBeforeEnded()
    {
        _track.ChangeTo(5, Between(0, 1));
        MoveBy(1, Between(1, 2));

        Assert.Equal([5, 5.5, 6], new[] { 1, 1.5, 2 }.Select(ValueAt));
    }

    [Fact]
    public void Change_WhenAnEarlierOneIsAddedLater_StillStartsFromWhereThatEnds()
    {
        MoveBy(1, Between(3, 4));
        MoveBy(1, Between(5, 6));
        _track.ChangeTo(5, Between(0, 1));

        Assert.Equal([5, 6, 7], new double[] { 1, 4, 6 }.Select(ValueAt));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1e-6)]
    [InlineData(1e6)]
    public void Change_WhenTwoOnlyTouch_AllowsBoth(double unit)
    {
        _track.ChangeTo(1, Between(1 * unit, 2 * unit));

        _track.ChangeTo(0, Between(0, 1 * unit));
        _track.ChangeTo(2, Between(2 * unit, 3 * unit));

        Assert.Equal([0, 1, 2], new[] { 1, 2, 3 }.Select(i => ValueAt(i * unit)));
    }

    [Theory]
    [InlineData(0, 2)] // over its start
    [InlineData(1.2, 1.8)] // inside
    [InlineData(2.9, 4)] // over its end
    [InlineData(0, 4)] // all around
    [InlineData(1, 3)] // the same time
    [InlineData(2.999999, 4)] // by a microsecond
    [InlineData(0, 1.000001)]
    public void Change_WhenItIsChangingAlready_NamesBothTimes(double start, double end)
    {
        _track.ChangeTo(1, Between(1, 3));

        var error = Assert.Throws<InvalidOperationException>(() => _track.ChangeTo(2, Between(start, end)));

        Assert.Equal(
            $"Dot.Opacity already changes from 1 s to 3 s, so it cannot also change {Between(start, end)}. "
            + "Let one wait for the other, such as in a Play of its own",
            error.Message);
        Assert.Equal(1, ValueAt(10));
    }

    [Theory]
    [InlineData(1)] // it would hide the whole change that started with it
    [InlineData(2)]
    public void Now_WhenSetDuringAChange_NamesBothTimes(double time)
    {
        _track.ChangeTo(1, Between(1, 3));
        _clock.AdvanceTo(Moment.FromSeconds(time));

        var error = Assert.Throws<InvalidOperationException>(() => _track.Now = 5);

        Assert.Contains($"from 1 s to 3 s, so it cannot also change at {time} s", error.Message);
    }

    [Fact]
    public void Change_WhenItWouldPassOverAJump_Throws()
    {
        _track.ChangeTo(1, Timing.Jump(Moment.FromSeconds(1)));

        Assert.Throws<InvalidOperationException>(() => _track.ChangeTo(2, Between(0.5, 1.5)));

        _track.ChangeTo(0, Between(0, 1));
        _track.ChangeTo(2, Between(1, 2));
        Assert.Equal([5, 1, 2], new[] { 0.5, 1, 2 }.Select(ValueAt));
    }

    [Fact]
    public void Now_WhenSet_JumpsThereAndTheLastOneCounts()
    {
        _clock.AdvanceTo(Moment.FromSeconds(1));
        _track.Now = 3;
        _track.Now = 4;

        Assert.Equal(4, _track.Now);
        Assert.Equal([10, 4, 4], new[] { 0.999999, 1, 2 }.Select(ValueAt));
    }

    [Fact]
    public void Now_WhenAPictureIsDrawn_IsTheValueAtItsTime()
    {
        _track.ChangeTo(20, Between(0, 2));
        _clock.AdvanceTo(Moment.FromSeconds(2));

        Assert.Equal(20, _track.Now);
        Assert.Equal(15, _clock.At(Moment.FromSeconds(1), () => _track.Now));
    }

    [Fact]
    public void Now_WhenSetInsideAFunctionThatDraws_ThrowsAndChangesNothing()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => _clock.At(Moment.FromSeconds(1), () => _track.Now = 3));

        Assert.StartsWith("Setting Dot.Opacity", error.Message);
        Assert.Equal(10, ValueAt(1));
    }

    [Fact]
    public void At_WhenTheEasingGivesNoNumberOnTheWay_SaysWhere()
    {
        // 0 at 0 and 1 at 1, and the root of a negative number in the middle
        static double Broken(double t) => Math.Sqrt(t * (4 * t - 3));

        _track.ChangeTo(20, Between(0, 1) with { Ease = Broken });

        Assert.Equal(20, ValueAt(1));
        Assert.Contains("NaN at 0.5", Assert.Throws<InvalidOperationException>(() => ValueAt(0.5)).Message);
    }

    [Fact]
    public void Now_WhenSetInTheFunctionThatItWasMadeIn_BeginsWithThat()
    {
        var made = _clock.At(Moment.FromSeconds(1), () =>
        {
            var track = MakeTrack(_clock);
            track.Now = 3;
            track.Now = 4;
            Assert.Equal((4, 4), (track.Now, track.At(Moment.FromSeconds(0))));

            // what is asked in it is another function
            Assert.Throws<InvalidOperationException>(() => _clock.At(Moment.FromSeconds(1), () => track.Now = 5));

            return track;
        });

        Assert.Throws<InvalidOperationException>(() => _clock.At(Moment.FromSeconds(1), () => made.Now = 5));
        Assert.Equal(4, made.Now);
    }

    [Fact]
    public void KeepStill_WhenAChangeOverlaps_ThrowsWhicheverComesFirst()
    {
        _track.ChangeTo(5, Between(0, 2));
        _track.KeepStill(Between(2, 4)); // they only touch

        var error = Assert.Throws<InvalidOperationException>(() => _track.KeepStill(Between(1, 2)));
        Assert.Contains("Dot.Opacity has to stand still from 1 s to 2 s", error.Message);
        Assert.Contains("it changes from 0 s to 2 s", error.Message);

        error = Assert.Throws<InvalidOperationException>(() => _track.ChangeTo(6, Between(3, 5)));
        Assert.Contains("Dot.Opacity has to stand still until 4 s", error.Message);
        _track.ChangeTo(6, Between(4, 5));
        Assert.Equal(6, ValueAt(5));
    }

    [Fact]
    public void KeepStill_WhenItIsForAMoment_OnlyFixesWhatComesBefore()
    {
        _track.ChangeTo(5, Between(0, 2));

        _track.KeepStill(Timing.Jump(Moment.FromSeconds(3)));

        Assert.Throws<InvalidOperationException>(() => _track.ChangeTo(6, Between(2, 4)));
        _track.ChangeTo(6, Between(3, 4));
    }

    private static Track<double> MakeTrack(Clock clock) =>
        new("Dot.Opacity", initial: 10, clock, new ShortMemory(clock), double.Lerp);

    private void MoveBy(double amount, Timing timing) =>
        _track.Change((from, fraction) => from + fraction * amount, timing);

    private double ValueAt(double seconds) => _track.At(Moment.FromSeconds(seconds));

    private static Timing Between(double start, double end) =>
        new(Moment.FromSeconds(start), Moment.FromSeconds(end), Easing.Linear);
}
