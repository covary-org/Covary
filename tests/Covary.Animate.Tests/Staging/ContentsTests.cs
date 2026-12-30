using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Staging;

public class ContentsTests
{
    [Fact]
    public void Contents_OfAGroupWithALive_AreAsTheRemarksSay()
    {
        var scene = new Scene();
        var dot = scene.Dot((0, 0));
        var live = scene.Live(() =>
        {
            var arrow = scene.Arrow((1, 0), (2, 0));
            arrow.Label("of the arrow");

            return arrow;
        });
        var group = scene.Group(dot, live);
        Drawable[] labels = [dot.Label("of the dot"), live.Label("of the Live"), group.Label("of the group")];

        Assert.Equal([dot, live], group.Contents.Leaves);
        Assert.Equal([dot, live, .. labels], group.Contents.WithLabels);
        Assert.Equal(["Dot", "Arrow"], group.Contents.Shapes.Select(it => it.Kind));
        Assert.Equal(["Arrow", "Text \"of the arrow\""], live.Contents.Parts.Select(it => it.Kind));
        Assert.IsType<Arrow>(live.Contents.Seen);
        Assert.Same(group, group.Contents.Seen);
    }
}
