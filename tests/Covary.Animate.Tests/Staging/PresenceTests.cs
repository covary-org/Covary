using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Staging;

/// <summary>Coming and going, as a script sees it.</summary>
public class PresenceTests
{
    private readonly Scene _scene = new();
    private readonly Dot _dot;

    public PresenceTests() => _dot = _scene.Dot((1, 2));

    [Fact]
    public void Shown_WhenItIsOnlyMade_IsEmpty()
    {
        Assert.Empty(_scene.Shown);
        Assert.Empty(_scene.PictureAt(0).Pieces);
    }

    [Fact]
    public void FadeInAndFadeOut_WhenPlayed_AreThereInBetween()
    {
        _scene.Wait();
        _scene.Play(_dot.FadeIn());
        _scene.Wait();
        _scene.Play(_dot.FadeOut());

        var expected = new[] { (0.5, false), (1, true), (1.5, true), (2, true), (3.999, true), (4, false) };
        foreach (var (time, isThere) in expected)
            Assert.Equal(isThere, _scene.At(time, () => _scene.Shown.Contains(_dot)));
        Assert.Equal(0.5, OpacityAt(1.5));
        Assert.Equal(1, OpacityAt(3));
        Assert.Equal(0.5, OpacityAt(3.5));
    }

    [Fact]
    public void Enter_WhenItIsThereAlready_SaysWhichOne()
    {
        _scene.Add(_dot);

        foreach (var arrival in new Func<Animation>[] { _dot.FadeIn, _dot.Draw, _dot.Grow })
        {
            var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(arrival()));
            Assert.Contains("The Dot at (1, 2) is on the scene already at 0 s", error.Message);
        }

        Assert.Throws<InvalidOperationException>(() => _scene.Add(_dot));
    }

    [Fact]
    public void Leave_WhenItIsNotThere_SaysWhatToDo()
    {
        foreach (var leaving in new Func<Animation>[] { _dot.FadeOut, _dot.Erase })
        {
            var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(leaving()));
            Assert.Contains("The Dot at (1, 2) is not on the scene at 0 s", error.Message);
            Assert.Contains("Add it first", error.Message);
        }

        Assert.Throws<InvalidOperationException>(() => _scene.Remove(_dot));
    }

    [Fact]
    public void Enter_WhenItHasLeft_ComesBackInFull()
    {
        _scene.Add(_dot);
        _scene.Play(_dot.FadeOut());
        _scene.Add(_dot);
        Assert.Equal(1, OpacityAt(1));

        _scene.Play(Animation.InTurn(_dot.Erase(), _dot.FadeIn()));

        Assert.Equal(0.5, OpacityAt(2.5));
        Assert.Equal(1, OpacityAt(3));
    }

    [Fact]
    public void Change_WhenItIsNotThere_ThrowsForEachAnimation()
    {
        var changes = new Func<Animation>[]
        {
            () => _dot.MoveTo((0, 0)),
            () => _dot.MoveBy((1, 0)),
            () => _dot.Rotate(1),
            () => _dot.ScaleBy(2),
            () => _dot.FadeTo(0.5),
            () => _dot.Recolor(SceneColor.Red),
            _dot.Pulse,
            () => _dot.Change(d => d.Radius = 1),
        };

        foreach (var change in changes)
        {
            var scriptError = Assert.Throws<InvalidOperationException>(() => _scene.Play(change()));
            Assert.Contains("is not on the scene", scriptError.Message);
            _scene.Wait();
        }
    }

    [Fact]
    public void Change_WhenItHasGone_SaysSo()
    {
        _scene.Add(_dot);
        _scene.Play(_dot.FadeOut());

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_dot.MoveBy((1, 0))));

        Assert.Contains("It has gone by then", error.Message);
    }

    [Fact]
    public void Play_WhenItMovesWhileItComesIn_TakesEitherOrder()
    {
        var other = _scene.Dot((1, 2));

        _scene.Play(_dot.MoveBy((1, 0)), _dot.FadeIn().Over(2), other.FadeIn().Over(2), other.MoveBy((1, 0)));

        Assert.Equal((2, 2), _dot.Center);
        Assert.Equal((2, 2), other.Center);
    }

    [Fact]
    public void Play_WhenItMovesBeforeItComesIn_Throws() => Assert.Throws<InvalidOperationException>(
        () => _scene.Play(_dot.MoveBy((1, 0)), _dot.FadeIn().After(0.5)));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Remove_BeforeAChangeThatWasStarted_ThrowsOnceThatIsReached(bool atOnce)
    {
        var other = _scene.Dot((1, 2));
        _scene.Add(_dot, other);
        _scene.Start(_dot.MoveBy((1, 0)).After(2));
        if (atOnce) _scene.Remove(_dot);
        else _scene.Play(_dot.FadeOut());

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(other.MoveBy((0, 1)).Over(2)));

        Assert.Contains("is not on the scene at 2 s, so it cannot change. It has gone by then", error.Message);
    }

    [Fact]
    public void Remove_DuringAChangeOrBeforeItComesBackInTime_Works()
    {
        _scene.Add(_dot);
        _scene.Start(_dot.MoveBy((1, 0)).Over(2));
        _scene.Start(_dot.Pulse().After(4));
        _scene.Wait();
        _scene.Remove(_dot);
        _scene.Wait();
        _scene.Add(_dot);
        _scene.Wait(3);

        Assert.Equal((2, 2), _dot.Center);
        Assert.Equal([_dot], _scene.Shown);
    }

    [Fact]
    public void Add_WhenItIsToFadeInLater_Throws()
    {
        _scene.Start(_dot.FadeIn().After(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Add(_dot));

        Assert.Contains("already comes or goes from 2 s to 3 s", error.Message);
    }

    [Fact]
    public void Leave_WhileItComesIn_Throws()
    {
        _scene.Start(_dot.FadeIn().Over(2));
        _scene.Wait(1);

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_dot.FadeOut()));
    }

    [Fact]
    public void Enter_WhenTheEasingComesBack_Throws()
    {
        // it would be on the scene for ever, and nobody could see it
        var error = Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_dot.FadeIn().With(Easing.ThereAndBack)));

        Assert.Contains("ends at 0", error.Message);
    }

    [Fact]
    public void Enter_WhenTheEasingGoesPastOne_WorksForGrowAndNotForFadeIn()
    {
        // 1.125 at 0.75
        Func<double, double> overshoot = t => 3 * t - 2 * t * t;
        var circle = _scene.Circle((0, 0), 1);
        _scene.Play(circle.Grow().With(overshoot), _dot.FadeIn().With(overshoot));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0.75));
        Assert.Contains("The easing takes Dot.Opacity out of its range at 0.75 s. Dot.Opacity must be", error.Message);

        Assert.Equal(1.125, _scene.At(0.75, () => circle.Presence.Now.Grown));
    }

    private double OpacityAt(double time) => _scene.PictureAt(time).Pieces.Single().Opacity;
}
