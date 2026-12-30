using Covary.Animate.Morphing;

namespace Covary.Animate.Tests.Morphing;

public class CorrespondenceTests
{
    // from the bottom left, anticlockwise
    private static readonly Point[] Square = [(-1, -1), (1, -1), (1, 1), (-1, 1)];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void At_FromASquareToTheSameElsewhere_OnlyMovesItWhereverItStarts(int start)
    {
        Point[] other = [.. Square[start..], .. Square[..start]];
        other = [.. other.Select(point => point + (10, 4))];

        var halfway = Closed(Square, other).At(Square, other, 0.5);

        Near.Equal([.. Square.Select(point => point + (5, 2))], halfway);
    }

    [Fact]
    public void At_FromASquareToACircle_TakesCornersToTheDiagonals()
    {
        var circle = Circle(256, 1);
        var correspondence = Closed(Square, circle);

        // (1, 1) goes to (0.71, 0.71), and the middle of a side, which has no corner, to (1, 0)
        var halfway = correspondence.At(Square, circle, 0.5);
        var diagonal = (1 + Math.Sqrt(0.5)) / 2;

        Assert.Equal(256, halfway.Length); // each corner has its partner among the points of the circle
        Assert.Contains(halfway, point => point.IsNear((diagonal, diagonal)));
        Assert.Contains(halfway, point => point.IsNear((1, 0)));
        Assert.Equal(1, halfway.Max(point => point.X), 1e-2);
        AssertSameOutline(Square, correspondence.At(Square, circle, 0));
        AssertSameOutline(circle, correspondence.At(Square, circle, 1));
    }

    [Fact]
    public void At_FromATriangleToAStar_TakesItsCornersToTips()
    {
        var triangle = Circle(3, 1, start: Math.PI / 2);
        Point[] star = [.. Circle(10, 1, Math.PI / 2).Select((point, k) => k % 2 == 0 ? point : 0.4 * point)];
        Point[] tips = [star[0], star[4], star[6]];

        var halfway = Closed(triangle, star).At(triangle, star, 0.5);

        foreach (var (corner, tip) in triangle.Zip(tips))
            Assert.Contains(halfway, point => point.IsNear((corner + tip) / 2));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(-60)]
    [InlineData(70)]
    public void At_FromABarToOneThatIsTurned_TurnsItAndKeepsItsSize(double degrees)
    {
        Point[] bar = [(-3, -0.75), (3, -0.75), (3, 0.75), (-3, 0.75)];
        var angle = degrees * Math.PI / 180;
        Point[] turned = [.. bar.Select(point => point.Rotated(angle) + (4, 0))];

        var halfway = Closed(bar, turned).At(bar, turned, 0.5);

        Near.Equal([.. bar.Select(point => point.Rotated(angle / 2) + (2, 0))], halfway);
    }

    [Fact]
    public void At_FromABarThatLiesToOneThatStands_MakesItLessWideAndHigher()
    {
        Point[] lying = [(-3, -1), (3, -1), (3, 1), (-3, 1)];
        Point[] standing = [(-1, -3), (1, -3), (1, 3), (-1, 3)];

        Near.Equal([(-2, -2), (2, -2), (2, 2), (-2, 2)], Closed(lying, standing).At(lying, standing, 0.5));
    }

    [Fact]
    public void At_IfOneIsClockwise_DoesNotTurnItOver()
    {
        Point[] clockwise = [.. Square.Reverse()];

        // with a point going to the one with the same number, two would swap and it would be a line halfway
        Near.Equal(Square, Closed(Square, clockwise).At(Square, clockwise, 0.5));
    }

    [Fact]
    public void At_FromCirclesOfDifferentSizesAndCounts_StaysACircle()
    {
        var (small, large) = (Circle(60, 1), Circle(256, 3, start: 1));

        // a circle has no corners, so any start would do, but one that is a quarter off would make it smaller
        var halfway = Closed(small, large).At(small, large, 0.5);

        Assert.All(halfway, point => Assert.Equal(2, point.Length, 0.01));
    }

    [Fact]
    public void At_FromAPointThatHasNotGrownYet_GrowsEvenly()
    {
        Point[] point = [.. Enumerable.Repeat(new Point(5, 5), 8)];

        var halfway = Closed(point, Square).At(point, Square, 0.5);

        Assert.Equal(new Box(2, 2, 3, 3), Box.Around(halfway));
    }

