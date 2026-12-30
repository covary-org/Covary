using Covary.Animate.Drawing;
using Covary.Animate.Following;

namespace Covary.Animate.Tests.Following;

public class EdgeTests
{
    private static readonly Stroke Ink = new(SceneColor.Ink, Width: 4);
    private static readonly Point Diagonal = new Point(1, 1) / Math.Sqrt(2);

    [Fact]
    public void Distance_ToTheSideOfASquare_IsWhereTheLineCrossesIt()
    {
        var square = new Area([(-1, -1), (1, -1), (1, 1), (-1, 1)], Fill: null, Ink);

        Assert.Equal(1, Edge.Distance([square], (0, 0), (1, 0)), 1e-15);
        Assert.Equal(0.5, Edge.Distance([square], (0.5, 0.3), (1, 0)), 1e-15);

        // through a corner, and along a side
        Assert.Equal(Math.Sqrt(2), Edge.Distance([square], (0, 0), Diagonal), 1e-15);
        Assert.Equal(1, Edge.Distance([square], (0, 1), (1, 0)), 1e-15);
    }

    [Fact]
    public void Distance_ToADisc_IsToItsFarSide()
    {
        var disc = new Disc((3, 0), 1, SceneColor.Blue);

        Assert.Equal(4, Edge.Distance([disc], (0, 0), (1, 0)));
        Assert.Equal(3.6, Edge.Distance([disc], (0, 0.8), (1, 0)), 1e-15);
        Assert.Equal(0, Edge.Distance([disc], (0, 1.1), (1, 0)));
        Assert.Equal(0, Edge.Distance([disc], (0, 0), (-1, 0))); // it is behind
    }

    [Fact]
    public void Distance_AlongALine_IsToItsEnd()
    {
        var line = new Line([-2 * Diagonal, 2 * Diagonal], Ink);

        Assert.Equal(2, Edge.Distance([line], (0, 0), Diagonal), 1e-15);
        Assert.Equal(0, Edge.Distance([line], (0, 0), (1, 0)), 1e-15);
    }

    [Fact]
    public void Distance_ToAWord_IsToTheBoxAroundIt()
    {
        // it has no letters at all here, and turned a quarter it is 4 high
        var word = new Silhouette([], new Box(-2, -1, 2, 1), new((0, 0), Math.PI / 2, 1), SceneColor.Blue)
        {
            WordOf = [],
        };

        Assert.Equal(1, Edge.Distance([word], (0, 0), (1, 0)), 1e-15);
        Assert.Equal(2, Edge.Distance([word], (0, 0), (0, 1)), 1e-15);
    }

    [Fact]
    public void Distance_WhenThereAreSeveral_IsToTheLast()
    {
        Disc[] row = [new((2, 0), 0.5, SceneColor.Blue), new((5, 0), 0.5, SceneColor.Blue)];

        Assert.Equal(5.5, Edge.Distance(row, (0, 0), (1, 0)));
        Assert.Equal(0, Edge.Distance([], (0, 0), (1, 0)));
    }
}
