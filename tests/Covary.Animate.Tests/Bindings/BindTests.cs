using Covary.Animate.Drawing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Bindings;

/// <summary>What can be bound, what stays free, and what is refused.</summary>
public class BindTests
{
    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });
    private readonly Number _x;
    private readonly Dot _dot;

    public BindTests()
    {
        _x = _scene.Number(0);
        _dot = _scene.Dot((-1, -1), SceneColor.Rust);
    }

    [Fact]
    public void Bind_WhenItsNumberChanges_FollowsItInEveryPicture()
    {
        _dot.Bind(d => d.Center = (_x, _x * _x));
        Assert.Equal((0, 0), _dot.Center);

        // it can still come in, change in any other way, and go
        _scene.Play(_dot.Grow());
        _scene.Play(_x.To(4).Over(2).With(Easing.Linear), _dot.Recolor(SceneColor.Blue), _dot.Pulse());
        _scene.Play(_dot.FadeOut(), _x.To(5).With(Easing.Linear));

        (double Time, double X)[] rows = [(0.5, 0), (1.5, 1), (2, 2), (3, 4), (3.5, 4.5)];
        foreach (var (time, x) in rows) Assert.Equal((x, x * x), CenterAt(time));
        Assert.Equal((5, 25), _dot.Center);
        Assert.Equal(SceneColor.Blue, _dot.Color);
        Assert.Empty(_scene.Shown);
    }

    [Fact]
    public void Center_WhenSetFromANumberWithoutBind_IsReadOnce()
    {
        _scene.Add(_dot);
        _dot.Center = (_x, 0);

        _scene.Play(_x.To(4));

        Assert.Equal((0, 0), _dot.Center);
    }

    [Fact]
    public void Bind_InTheMiddleOfAFilm_ChangesNothingBeforeOrAfter()
    {
        _x.Value = 7;
        _scene.Add(_dot);
        _scene.Play(_dot.MoveTo((1, 1)).With(Easing.Linear));

        _dot.Bind(d => d.Center = (_x, 0));
        _scene.Play(_x.To(9).Over(2).With(Easing.Linear));
        _dot.Unbind();
        _x.Value = 100;
        _scene.Wait();
        Assert.Equal((9, 0), _dot.Center);
        _scene.Play(_dot.MoveTo((0, 0)).With(Easing.Linear));

        Assert.Equal([(0, 0), (0.9, 0.9), (7, 0), (8, 0), (9, 0), (9, 0), (4.5, 0), (0, 0)],
            new[] { 0.5, 0.95, 1, 2, 3, 3.5, 4.5, 5 }.Select(CenterAt), (a, b) => a.IsNear(b));
    }

    [Fact]
    public void Bind_ForEveryKindOfProperty_GivesTheValueOfThatTime()
    {
        var circle = _scene.Circle((0, 0), 1).Bind(c =>
        {
            c.Center = (_x, 1);
            c.Radius = _x + 1;
            c.Angle = 2 * _x;
            c.Scale = 1 + _x;
            c.Opacity = _x / 4;
            c.Layer = _x < 1 ? 0 : 3;
            c.Pinned = _x > 1;
            c.LineWidth = 1 + _x;
            c.Fill = _x < 1 ? null : SceneColor.Blue.Mix(SceneColor.Red, _x / 2);
            c.Outline = SceneColor.Green;
        });
        var box = _scene.Rectangle((0, 0), 1, 1).Bind(r => (r.Width, r.Height) = (_x, 2 * _x));
        var words = _scene.Text((0, 0), "a").Bind(t => (t.Size, t.Color) = (_x + 1, SceneColor.Quiet));
        _scene.Add(circle, box, words);

        _scene.Play(_x.To(2).With(Easing.Linear));

        Assert.Equal(
            ((1, 1), 2, 2, 2, 0.25, 3, false, 2),
            _scene.At(0.5, () => (circle.Center, circle.Radius, circle.Angle, circle.Scale, circle.Opacity,
                circle.Layer, circle.Pinned, circle.LineWidth)));
        Assert.Equal((null, SceneColor.Green), _scene.At(0.25, () => (circle.Fill, circle.Outline)));
        Assert.Equal((SceneColor.Red, true), (circle.Fill, circle.Pinned));
        Assert.Equal((1, 2, 2), _scene.At(0.5, () => (box.Width, box.Height, words.Size)));
        Assert.Equal(SceneColor.Quiet, words.Color);
    }

    [Fact]
    public void Bind_WhenManyThingsAreRead_AsksTheFunctionOncePerPicture()
    {
        var count = 0;
        _dot.Bind(d =>
        {
            Interlocked.Increment(ref count);
            (d.Center, d.Radius, d.Color) = ((_x, 0), 1, SceneColor.Blue);
        });
        var words = _dot.Label("P");
        _scene.Add(_dot, _scene.Arrow(_dot, _scene.Dot((9, 9))), _scene.Rectangle([_dot, words]));
        _scene.PictureAt(0);

        // once for the picture, and once to see whether it still says the same
        count = 0;
        _scene.PictureAt(0);

        Assert.Equal(2, count);
    }

    [Fact]
    public void Bind_WhenPicturesAreDrawnSideBySide_GivesEachItsOwn()
    {
        _scene.Add(_dot.Bind(d => d.Center = (_x, _x)));
        _scene.Play(_x.To(1).With(Easing.Linear));

        Parallel.For(0, 101, k =>
        {
            var disc = (Disc)_scene.PictureAt(k / 100.0).Pieces[0];
            Assert.Equal(k / 100.0, disc.Center.X, 1e-12);
        });
    }

    [Fact]
    public void Bind_WhenAPropertyIsSetOrChangedInAnotherWay_ThrowsUntilUnbind()
    {
        _scene.Add(_dot.Bind(d => d.Center = (_x, 0)));
        _scene.Wait();

        Assert.All(
        [
            () => _dot.Center = (1, 1),
            () => _scene.Play(_dot.MoveTo((1, 1))),
            () => _scene.Play(_dot.MoveBy((1, 1)).After(3)),
            () => _scene.Play(_dot.Rotate(1, about: (0, 0))),
            () => _scene.Play(_dot.Change(d => d.Center = (1, 1))),
        ],
        (Action act) =>
        {
            var message = Assert.Throws<InvalidOperationException>(act).Message;
            Assert.StartsWith("Dot.Center goes by the function given to Bind from 0 s on, so it cannot also", message);
            Assert.EndsWith("Call Unbind first", message);
        });
    }

    [Fact]
    public void Unbind_WhenTheRestHasChangedMeanwhile_LeavesAllOfItWhereItIs()
    {
        _scene.Add(_dot.Bind(d => d.Center = (_x, 0)));

        // what is not bound is as free as before
        _scene.Play(_dot.ScaleBy(2), _dot.Rotate(1), _dot.FadeTo(0.5), _x.To(1));
        _dot.Unbind();

        Assert.Equal(((1, 0), 2, 1, 0.5), (_dot.Center, _dot.Scale, _dot.Angle, _dot.Opacity));
        _dot.Center = (1, 1);
        _scene.Play(_dot.MoveBy((1, 1)));
        Assert.Equal((2, 2), _dot.Center);
    }

    [Fact]
    public void Bind_Twice_WorksForOtherPropertiesOnly()
    {
        _dot.Bind(d => d.Center = (_x, 0)).Bind(d => d.Radius = 1 + _x);
        _scene.Add(_dot);
        _scene.Play(_x.To(1));
        Assert.Equal(((1, 0), 2), (_dot.Center, _dot.Radius));

        var error = Assert.Throws<InvalidOperationException>(
            () => _dot.Bind(d => (d.Color, d.Radius) = (SceneColor.Blue, 1)));
        Assert.Contains(
            "Dot.Radius goes by the function given to Bind from 0 s on, so it cannot also be bound from 1 s on",
            error.Message);
    }

    [Fact]
    public void Unbind_WhenSeveralAreBound_EndsAllOfThem()
    {
        // the radius goes by the center, which is no longer bound by the time that the radius is
        _dot.Bind(d => d.Center = (_x, 0)).Bind(d => d.Radius = 1 + d.Center.X);
        _scene.Add(_dot);
        _scene.Play(_x.To(2));

        _dot.Unbind();
        _x.Value = 5;

        Assert.Equal(((2, 0), 3), (_dot.Center, _dot.Radius));
        Assert.Contains("Nothing of this Dot is bound",
            Assert.Throws<InvalidOperationException>(_dot.Unbind).Message);
        _dot.Bind(d => d.Center = (_x, 1));
        Assert.Equal((5, 1), _dot.Center);
    }

    [Fact]
    public void Bind_WhileSomethingIsStillGoingOn_ThrowsForThatPropertyOnly()
    {
        _scene.Add(_dot);
        _scene.Start(_dot.MoveBy((4, 0)).Over(4).With(Easing.Linear));
        _scene.Start(_dot.FadeTo(0).After(3));
        _scene.Wait();

        _dot.Bind(d => d.Radius = 1 + _x);
        var error = Assert.Throws<InvalidOperationException>(() => _dot.Bind(d => d.Center = (_x, 0)));
        Assert.Contains(
            "Dot.Center already changes from 0 s to 4 s, so it cannot also be bound from 1 s on", error.Message);
        Assert.Contains("from 3 s to 4 s",
            Assert.Throws<InvalidOperationException>(() => _dot.Bind(d => d.Opacity = 1)).Message);

        _scene.Play(_x.To(1));
        Assert.Equal(((1, -1), 2), (_dot.Center, _dot.Radius));
    }

    [Fact]
    public void Bind_WhenItReadsWhatItSets_NeedsItsOwnAnswer()
    {
        const string Message = "The function given to Bind of the Dot at (-1, -1) needs its own answer";
        _x.Value = 1;

        // somebody may think that this adds a little in each picture
        AssertRefused(d => d.Center += (0.01, 0));
        AssertRefused(d => { d.Radius = 2 + d.Center.X; d.Center = (_x, 0); });
        AssertRefused(d => d.Center = d.Bounds.Center);

        // what it has set already can be read, and so can what it does not set
        var circle = _scene.Circle((3, 0), 1).Bind(c =>
        {
            c.Radius = _x + 1;
            c.LineWidth = 2 * c.Radius + c.Center.X;
            c.Radius += c.Bounds.Height / 2;
        });
        Assert.Equal((4, 7), (circle.Radius, circle.LineWidth));

        void AssertRefused(Action<Dot> set) => Assert.Contains(
            Message, Assert.Throws<InvalidOperationException>(() => _scene.Dot((-1, -1)).Bind(set)).Message);
    }

    [Fact]
    public void Bind_WhenTheFunctionDoesNotDoWhatItMay_Throws()
    {
        var other = _scene.Dot((5, 5));
        Assert.Contains("The function given to Dot.Bind sets no property of it",
            Assert.Throws<InvalidOperationException>(() => _dot.Bind(_ => { })).Message);
        Assert.Contains("Setting Dot.Center is not possible here",
            Assert.Throws<InvalidOperationException>(() => _dot.Bind(_ => other.Center = (0, 0))).Message);
        Assert.Throws<InvalidOperationException>(() => _dot.Bind(d => { d.Radius = 1; _x.Value = 2; }));
        Assert.Throws<InvalidOperationException>(() => _dot.Bind(d => { d.Radius = 1; _scene.Add(d); }));
        Assert.Throws<ArgumentOutOfRangeException>(() => _dot.Bind(d => d.Radius = -1));
        Assert.Throws<ArgumentNullException>(() => DrawableExtensions.Bind(_dot, null!));
        Assert.Throws<InvalidOperationException>(() => _scene.Live(() => _scene.Dot((0, 0)).Bind(d => d.Radius = 1)));
        Assert.Equal((5, 5), other.Center);

        // nothing of all that has been bound
        _dot.Center = (1, 1);
        _dot.Radius = 1;
    }

    [Theory]
    [InlineData(true, "sets Dot.Opacity at 0.5 s, unlike when it was bound")]
    [InlineData(false, "does not set Dot.Opacity at 0.5 s, unlike when it was bound")]
    public void Bind_WhenTheFunctionSetsSomethingOnlySometimes_Throws(bool later, string message)
    {
        _dot.Bind(d =>
        {
            d.Center = (_x, 0);
            if (_x > 0.1 == later) d.Opacity = 0.5;
        });
        _scene.Add(_dot);

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_x.To(1)));

        Assert.Contains($"The function given to Bind of the Dot at (-1, -1) {message}", error.Message);
    }

    [Fact]
    public void Bind_WhenTheFunctionReadsAVariableThatChanges_Throws()
    {
        // all share the same k, which is 3 after the loop
        var dots = Enumerable.Range(0, 3).Select(k => _scene.Dot((k, 0))).ToArray();
        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            for (var k = 0; k < 3; k++) dots[k].Bind(d => d.Center = (k, _x));
        });
        Assert.Contains("function given to Bind of the Dot at (0, 0) gives something else at 0 s", error.Message);

        var scene = new Scene();
        var size = 1.0;
        var dot = scene.Dot((0, 0)).Bind(d => d.Radius = size);
        scene.Add(dot);
        scene.Wait();
        size = 2;
        Assert.Contains("gives something else at 0.5 s",
            Assert.Throws<InvalidOperationException>(() => scene.PictureAt(1)).Message);

        // after Unbind it is still what it says about the time before
        size = 1;
        dot.Unbind();
        scene.Wait();
        scene.PictureAt(2);
        size = 2;
        scene.PictureAt(2);
        Assert.Throws<InvalidOperationException>(() => scene.PictureAt(0.5));
    }

    [Fact]
    public void Bind_WhenTheEasingOvershoots_GoesAlongOrSaysWhen()
    {
        // 1.125 at 0.75, and -0.125 for the one that goes down
        static double Overshoot(double t) => 3 * t - 2 * t * t;
        _scene.Add(_dot.Bind(d => d.Center = (4 * _x, 0)));
        _scene.Play(_x.To(1).With(Overshoot));
        Assert.Equal((4.5, 0), CenterAt(0.75));

        var small = _scene.Dot((0, 0)).Bind(d => d.Radius = _x);
        _scene.Add(small);
        _scene.Play(_x.To(0).With(Overshoot));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(1.75));
        Assert.Contains("function given to Bind of the Dot at (0, 0) cannot set this at 1.75 s", error.Message);
        Assert.Contains("Dot.Radius must be finite and at least 0", error.Message);
        Assert.Equal((0, 0), _dot.Center);
    }

    [Fact]
    public void Copy_OfSomethingThatIsBound_HasTheValuesOfNowAndIsFree()
    {
        _scene.Add(_dot.Bind(d => (d.Center, d.Radius) = ((_x, 0), 1 + _x)));
        _scene.Play(_x.To(2));

        var copy = _dot.Copy();
        _scene.Play(_x.To(3), copy.MoveBy((0, 1)));

        Assert.Equal(((2, 1), 3), (copy.Center, copy.Radius));
        Assert.Equal(((3, 0), 4), (_dot.Center, _dot.Radius));
        Assert.Throws<InvalidOperationException>(copy.Unbind);
    }

    private Point CenterAt(double time) => _scene.At(time, () => _dot.Center);
}
