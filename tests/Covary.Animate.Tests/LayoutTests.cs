using Covary.Animate.Shapes;

namespace Covary.Animate.Tests;

public class LayoutTests
{
    private readonly Scene _scene = new();

    [Fact]
    public void Row_WhenThingsHaveDifferentWidths_LeavesTheSameGapBetweenThemAroundThePoint()
    {
        // 1 + 3 + 2 wide with two gaps of 0.5, so it goes from -3.5 to 3.5 around 0
        var row = _scene.Row((0, 2), [Box(1, 1), Box(3, 2), Box(2, 1)], gap: 0.5);

        Near.Equal([(-3, 2), (-0.5, 2), (2.5, 2)], CentersOf(row));
        Near.Equal((0, 2), row.Center);
    }

    [Fact]
    public void Row_WhenAligned_IsLevelAtThatEdge()
    {
        var above = _scene.Row((0, 0), [Box(1, 1), Box(1, 3)], gap: 1, align: Side.Above);
        var below = _scene.Row((0, 0), [Box(1, 1), Box(1, 3)], gap: 1, align: Side.Below);

        Near.Equal([(-1, 1), (1, 0)], CentersOf(above));
        Near.Equal([(-1, -1), (1, 0)], CentersOf(below));
    }

    [Fact]
    public void Column_WhenAligned_GoesDownAndIsLevelAtThatEdge()
    {
        var left = _scene.Column((1, 0), [Box(2, 1), Box(4, 2)], gap: 0.5, align: Side.Left);
        var right = _scene.Column((1, 0), [Box(2, 1), Box(4, 2)], gap: 0.5, align: Side.Right);

        Near.Equal([(0, 1.25), (1, -0.75)], CentersOf(left));
        Near.Equal([(2, 1.25), (1, -0.75)], CentersOf(right));
    }

    [Fact]
    public void Row_WhenItHasWordsWithAnAnchor_GoesByTheirBoxes()
    {
        var word = _scene.Text((5, 5), "anchored", anchor: Side.Left);
        var other = _scene.Text((0, 0), "not");

        _scene.Row((0, 0), [word, other], gap: 0.3);

        Assert.Equal(0.3, other.Bounds.Left - word.Bounds.Right, 1e-12);
        Assert.Equal(0, word.Bounds.Center.Y, 1e-12);
    }

    [Fact]
    public void Row_WhenAMemberIsAGroupWhoseMembersHaveMoved_GoesByItsBoxOfNow()
    {
        var (one, other) = (Box(1, 1), Box(1, 1));
        var pair = _scene.Group(one, other);
        other.Center = (3, 0); // the box goes from -0.5 to 3.5 now

        _scene.Row((0, 0), new Drawable[] { pair, Box(2, 1) }, gap: 1);

        Near.Equal([(-3, 0), (0, 0)], CentersOf(pair));
    }

    [Fact]
    public void Row_WhenItIsOnAPlaneWithALargeUnit_LeavesAGapInUnitsOfTheScene()
    {
        var plane = _scene.Plane((-5, 5), (-5, 5), center: (1, 0), unit: 2);

        var row = plane.Row((0, 0), [plane.Rectangle((0, 0), 1, 1), plane.Rectangle((0, 0), 1, 1)], gap: 0.5);

        // 2 wide each on the scene
        Assert.Equal(0.5, row[1].Bounds.Left - row[0].Bounds.Right, 1e-12);
        Near.Equal((1, 0), row.Bounds.Center);
    }

    [Fact]
    public void Row_AfterThat_LetsItsMembersMoveFreely()
    {
        var row = _scene.Row((0, 0), [Box(1, 1), Box(1, 1)], gap: 1);
        _scene.Add(row);

        _scene.Play(row[0].MoveTo((5, 1)), row[1].Pulse());

        Near.Equal([(5, 1), (1, 0)], CentersOf(row));
    }

    [Fact]
    public void Row_InALive_IsPlacedAgainForEachPicture()
    {
        var width = _scene.Number(1);
        var live = _scene.Live(() => _scene.Row((0, 0), [Box(width, 1), Box(1, 1)], gap: 0));
        _scene.Add(live);

        _scene.Play(width.To(3));

        Near.Equal(new Box(-1, -0.5, 1, 0.5), _scene.At(0, () => live.Bounds));
        Near.Equal(new Box(-2, -0.5, 2, 0.5), live.Bounds);
    }

