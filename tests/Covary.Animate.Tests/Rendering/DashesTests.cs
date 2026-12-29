using Covary.Animate.Rendering;

namespace Covary.Animate.Tests.Rendering;

public class DashesTests
{
    private static readonly Box Seen = new(0, 0, 200, 200);

    [Fact]
    public void Cut_WhenTheLineIsStraight_LeavesAGapAfterEachDash() => AssertNear(
        [[(0, 5), (14, 5)], [(24, 5), (38, 5)], [(48, 5), (50, 5)]],
        Dashes.Cut([(0, 5), (50, 5)], dash: 14, gap: 10, Seen));

    [Fact]
    public void Cut_WhenADashMeetsACorner_BendsItThere() => AssertNear(
        [[(0, 0), (6, 0)], [(8, 0), (10, 0), (10, 4)], [(10, 6), (10, 10)]],
        Dashes.Cut([(0, 0), (10, 0), (10, 10)], dash: 6, gap: 2, Seen));

    [Fact]
    public void Cut_WhenADashEndsAtACorner_DoesNotJoinItToTheNext() => AssertNear(
        [[(0, 0), (6, 0)], [(6, 2), (6, 8)]],
        Dashes.Cut([(0, 0), (6, 0), (6, 8)], dash: 6, gap: 2, Seen));

    [Fact]
    public void Cut_WhenTheLineGoesFarBeyondThePicture_HasOnlyTheDashesInIt()
    {
        // one begins at each multiple of 20, and -1e9 is one of them. So is 200, where it leaves
        var dashes = Dashes.Cut([(-1e9, 100), (1e9, 100)], dash: 10, gap: 10, Seen);

        AssertNear(
            [.. Enumerable.Range(0, 10).Select(k => (Point[])[(20 * k, 100), (20 * k + 10, 100)])], dashes);
    }

    [Fact]
    public void Cut_WhenTheLineComesBackIntoThePicture_StartsANewDash()
    {
        // out at x = 200 and in again, all within one dash
        var dashes = Dashes.Cut([(150, 50), (250, 50), (250, 60), (150, 60)], dash: 1000, gap: 1, Seen);

        AssertNear([[(150, 50), (200, 50)], [(200, 60), (150, 60)]], dashes);
    }

    [Fact]
    public void Cut_WhenTheLineIsBesideThePicture_IsNothing() =>
        Assert.Empty(Dashes.Cut([(-50, -5), (300, -5)], dash: 10, gap: 10, Seen));

    private static void AssertNear(Point[][] expected, IReadOnlyList<IReadOnlyList<Point>> dashes)
    {
        Assert.Equal(expected.Select(dash => dash.Length), dashes.Select(dash => dash.Count));

        // a billion pixels away, a double has steps of 1e-7
        foreach (var (a, b) in expected.SelectMany(it => it).Zip(dashes.SelectMany(it => it)))
            Assert.InRange((a - b).Length, 0, 1e-6);
    }
}
