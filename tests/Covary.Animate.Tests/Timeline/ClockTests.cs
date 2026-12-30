using Covary.Animate.Timeline;

namespace Covary.Animate.Tests.Timeline;

public class ClockTests
{
    [Fact]
    public void FromSeconds_WhenDoublesDisagree_GivesTheSameMoment()
    {
        Assert.NotEqual(0.3, 0.1 + 0.2);
        Assert.Equal(Moment.FromSeconds(0.3), Moment.FromSeconds(0.1 + 0.2));
        Assert.Equal(300_000, Moment.FromSeconds(0.3).Microseconds);
        Assert.Equal(0.3, Moment.FromSeconds(0.1 + 0.2).Seconds);
    }

    [Fact]
    public void Now_WhenNothingIsDrawn_IsTheTimeReached()
    {
        var clock = new Clock();
        Assert.Equal(0, clock.Now.Seconds);

        clock.AdvanceTo(Moment.FromSeconds(2));

        Assert.Equal(2, clock.Now.Seconds);
    }

    [Fact]
    public void AdvanceTo_WhenTheTimeHasPassed_ChangesNothing()
    {
        var clock = new Clock();
        clock.AdvanceTo(Moment.FromSeconds(2));

        clock.AdvanceTo(Moment.FromSeconds(1));

        Assert.Equal(2, clock.Reached.Seconds);
    }

    [Fact]
    public void At_WhileItReads_IsTheTimeOfThePicture()
    {
        var clock = new Clock();
        clock.AdvanceTo(Moment.FromSeconds(5));

        var (before, inside, after, reached) = clock.At(Moment.FromSeconds(1), () => (
            clock.Now.Seconds,
            clock.At(Moment.FromSeconds(3), () => clock.Now.Seconds),
            clock.Now.Seconds,
            clock.Reached.Seconds));

        Assert.Equal((1, 3, 1, 5), (before, inside, after, reached));
        Assert.Equal(5, clock.Now.Seconds);
    }

    [Fact]
    public void At_WhenTheFunctionThrows_GoesBackToTheScript()
    {
        var clock = new Clock();

        Assert.Throws<FormatException>(() => clock.At<int>(Moment.FromSeconds(1), () => throw new FormatException()));

        Assert.Equal(0, clock.Now.Seconds);
        clock.RefuseWhileDrawing("Anything");
    }

    [Fact]
    public void At_WhenPicturesAreDrawnSideBySide_GivesEachItsOwnTime()
    {
        var clock = new Clock();
        using var bothAreDrawing = new Barrier(participantCount: 2);
        var seen = new double[2];

        // threads of our own, because the pool may run both on one, where they would wait for each other for ever
        var threads = Enumerable.Range(0, 2).Select(i => new Thread(() => clock.At(Moment.FromSeconds(i + 1), () =>
        {
            bothAreDrawing.SignalAndWait();

            return seen[i] = clock.Now.Seconds;
        }))).ToArray();
        foreach (var thread in threads) thread.Start();
        foreach (var thread in threads) thread.Join();

        Assert.Equal([1, 2], seen);
    }

    [Fact]
    public void AdvanceTo_InsideAFunctionThatDraws_Throws()
    {
        var clock = new Clock();

        Assert.Throws<InvalidOperationException>(() => clock.At(Moment.FromSeconds(1), () =>
        {
            clock.AdvanceTo(Moment.FromSeconds(2));

            return 0;
        }));
        Assert.Equal(0, clock.Reached.Seconds);
    }
}
