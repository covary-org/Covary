using Covary.Animate.Shapes;

namespace Covary.Animate.Tests;

public class ChangeTests
{
    private readonly Scene _scene = new();
    private readonly Circle _circle;

    public ChangeTests()
    {
        _circle = _scene.Circle((0, 0), radius: 1, fill: SceneColor.Blue);
        _scene.Add(_circle);
    }

    [Fact]
    public void Change_WhenSeveralAreSet_ChangesThemTogether()
    {
        _scene.Play(_circle.Change(c => { c.Radius = 3; c.Center = (4, 0); }).Over(2).With(Easing.Linear));

        Assert.Equal((2, (2, 0)), _scene.At(1, () => (_circle.Radius, _circle.Center)));
        Assert.Equal((3, (4, 0)), (_circle.Radius, _circle.Center));
    }

    [Fact]
    public void Change_WhenAPropertyIsReadAfterItWasSet_HasTheNewValue()
    {
        _scene.Play(_circle.Change(c =>
        {
            c.Radius = 3;
            c.LineWidth = 10 * c.Radius;
            c.Radius += 1;
        }));

        Assert.Equal((4, 30), (_circle.Radius, _circle.LineWidth));
        Assert.Equal((2.5, 17), _scene.At(0.5, () => (_circle.Radius, _circle.LineWidth)));
    }

    [Fact]
    public void Change_WhenItLooksAtAnotherTime_SeesWhatWasThere()
    {
        _scene.Wait();

        _scene.Play(_circle.Change(c =>
        {
            c.Radius = 3;
            c.LineWidth = 10 * _scene.At(0, () => c.Radius);
        }));

        Assert.Equal((3, 10), (_circle.Radius, _circle.LineWidth));
    }

    [Fact]
    public void Change_WhenItComesAfterAnother_ReadsWhatThatLeft()
    {
        _scene.Play(Animation.InTurn(_circle.Change(c => c.Radius *= 2), _circle.Change(c => c.Radius *= 2)));

        Assert.Equal(4, _circle.Radius);
        Assert.Equal(2, _scene.At(1, () => _circle.Radius));
    }

    [Fact]
    public void Change_WhenNothingIsSet_Throws()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_circle.Change(_ => { })));

        Assert.Contains("The function given to Circle.Change sets no property", error.Message);
    }

    [Fact]
    public void Change_WhenSomethingElseIsSet_ThrowsAndLeavesItAlone()
    {
        var dot = _scene.Dot((1, 1));

        var error = Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_circle.Change(_ => dot.Center = (2, 2))));

        Assert.Contains("Setting Dot.Center is not possible here", error.Message);
        Assert.Equal((1, 1), dot.Center);
    }

    [Fact]
    public void Change_WhenItsFunctionThrows_LeavesThePropertiesAsTheyWere()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _scene.Play(_circle.Change(c => { c.Radius = 3; c.LineWidth = -1; })));
        Assert.Equal(1, _circle.Radius);

        _circle.Radius = 2;
        Assert.Equal(2, _circle.Radius);
    }

    [Fact]
    public void Change_WhenTheSamePropertyIsChanging_Throws() => Assert.Throws<InvalidOperationException>(
        () => _scene.Play(_circle.MoveBy((1, 0)), _circle.Change(c => c.Center = (3, 3))));

    [Fact]
    public void Change_WhenAFillIsSetOrTakenAway_FadesIt()
    {
        _scene.Play(_circle.Change(c => { c.Fill = null; c.Outline = SceneColor.Red; }));

        var (fill, outline) = _scene.At(0.5, () => (_circle.Fill, _circle.Outline));
        Assert.Equal(SceneColor.Blue.WithOpacity(0.5), fill);
        Assert.Equal(SceneColor.Red.WithOpacity(0.5), outline);
        Assert.Null(_circle.Fill);
        Assert.Equal(SceneColor.Red, _circle.Outline);
    }

    [Fact]
    public void Change_WhenTheEasingComesBackButForRounding_LeavesNothingBehind()
    {
        // sin(pi) is 1.2e-16 for a computer, and not 0
        static double Hump(double t) => Math.Sin(Math.PI * t);
        var circle = _scene.Circle((3, 0), 1);
        var plane = _scene.Plane(x: (-1, 1), y: (-1, 1));
        _scene.Add(circle, plane);

        _scene.Play(
            circle.Change(c => { c.Layer = 3; c.Fill = SceneColor.Blue; }).With(Hump),
            plane.Apply((x, y) => (x * y, y)).With(Hump),
            _circle.FadeTo(0).With(Hump));

        Assert.Equal((3, 0), (_scene.At(0.5, () => circle.Layer), circle.Layer));
        Assert.Null(circle.Fill);
        Near.Equal(new double[,] { { 1, 0 }, { 0, 1 } }, plane.Matrix);
        Assert.Equal((0, 1), (_scene.At(0.5, () => _circle.Opacity), _circle.Opacity));
    }

    [Fact]
    public void Change_WhenTheEasingStartsOrEndsWithRounding_IsExactThere()
    {
        // 6e-17 at 0, which is not yet a new layer, and 1 + 2e-16 at 1, which would be no opacity
        _circle.Opacity = 0;
        _scene.Wait();
        _scene.Play(
            _circle.Change(c => c.Layer = 3).With(t => Math.Abs(Math.Cos(Math.PI / 2 * (1 - t)))),
            _circle.FadeTo(1).With(t => t * (1 + 2.3e-16)));

        Assert.Equal((0, 3), (_scene.At(1, () => _circle.Layer), _circle.Layer));
        Assert.Equal(1, _circle.Opacity);
    }

    [Fact]
    public void Recolor_OfAShapeWithAFill_LeavesItsOutline()
    {
        var both = _scene.Circle((0, 0), 1, SceneColor.Blue, SceneColor.Ink);
        var outlined = _scene.Rectangle((0, 0), 1, 1, outline: SceneColor.Blue);
        _scene.Add(both, outlined);
        _scene.Play(both.Recolor(SceneColor.Red), outlined.Recolor(SceneColor.Red));

        Assert.Equal((SceneColor.Red, SceneColor.Ink), (both.Fill, both.Outline));
        Assert.Equal((null, SceneColor.Red), (outlined.Fill, outlined.Outline));
        Assert.Equal(SceneColor.Blue.Mix(SceneColor.Red, 0.5), _scene.At(0.5, () => both.Fill));

        // it goes by what is there when it starts
        _scene.Start(outlined.Recolor(SceneColor.Green).After(1));
        Assert.Throws<InvalidOperationException>(() => outlined.Fill = SceneColor.Blue);
        _scene.Wait(2);
        Assert.Equal((null, SceneColor.Green), (outlined.Fill, outlined.Outline));
    }

    [Fact]
    public void Recolor_WhenTheEasingGoesPastOne_StaysAtTheNewColor()
    {
        var dot = _scene.Dot((0, 0), SceneColor.Blue);
        _scene.Add(dot);

        // 1.125 at 0.75
        _scene.Play(dot.Recolor(SceneColor.Red).With(t => 3 * t - 2 * t * t));

        Assert.Equal(SceneColor.Red, _scene.At(0.75, () => dot.Color));
        Assert.Equal(SceneColor.Red, dot.Color);
        Assert.Equal(SceneColor.Blue, _scene.At(0, () => dot.Color));
    }
}