    [Fact]
    public void At_BetweenGraphsWithAsManyPoints_MovesEachUpOrDown()
    {
        var x = Enumerable.Range(0, 20).Select(k => k / 4.0).ToArray();
        Point[] flat = [.. x.Select(at => new Point(at, 0))];
        Point[] steep = [.. x.Select(at => new Point(at, at * at))];

        // along the length of the curves they would go to the side as well
        Near.Equal([.. x.Select(at => new Point(at, at * at / 4))], Open(flat, steep).At(flat, steep, 0.25));
    }

    [Fact]
    public void At_BetweenLinesWithOtherNumbersOfPoints_GoesByTheLength()
    {
        Point[] straight = [(0, 0), (4, 0)];
        Point[] bent = [(0, 0), (1, 0), (1, 3)];

        // the corner is a quarter of the way along
        Near.Equal([(0, 0), (1, 0), (2.5, 1.5)], Open(straight, bent).At(straight, bent, 0.5));
        Near.Equal(bent, Open(straight, bent).At(straight, bent, 1));
    }

    [Fact]
    public void At_BetweenSegmentsInOppositeDirections_OnlyKeepsTheDirectionIfItCanBeSeen()
    {
        Point[] one = [(-1, 0), (1, 0)];
        Point[] other = [(1, 0), (-1, 0)];

        Near.Equal(one, Open(one, other).At(one, other, 0.5));

        // as arrows it is half a turn, on which it stays as long as it is
        var arrows = Correspondence.Between(new(one, false), new(other, false), fromIsOrdered: true, toIsOrdered: true);
        var halfway = arrows.At(one, other, 0.5);
        Assert.Equal((0, 2), (Math.Round(halfway[0].X, 12), Math.Round((halfway[1] - halfway[0]).Length, 12)));

        // if only the second has a head, the line goes towards that
        var toArrow = Correspondence.Between(new(one, false), new(other, false), toIsOrdered: true);
        Near.Equal(other, toArrow.At(one, other, 0.5));
    }

    [Fact]
    public void At_BetweenArrowsFromOnePoint_KeepsThatWhereItIs()
    {
        Point tail = (2, 1);
        Point[] right = [tail, tail + (4, 0)];
        Point[] up = [tail, tail + (0, 2)];
        Point[] back = [tail, tail + Point.Polar(2, 2 * Math.PI / 3)];

        // up to a right angle the tip goes straight. For 120 degrees it turns, and is 3 long halfway
        Near.Equal([tail, tail + (2, 1)], Halfway(right, up));
        Near.Equal([tail, tail + Point.Polar(3, Math.PI / 3)], Halfway(right, back));

        static Point[] Halfway(Point[] from, Point[] to) =>
            Correspondence.Between(new(from, false), new(to, false), true, true).At(from, to, 0.5);
    }

    [Fact]
    public void At_WhenTheFirstHasTurnedMeanwhile_DoesNotLetItsPointsMeet()
    {
        var circle = Circle(64, 1);
        var correspondence = Closed(Square, circle);

        // half a turn would take each corner to the other side of the circle, and all through the middle
        Point[] turned = [.. Square.Select(point => point.Rotated(Math.PI))];
        var halfway = correspondence.At(turned, circle, 0.5, turn: -Math.PI);

        Assert.All(halfway, point => Assert.InRange(point.Length, 0.99, 1.3));
        AssertSameOutline(turned, correspondence.At(turned, circle, 0, turn: -Math.PI));
        AssertSameOutline(circle, correspondence.At(turned, circle, 1, turn: -Math.PI));
    }

    [Fact]
    public void At_ForDashes_StartsWhereTheLinesDo()
    {
        var circle = Circle(16, 1);
        var correspondence =
            Correspondence.Between(new(Square, true), new(circle, true), fromIsOrdered: true, toIsOrdered: true);

        Near.Equal(Square[0], correspondence.At(Square, circle, 0)[0]);
        Near.Equal(circle[0], correspondence.At(Square, circle, 1)[0]);
        AssertSameOutline(circle, correspondence.At(Square, circle, 1));

        // if only one has any, the start of that one counts all the time
        var toDashes = Correspondence.Between(new(Square, true), new(circle, true), toIsOrdered: true);
        Near.Equal(circle[0], toDashes.At(Square, circle, 1)[0]);
        Near.Equal((1, 0), toDashes.At(Square, circle, 0.5)[0]);
    }

