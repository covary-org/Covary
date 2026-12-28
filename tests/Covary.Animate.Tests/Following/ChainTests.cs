using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Following;

/// <summary>
/// Things that follow each other in a long row. If each asked the one before it afresh, for each of its members, 30 in
/// a row would never be finished.
/// </summary>
public class ChainTests
{
    private const int Length = 30;

    private readonly Scene _scene = new();

    [Fact]
    public void PictureAt_WithManyGroupsInARow_PlacesEachBesideTheOneBefore()
    {
        var row = MakeRow(Length, () => Square(size: 1));

        _scene.Add(row);

        Assert.Equal(3 * Length, _scene.PictureAt(0).Pieces.Count);
        for (var k = 0; k < Length; k++) Near.Equal((3 * k, 0), row[k].Center);
    }

    [Fact]
    public void Center_WithRowsInRows_IsRight()
    {
        // 2 groups of 3 squares are 6 wide, 2 groups of 3 of those are 36, and 2 groups of 3 of those are 216
        var row = MakeRow(2, () => _scene.Group(MakeRow(2, () => _scene.Group(MakeRow(2, () => Square(size: 1))))));

        // the very first group has its middle at 0. The next one makes the two 1.5 to the right of that, and so on
        const double Middle = 1.5 + 9;
        Near.Equal(new Box(Middle - 54, -0.5, Middle + 54, 0.5), row[0].Bounds);
        Near.Equal(new Box(Middle + 54, -0.5, Middle + 162, 0.5), row[1].Bounds);

        // whatever is in the second goes with the first
        Drawable last = row[^1];
        while (last is Group group) last = group.Members[^1];
        Near.Equal((Middle + 162 - 0.5, 0), last.Center);
        row[0].Center += (0, 7);
        Near.Equal((Middle + 162 - 0.5, 7), last.Center);
    }

    [Fact]
    public void Bounds_OfFramesAroundFrames_GrowByEachMargin()
    {
        Drawable frame = Square(size: 1);
        for (var k = 0; k < Length; k++) frame = _scene.Rectangle(frame, margin: 0.5);

        Near.Equal(new Box(-0.5 - Length / 2, -0.5 - Length / 2, 0.5 + Length / 2, 0.5 + Length / 2), frame.Bounds);
    }

    [Fact]
    public void Center_WhenAnArrowJoinsArrowsThatJoinArrows_IsBetweenThem()
    {
        // each goes from the middle of the one before to a point beside it, so its own middle is halfway there
        Drawable last = _scene.Dot((0, 0), radius: 0);
        Point expected = (0, 0);
        for (var k = 0; k < Length; k++)
        {
            var next = Point.Polar(1, k);
            last = _scene.Segment(last, _scene.Dot(next, radius: 0));
            expected = (expected + next) / 2;
        }

        Near.Equal(expected, last.Center);
    }

    [Fact]
    public void Center_WhenTheFirstHasChanged_IsNeverAnOldAnswer()
    {
        var row = MakeRow(3, () => Square(size: 1));
        Near.Equal((6, 0), row[^1].Center);

        row[0].Center = (1, 1);
        Near.Equal((7, 1), row[^1].Center);
        row[1].Members[1].Scale = 2; // so all three are 4 wide, and not 3
        Near.Equal((8, 1), row[^1].Center);

        // the function reads what it has set itself
        _scene.Add(row);
        _scene.Play(row[0].Change(first =>
        {
            first.Center = (0, 0);
            Near.Equal((7, 0), row[^1].Center);
        }));
        Near.Equal((7.5, 0.5), _scene.At(0.5, () => row[^1].Center));

        // and so does one that draws, when it puts what it has made beside something else
        _scene.At(0, () =>
        {
            var (a, b) = (Square(size: 1), Square(size: 1));
            b.NextTo(a, Side.Right, gap: 0);
            Near.Equal((1, 0), b.Center);
            a.NextTo(row[0], Side.Right, gap: 0);
            Near.Equal((4, 1), b.Center);

            return 0;
        });
    }

    private Rectangle Square(double size) => _scene.Rectangle((0, 0), size, size);

    /// <summary>Things that stand side by side without a gap, each made of three in a row.</summary>
    private Group[] MakeRow(int count, Func<Drawable> make)
    {
        var row = new Group[count];
        for (var k = 0; k < count; k++)
        {
            Drawable[] three = [make(), make(), make()];
            three[0].NextTo(three[1], Side.Left, gap: 0);
            three[2].NextTo(three[1], Side.Right, gap: 0);
            row[k] = _scene.Group(three);
            if (k > 0) row[k].NextTo(row[k - 1], Side.Right, gap: 0);
        }

        return row;
    }
}
