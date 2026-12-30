namespace Covary.Animate.Tests;

public class BoxTests
{
    [Fact]
    public void Center_WhenTheBoxIsOffToOneSide_IsHalfwayBetweenItsSides()
    {
        var box = new Box(Left: -1, Bottom: 2, Right: 5, Top: 4);

        Assert.Equal(6, box.Width);
        Assert.Equal(2, box.Height);
        Assert.Equal((2, 3), box.Center);
    }
}