    [Theory]
    [InlineData(1, 0, -1)] // forwards along the lower side
    [InlineData(3, -1, 0)] // back along the left one, and not over the three others
    public void At_ForDashesThatStartAtAnotherCorner_MovesTheStartTheShorterWay(int start, double x, double y)
    {
        Point[] other = [.. Square[start..], .. Square[..start]];
        var correspondence =
            Correspondence.Between(new(Square, true), new(other, true), fromIsOrdered: true, toIsOrdered: true);

        Near.Equal((x, y), correspondence.At(Square, other, 0.5)[0]);
    }

    [Fact]
    public void At_ForManyShapes_IsEachOfThemAtItsEnd()
    {
        // of 1 to 60 points, with some in one place, clockwise and not, far off, tiny and large
        var random = new Random(1);
        for (var round = 0; round < 15; round++)
        {
            var (from, to) = (Shape(), Shape());

            var correspondence = Closed(from, to);

            AssertSameOutline(from, correspondence.At(from, to, 0));
            AssertSameOutline(to, correspondence.At(from, to, 1));
        }

        Point[] Shape()
        {
            var size = Math.Pow(10, random.Next(-3, 4));
            Point middle = (random.Next(-9, 9), random.Next(-9, 9));
            var points = Enumerable.Range(0, random.Next(3, 60))
                .Select(_ => middle + size * new Point(random.Next(-5, 6), random.Next(-5, 6)))
                .ToArray();

            return random.Next(4) == 0 ? Circle(random.Next(3, 200), size) : points;
        }
    }

    [Fact]
    public void FindCorners_FindsThoseOfAPolygonAndNoneOnACircle()
    {
        // an octagon turns by 45 degrees at each of its corners, and a circle by 5 at each point
        Assert.Equal(8, CountFor(8));
        Assert.Equal(0, CountFor(72));

        // so one octagon turns into another corner by corner, however many points lie on its sides
        Point[] octagon = Circle(8, 1);
        Point[] refined =
            [.. octagon.SelectMany((point, k) => new[] { point, Point.Lerp(point, octagon[(k + 1) % 8], 0.3) })];
        var halfway = Closed(octagon, refined).At(octagon, refined, 0.5);
        Assert.All(octagon, corner => Assert.Contains(halfway, point => point.IsNear(corner)));

        static int CountFor(int count) => new MeasuredLine(Circle(count, 1), isClosed: true)
            .FindCorners(Correspondence.SmallestTurn).Count;
    }

    private static Point[] Circle(int count, double radius, double start = 0) =>
        [.. Enumerable.Range(0, count).Select(k => Point.Polar(radius, start + 2 * Math.PI * k / count))];

    private static Correspondence Closed(Point[] from, Point[] to) =>
        Correspondence.Between(new(from, isClosed: true), new(to, isClosed: true));

    private static Correspondence Open(Point[] from, Point[] to) =>
        Correspondence.Between(new(from, isClosed: false), new(to, isClosed: false));

    /// <summary>Whether a line has all of the points in their order, and no other place.</summary>
    private static void AssertSameOutline(Point[] expected, Point[] actual)
    {
        var tolerance = 1e-9 * Math.Max(1, expected.Max(point => point.Length));
        foreach (var point in expected) Assert.InRange(actual.Min(other => (other - point).Length), 0, tolerance);
        foreach (var place in actual)
        {
            Assert.InRange(
                expected.Index().Min(it => DistanceTo(place, it.Item, expected[(it.Index + 1) % expected.Length])),
                0,
                tolerance);
        }

        Assert.Equal(LengthOf(expected), LengthOf(actual), 1e-9 * LengthOf(expected));
    }

    private static double LengthOf(Point[] points) =>
        points.Select((point, k) => (points[(k + 1) % points.Length] - point).Length).Sum();

    private static double DistanceTo(Point point, Point from, Point to)
    {
        var side = to - from;
        var along = side.Length > 0 ? Math.Clamp((point - from).Dot(side) / side.Dot(side), 0, 1) : 0;

        return (point - from - along * side).Length;
    }
}
