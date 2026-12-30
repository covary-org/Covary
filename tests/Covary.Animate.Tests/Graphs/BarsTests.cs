using Covary.Animate.Drawing;
using Covary.Animate.Graphs;
using Covary.Animate.Shapes;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Graphs;

public class BarsTests
{
    private readonly Scene _scene = new();
    private readonly Axes _axes;
    private readonly Bars _bars;

    public BarsTests()
    {
        // 0 of the axes is 0 of the scene
        _axes = _scene.Axes(x: (-5, 5), y: (-4, 4), width: 10, height: 8, numbered: false);
        _bars = _axes.Bars([0, 1, 3], [2, 4, -1]);
    }

    [Fact]
    public void Bars_StandOnZeroAroundTheirX()
    {
        _scene.Add(_bars);

        // two are 1 apart, so each is 0.8 wide
        Box[] expected = [new(-0.4, 0, 0.4, 2), new(0.6, 0, 1.4, 4), new(2.6, -1, 3.4, 0)];
        foreach (var (box, seen) in expected.Zip(BoxesAt(0))) Near.Equal(box, seen);
    }

    [Fact]
    public void ChangeTo_LetsEachGoToItsHeightAndKeepsItsFoot()
    {
        _scene.Add(_bars);
        _scene.Play(_bars.ChangeTo([4, 2, 1]));

        Assert.Equal([(0, 3), (0, 3), (0, 0)], BoxesAt(0.5).Select(box => (box.Bottom, box.Top)));
        Assert.Equal([4, 2, 1], _bars.Members.Select(bar => bar.Height));

        Assert.Throws<ArgumentException>("heights", () => _bars.ChangeTo([1, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => _bars.ChangeTo([1, 2, double.NaN]));
    }

    [Fact]
    public void Draw_LetsThemRise()
    {
        _scene.Play(_bars.Draw().With(Easing.Linear));

        Assert.Equal([(0, 1), (0, 2), (-0.5, 0)], BoxesAt(0.5).Select(box => (box.Bottom, box.Top)));
    }

    [Theory]
    [InlineData(Side.Above, 1, 0)]
    [InlineData(Side.Below, 0, 0.25)]
    [InlineData(Side.Right, 0.5, 0.125)]
    [InlineData(Side.Inside, 0.5, 0.125)]
    public void Draw_TakesTheirLabelsAlong(Side side, double isLower, double isHigher)
    {
        // one bar goes up to 4, and the other down to -1
        var labels = new[] { _bars.Members[1], _bars.Members[2] }.Select(bar => bar.Label("a", side)).ToArray();
        _scene.Play(_bars.Draw().With(Easing.Linear));
        _scene.Play(_bars.Erase().With(Easing.Linear));

        var atTheEnd = labels.Select(label => label.Center.Y).ToArray();
        foreach (var time in new[] { 0.75, 1.25 })
        {
            // three quarters of each bar are there. One goes up to 3 then, and its middle is at 1.5
            double[] heights = [.. _scene.PictureAt(time).Pieces
                .OfType<Silhouette>().Select(word => Box.Around(word.Extent).Center.Y)];
            Assert.Equal(atTheEnd[0] - isLower, heights[0], 1e-9);
            Assert.Equal(atTheEnd[1] + isHigher, heights[1], 1e-9);
        }
    }

    [Fact]
    public void Grow_ForOne_IsFromItsFoot()
    {
        _scene.Play(_bars.Members[1].Grow().With(Easing.Linear));

        Near.Equal(new Box(0.8, 0, 1.2, 2), Assert.Single(BoxesAt(0.5)));
    }

    [Fact]
    public void Grow_ForAll_IsFromTheMiddleOfTheirFeet()
    {
        _scene.Play(_bars.Grow().With(Easing.Linear));

        // halfway, all is half as far from (1.5, 0)
        Box[] expected = [new(0.55, 0, 0.95, 1), new(1.05, 0, 1.45, 2), new(2.05, -0.5, 2.45, 0)];
        foreach (var (box, seen) in expected.Zip(BoxesAt(0.5))) Near.Equal(box, seen);
    }

    [Fact]
    public void Member_HasAColorAndAHeightOfItsOwn()
    {
        var height = _scene.Number(1);
        var bar = _bars.Members[0].Bind(b => b.Height = height);
        var label = bar.Label("top");
        _scene.Add(_bars);
        Assert.Equal(1.2, label.Bounds.Bottom, 1e-12);
        _scene.Play(height.To(3), _bars.Members[1].Change(b => b.Fill = Red));

        Assert.Equal(3, BoxesAt(1)[0].Top, 1e-12);
        Assert.Equal([Blue, Red, Blue], _bars.Members.Select(it => it.Fill!.Value));
    }

    [Fact]
    public void Copy_CanHaveOtherHeights()
    {
        _scene.Add(_bars);
        var copy = _bars.Copy();
        _scene.Play(copy.ChangeTo([1, 1, 1]));

        Assert.Equal([2, 4, -1], _bars.Members.Select(bar => bar.Height));
        Assert.Equal((4, 1), (_bars[1].Height, copy[1].Height));
        Assert.Equal([2, 4, 0, 1, 1, 1], BoxesAt(1).Select(box => box.Top));
    }

    [Fact]
    public void Bars_WhenTheNumbersDoNotFit_Throw()
    {
        Assert.Throws<ArgumentException>("heights", () => _axes.Bars([0, 1], [1]));
        Assert.Throws<ArgumentException>("x", () => _axes.Bars([], []));
        Assert.Throws<ArgumentException>("x", () => _axes.Bars([0, 0], [1, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => _axes.Bars([0], [double.PositiveInfinity]));
    }

    [Fact]
    public void Scatter_HasADotForEachPointInOrder()
    {
        var dots = _axes.Scatter([1, -1, 9], [2, 3, 0], Rust, radius: 0.2);

        Assert.Equal([(1, 2), (-1, 3), (9, 0)], dots.Members.Select(dot => dot.Center));
        _scene.Add(dots);
        Assert.Equal(2, _scene.PictureAt(0).Pieces.OfType<Disc>().Count()); // the last is off the axes
        Assert.Empty(_axes.Scatter([], []).Members);
        Assert.Throws<ArgumentException>("y", () => _axes.Scatter([1], [1, 2]));
    }

    private Box[] BoxesAt(double time) =>
        [.. _scene.PictureAt(time).Pieces.OfType<Area>().Select(area => Box.Around(area.Corners))];
}
