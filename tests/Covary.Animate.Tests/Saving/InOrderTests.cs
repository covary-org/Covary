using Covary.Animate.Saving;

namespace Covary.Animate.Tests.Saving;

public class InOrderTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ForEach_WhenLaterOnesAreFinishedFirst_UsesThemInOrder(int atOnce)
    {
        var used = new List<int>();

        // every third one is slow
        InOrder.ForEach(Enumerable.Range(0, 12), atOnce, MakeSlowly, used.Add);

        Assert.Equal(Enumerable.Range(0, 12), used);

        static int MakeSlowly(int number)
        {
            Thread.Sleep(number % 3 == 0 ? 5 : 0);

            return number;
        }
    }

    [Fact]
    public void ForEach_WhenTheUseIsSlow_NeverHasMoreThanItMay()
    {
        var (started, finished, most) = (0, 0, 0);

        InOrder.ForEach(Enumerable.Range(0, 20), atOnce: 3, _ => Interlocked.Increment(ref started), _ =>
        {
            Thread.Sleep(2);
            most = Math.Max(most, Volatile.Read(ref started) - finished);
            finished++;
        });

        Assert.Equal((20, 20), (started, finished));
        Assert.InRange(most, 1, 3);
    }

    [Fact]
    public void ForEach_WhenOneFails_HasUsedThoseBeforeItAndWaitsForTheRest()
    {
        var used = new List<int>();
        var running = 0;

        var error = Assert.Throws<InvalidOperationException>(
            () => InOrder.ForEach(Enumerable.Range(0, 20), atOnce: 4, Make, used.Add));

        Assert.Equal("no 5", error.Message);
        Assert.Equal([0, 1, 2, 3, 4], used);
        Assert.Equal(0, Volatile.Read(ref running));

        int Make(int number)
        {
            Interlocked.Increment(ref running);
            try
            {
                Thread.Sleep(number > 5 ? 10 : 0);
                if (number >= 5) throw new InvalidOperationException($"no {number}");

                return number;
            }
            finally
            {
                Interlocked.Decrement(ref running);
            }
        }
    }
}