    [Fact]
    public void Row_WithNothingInIt_IsAnEmptyGroup() =>
        Assert.Empty(_scene.Row((0, 0), Array.Empty<Rectangle>()).Members);

    [Fact]
    public void Table_WhenCellsHaveDifferentSizes_LinesUpItsRowsAndColumns()
    {
        // the columns are 3 and 2 wide, and the rows 1 and 2 high, so with the gaps it is 6 by 3.5
        var table = _scene.Table(
            (0, 0), [[Box(1, 1), Box(2, 1)], [Box(3, 1), Box(1, 2)]], columnGap: 1, rowGap: 0.5,
            align: [Side.Left, null]);

        Near.Equal([(-2.5, 1.25), (2, 1.25)], CentersOf(table[0]));
        Near.Equal([(-1.5, -0.75), (2, -0.75)], CentersOf(table[1]));
    }

    [Fact]
    public void Table_WhenOneRowMovesAndComesInAlone_LeavesTheOthers()
    {
        var table = _scene.Table((0, 0), [[Box(1, 1)], [Box(1, 1)]], rowGap: 1);
        _scene.Play(table[1].FadeIn());

        _scene.Play(table[1].MoveBy((2, 0)));

        Near.Equal((2, -1), table[1][0].Center);
        Near.Equal((0, 1), table[0][0].Center);
        Assert.Single(_scene.PictureAt(2).Pieces);
    }

    [Fact]
    public void Table_WhenCellsAreOfDifferentKinds_IsAGroupOfGroups()
    {
        Group<Group> table = _scene.Table(
            (0, 0), [[Box(1, 1), _scene.Dot((0, 0))], [_scene.Text((0, 0), "a"), Box(1, 1)]]);

        Assert.IsType<Dot>(table[0][1]);
    }

    [Fact]
    public void Table_WhenRowsHaveDifferentLengths_ThrowsAndSaysWhich()
    {
        var error = Assert.Throws<ArgumentException>(
            () => _scene.Table((0, 0), [[Box(1, 1), Box(1, 1)], [Box(1, 1)]]));

        Assert.Contains("rows[1] has 1 things in it, and rows[0] has 2", error.Message);
    }

    [Fact]
    public void Table_WhenAlignIsForAnotherNumberOfColumns_Throws() =>
        Assert.Throws<ArgumentException>(() => _scene.Table((0, 0), [[Box(1, 1), Box(1, 1)]], align: [Side.Left]));

    [Fact]
    public void Table_WhenAThingIsInTwoRows_Throws()
    {
        var box = Box(1, 1);

        Assert.Throws<ArgumentException>(() => _scene.Table((0, 0), [[box], [box]]));
    }

    [Theory]
    [InlineData(Side.Left)]
    [InlineData(Side.Right)]
    [InlineData(Side.Inside)]
    public void Row_WhenAlignedAtASideThatMeansNothing_Throws(Side side) =>
        Assert.Throws<ArgumentException>(() => _scene.Row((0, 0), [Box(1, 1)], align: side));

    [Theory]
    [InlineData(Side.Above)]
    [InlineData(Side.Below)]
    [InlineData(Side.Inside)]
    public void Column_WhenAlignedAtASideThatMeansNothing_Throws(Side side) =>
        Assert.Throws<ArgumentException>(() => _scene.Column((0, 0), [Box(1, 1)], align: side));

    [Fact]
    public void Row_WhenAMemberCannotBePutAnywhere_ThrowsAndSaysWhy()
    {
        var (one, other) = (Box(1, 1), Box(1, 1));
        var plane = _scene.Plane((-1, 1), (-1, 1));

        Assert.Throws<InvalidOperationException>(() => _scene.Row((0, 0), [_scene.Arrow(one, other)]));
        Assert.Throws<ArgumentException>(() => _scene.Row((0, 0), new Drawable[] { plane, plane.Dot((0, 0)) }));
        Assert.Throws<ArgumentException>(() => _scene.Row((0, 0), [_scene.Row((0, 0), [one])[0]]));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Row((0, 0), [other], gap: -1));
    }

    private Rectangle Box(double width, double height) => _scene.Rectangle((0, 0), width, height);

    private static Point[] CentersOf(Group group) => [.. group.Members.Select(member => member.Center)];
}
