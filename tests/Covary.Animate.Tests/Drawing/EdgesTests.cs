using Covary.Animate.Drawing;
using Covary.Animate.Geometry;

namespace Covary.Animate.Tests.Drawing;

public class EdgesTests
{
    private static readonly Stroke Thin = new(SceneColor.Blue, 4);

    // from -2 to 2 and from -1 to 1
    private static readonly Edges Flat = new(4, 2, Similarity.Identity);

    [Fact]
    public void Cut_ForALineThatLeavesAndComesBack_GivesWhatIsInside()
    {
        // goes out at the top at (1, 1), comes back at the right at (2, 0.5), and ends inside
        var parts = Cut(new Line([(0, 0), (2, 2), (3, 0), (1, 1), (-1, 0)], Thin, HeadSize: 1));

        Assert.Equal(2, parts.Length);
        Near.Equal([(0, 0), (1, 1)], parts[0].Points);
        Near.Equal([(2, 0.5), (1, 1), (-1, 0)], parts[1].Points);
        Assert.Equal([0, 1], parts.Select(part => part.HeadSize)); // the head is at the end

        static Line[] Cut(Line line) => [.. Flat.Cut(line).Cast<Line>()];
    }

    [Fact]
    public void Cut_ForWhatIsInsideOrOnAnEdge_ChangesNothing()
    {
        Piece[] pieces =
        [
            new Line([(-2, -1), (2, -1), (2, 1)], Thin),
            new Line([(-2, -1.0000000000000002), (0, 0)], Thin),
            new Area([(-2, -1), (2, -1), (2, 1), (-2, 1)], SceneColor.Red, Thin),
            new Disc((2, 1), 0.5, SceneColor.Red),
        ];

        Assert.All(pieces, piece => Assert.Same(piece, Assert.Single(Flat.Cut(piece))));
    }

    [Fact]
    public void Cut_ForWhatIsOutside_LeavesItWhereItIsAndHidesIt()
    {
        // the first one goes by a corner, and the second only touches one
        Piece[] pieces =
        [
            new Line([(1, 3), (4, 0)], Thin),
            new Line([(1, 2), (3, 0)], Thin),
            new Area([(3, 0), (4, 0), (4, 1)], SceneColor.Red, Thin),
            new Disc((2.6, 0), 0.5, SceneColor.Red),
        ];

        Assert.All(pieces, piece => Assert.Equal(piece.Extent, Assert.Single(Flat.Cut(piece)).Extent));
        Assert.All(pieces, piece => Assert.Equal(0, Assert.Single(Flat.Cut(piece)).Opacity));
    }

    [Fact]
    public void Cut_ForAnArea_FillsWhatIsInsideAndDrawsNoLineAlongTheEdge()
    {
        // a square from (1, -3) to (5, 0.5): 1 by 1.5 of it is inside, and two of its sides pass through there
        var pieces = Flat.Cut(new Area([(1, -3), (5, -3), (5, 0.5), (1, 0.5)], SceneColor.Red, Thin));

        var fill = Assert.IsType<Area>(pieces[0]);
        Assert.Null(fill.Outline);
        Near.Equal(new Box(1, -1, 2, 0.5), Box.Around(fill.Corners));

        // the outline begins at a corner outside, so it is one line around the corner that is inside
        Near.Equal([(2, 0.5), (1, 0.5), (1, -1)], Assert.IsType<Line>(Assert.Single(pieces.Skip(1))).Points);
    }

    [Fact]
    public void Cut_WhenTheOutlineBeginsInside_StaysOneLineThere()
    {
        var pieces = Flat.Cut(new Area([(1, 0.5), (1, -3), (5, -3), (5, 0.5)], Fill: null, Thin));

        Near.Equal([(2, 0.5), (1, 0.5), (1, -1)], Assert.IsType<Line>(Assert.Single(pieces)).Points);
    }

    [Fact]
    public void Cut_ForAnAreaAroundAllOfIt_FillsAllOfIt()
    {
        var piece = Assert.Single(Flat.Cut(new Area([(-9, -9), (9, -9), (9, 9), (-9, 9)], SceneColor.Red, Thin)));

        Near.Equal(new Box(-2, -1, 2, 1), Box.Around(((Area)piece).Corners));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(2.1, 0.8)]
    [InlineData(2.25, 0.5)]
    [InlineData(2.5, 0)]
    [InlineData(9, 0)]
    public void Cut_ForADotThatGoesOut_FadesUntilNoneOfItReachesTheEdge(double x, double opacity) =>
        Assert.Equal(opacity, Assert.Single(Flat.Cut(new Disc((x, 0.3), 0.5, SceneColor.Red))).Opacity, 1e-12);

    [Fact]
    public void Cut_WhenTheAxesHaveTurnedMovedAndGrown_GoesByWhereTheyAre()
    {
        // a quarter turn and twice as large: from 3 to 7 along x, and from 1 to 9 along y
        var edges = new Edges(4, 2, new Similarity((5, 5), Math.PI / 2, 2));

        var line = Assert.IsType<Line>(Assert.Single(edges.Cut(new Line([(0, 5), (5, 5), (5, 99)], Thin))));

        Near.Equal([(3, 5), (5, 5), (5, 9)], line.Points);
    }
}
