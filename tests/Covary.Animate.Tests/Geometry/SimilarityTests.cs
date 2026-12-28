using Covary.Animate.Geometry;

namespace Covary.Animate.Tests.Geometry;

public class SimilarityTests
{
    // scales by 2, then a quarter turn, then 3 to the right
    private readonly Similarity _map = new((3, 0), Math.PI / 2, 2);

    [Fact]
    public void Map_WhenGivenAPoint_ScalesTurnsAndThenMoves()
    {
        Near.Equal((3, 0), _map.Map((0, 0)));
        Near.Equal((3, 2), _map.Map((1, 0)));
        Near.Equal((1, 0), _map.Map((0, 1)));
    }

    [Fact]
    public void MapBack_WhenGivenAnImage_FindsThePoint()
    {
        Near.Equal((1, 0), _map.MapBack((3, 2)));
        Near.Equal((0.3, -0.8), _map.MapBack(_map.Map((0.3, -0.8))));
    }

    [Fact]
    public void After_WhenGivenAnother_DoesThatFirst()
    {
        var first = new Similarity((1, 1), 0.4, 0.5);

        var both = _map.After(first);

        Near.Equal(_map.Map(first.Map((0.7, 2))), both.Map((0.7, 2)));
        Assert.Equal((Math.PI / 2 + 0.4, 1), (both.Angle, both.Scale));
    }

    [Fact]
    public void ScaleAbout_WhenMapped_LeavesThatPoint()
    {
        var shrink = Similarity.ScaleAbout((1, 2), 0.5);

        Near.Equal((1, 2), shrink.Map((1, 2)));
        Near.Equal((2, 2), shrink.Map((3, 2)));
    }

    [Fact]
    public void MapBackArrow_WhenGivenAnArrow_LeavesOutTheMove() =>
        Near.Equal((1, 0), _map.MapBackArrow(_map.Map((4, 5)) - _map.Map((3, 5))));
}
