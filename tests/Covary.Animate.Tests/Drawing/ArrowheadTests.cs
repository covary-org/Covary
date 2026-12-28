using Covary.Animate.Drawing;

namespace Covary.Animate.Tests.Drawing;

public class ArrowheadTests
{
    [Fact]
    public void On_WhenTheLineIsLong_TakesFiveLineWidthsOffIt()
    {
        var arrow = Arrowhead.On([(0, 0), (30, 0)], lineWidth: 2);

        Near.Equal([(0, 0), (20, 0)], arrow.Shaft);
        Near.Equal([(30, 0), (20, 4.5), (20, -4.5)], arrow.Head);
    }

    [Fact]
    public void On_WhenTheLineIsShorterThanItsHead_IsASmallerHead()
    {
        var arrow = Arrowhead.On([(0, 0), (0, 4)], lineWidth: 2);

        Near.Equal((0, 0), arrow.Shaft[^1]);
        Near.Equal([(0, 4), (-1.8, 0), (1.8, 0)], arrow.Head);
    }

    [Fact]
    public void On_WhenTheLineBends_PointsAlongItsLastBit()
    {
        var arrow = Arrowhead.On([(0, 0), (30, 0), (30, 10), (30, 20)], lineWidth: 3);

        Near.Equal([(0, 0), (30, 0), (30, 5)], arrow.Shaft);
        Near.Equal([(30, 20), (23.25, 5), (36.75, 5)], arrow.Head);
    }

    [Fact]
    public void On_WhenItHasNoLength_HasNoArea()
    {
        var arrow = Arrowhead.On([(1, 1), (1, 1)], lineWidth: 2);

        Assert.All([.. arrow.Shaft, .. arrow.Head], point => Assert.Equal((1, 1), point));
    }
}
