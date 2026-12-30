using Covary.Animate.Drawing;
using Covary.Animate.Graphs;
using Covary.Animate.Morphing;

namespace Covary.Animate.Tests.Graphs;

public class FilledAreaTests
{
    private readonly Scene _scene = new();
    private readonly Axes _axes;

    public FilledAreaTests() => _axes = _scene.Axes(x: (0, 4), y: (-2, 2), width: 4, height: 4, numbered: false);

    [Theory]
    [InlineData(0, 4, 4)] // half of a triangle of 4 by 2
    [InlineData(1, 3, 2)]
    public void FillUnder_HasTheIntegralAsItsArea(double from, double to, double expected)
    {
        _scene.Add(_axes.FillUnder(x => x / 2, from: from, to: to));

        Assert.Equal(expected, SizeAt(0), 1e-9);
    }

    [Fact]
    public void FillBetween_WhenItLeavesTheAxes_IsCut()
    {
        // from -1 up to 9, of which 3 are inside
        _scene.Add(_axes.FillBetween(_ => -1, _ => 9));

        Assert.Equal(12, SizeAt(0), 1e-9);
    }

    [Fact]
    public void ChangeTo_Halfway_HasTheMeanOfBothAreas()
    {
        var area = _axes.FillUnder(x => x / 2);
        _scene.Add(area);
        _scene.Play(area.ChangeTo(_ => 1));
        _scene.Play(area.ChangeTo(_ => -1, _ => 1));

        Assert.Equal([4, 4, 4, 6, 8], new[] { 0, 0.5, 1, 1.5, 2 }.Select(time => Math.Round(SizeAt(time), 9)));
    }

    [Fact]
    public void Draw_FillsItFromLeftToRight()
    {
        _scene.Play(_axes.FillUnder(_ => 1).Draw().With(Easing.Linear));

        Assert.Equal(1, SizeAt(0.25), 1e-9);
        Near.Equal(new Box(-2, 0, -1, 1), Box.Around(AreaAt(0.25).Corners));
    }

    [Fact]
    public void FillUnder_ThatGoesByANumber_FollowsIt()
    {
        var height = _scene.Number(1);
        _scene.Add(_axes.FillUnder(_ => height));
        _scene.Play(height.To(2));

        Assert.Equal((4, 8), (Math.Round(SizeAt(0), 9), Math.Round(SizeAt(1), 9)));
    }

    [Fact]
    public void FillUnder_WhereThereIsNoHeight_Throws()
    {
        var error = Assert.Throws<ArgumentException>(() => _axes.FillUnder(x => 1 / x));
        Assert.Contains("gives \u221e at x = 0", error.Message.Replace("Infinity", "\u221e"));

        _axes.FillUnder(x => 1 / x, from: 0.5);
    }

    private double SizeAt(double time) =>
        Math.Abs(new MeasuredLine(AreaAt(time).Corners, isClosed: true).Area) / 2;

    private Area AreaAt(double time) => Assert.Single(_scene.PictureAt(time).Pieces.OfType<Area>());
}
