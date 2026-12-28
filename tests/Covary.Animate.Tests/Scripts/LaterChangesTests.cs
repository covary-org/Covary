using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Scripts;

/// <summary>
/// Changes that start later go by the values at their start, and are made before the script gets there. So whatever is
/// written in between must not change those values, or the film would show something else than the script says.
/// </summary>
public class LaterChangesTests
{
    private readonly Scene _scene = new();
    private readonly Dot _dot;
    private readonly Dot _other;

    public LaterChangesTests()
    {
        _dot = _scene.Dot((0, 0));
        _other = _scene.Dot((3, 0));
        _scene.Add(_dot, _other);
    }

    [Fact]
    public void Change_WhenItAddsToAPlaceThatChangesBefore_ThrowsAndSaysWhich()
    {
        _scene.Start(_dot.Change(d => d.Center += (1, 0)).After(3));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_dot.MoveBy((0, 2))));

        Assert.Contains("Dot.Center cannot change from 0 s to 1 s, as something that starts at 3 s", error.Message);
    }

    [Fact]
    public void Change_WhenWhatIsBeforeItIsWrittenFirst_AddsToThat()
    {
        _scene.Start(_dot.MoveBy((0, 2)));
        _scene.Start(_dot.Change(d => d.Center += (1, 0)).After(3));
        _scene.Wait(4);

        Assert.Equal((1, 2), _dot.Center);
    }

    [Fact]
    public void Change_WhenItSetsAPlaceWithoutReadingIt_LeavesThatFree()
    {
        _scene.Start(_dot.Change(d => d.Center = (1, 0)).After(3));
        _scene.Play(_dot.MoveBy((0, 2)), _dot.Recolor(SceneColor.Red));
        _scene.Wait(3);

        Assert.Equal((0.5, 1), _scene.At(3.5, () => _dot.Center));
        Assert.Equal((1, 0), _dot.Center);
    }

    [Fact]
    public void Change_WhenItMultipliesARadiusThatChangesBefore_Throws()
    {
        var circle = _scene.Circle((0, 0), 1);
        _scene.Add(circle);
        _scene.Start(circle.Change(c => c.Radius *= 2).After(2));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(circle.Change(c => c.Radius = 3)));
        Assert.Throws<InvalidOperationException>(() => circle.Radius = 3);

        _scene.Play(circle.Change(c => c.LineWidth = 9));
        _scene.Wait(2);
        Assert.Equal(2, circle.Radius);
    }

    [Fact]
    public void Change_WhenItReadsANumberThatChangesBefore_ThrowsAndAfterItsStartDoesNot()
    {
        var x = _scene.Number(1);
        _scene.Start(_dot.Change(d => d.Center = (x, 0)).After(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(x.To(4)));
        Assert.Contains("Number.Value cannot change", error.Message);

        _scene.Wait(2);
        x.Value = 5;
        _scene.Play(x.To(4));
        Assert.Equal((1, 0), _dot.Center);
    }

    [Fact]
    public void Change_WhenItStartsAtOnce_LeavesWhatItReadsFree()
    {
        var x = _scene.Number(1);
        _scene.Start(_dot.Change(d => d.Center = (x, 0)));

        x.Value = 5;
        _scene.Play(x.To(4));

        Assert.Equal((1, 0), _dot.Center);
    }

    [Fact]
    public void Change_WhenItGoesToAnotherThingThatMovesBefore_Throws()
    {
        _scene.Start(_dot.Change(d => d.Center = _other.Center + (0, 1)).After(2));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_other.MoveBy((1, 0))));

        _scene.Play(_other.Recolor(SceneColor.Red), _other.Rotate(1), _other.ScaleBy(2));
        _scene.Wait(2);
        Assert.Equal((3, 1), _dot.Center);
    }

    [Fact]
    public void Change_WhenOneEndOfAnArrowIsSetAndTheArrowMovesBefore_Throws()
    {
        var arrow = _scene.Arrow((0, 0), (1, 0));
        _scene.Add(arrow);
        _scene.Start(arrow.Change(a => a.To = (3, 1)).After(2));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(arrow.MoveBy((0, 1))));

        _scene.Play(arrow.Recolor(SceneColor.Red));
        _scene.Wait(2);
        Near.Equal((0, 0), arrow.From);
        Near.Equal((3, 1), arrow.To);
    }

    [Fact]
    public void Change_WhenItReadsABox_LeavesTheColorFreeAndNotTheSize()
    {
        var word = _scene.Text((0, 0), "word", size: 1);
        var line = _scene.Rectangle((0, -1), 1, 0.1);
        _scene.Add(word, line);
        _scene.Start(line.Change(l => l.Width = word.Bounds.Width).After(2));
        var width = word.Bounds.Width;
        _scene.Play(word.Recolor(SceneColor.Red));
        _scene.Start(word.ScaleBy(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Wait(2));

        Assert.Contains("worked out from the box around the Text \"word\"", error.Message);
        Assert.Equal(width, line.Width);
    }

    [Fact]
    public void Change_WhenItReadsTheBoxOfALive_LeavesFreeWhatOnlyColorsThat()
    {
        var (glow, size) = (_scene.Number(1), _scene.Number(1));
        var live = _scene.Live(() => _scene.Circle((0, 3), size, SceneColor.Blue.WithOpacity(glow)));
        _scene.Add(live);
        _scene.Start(_dot.Change(d => d.Center = (live.Bounds.Right, 3)).After(1));
        _scene.Play(glow.To(0.5));
        _scene.Wait(1);
        Assert.Equal((1, 3), _dot.Center);

        _scene.Start(_dot.Change(d => d.Center = (live.Bounds.Right, 3)).After(1));
        _scene.Start(size.To(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Wait(1));
        Assert.Contains("worked out from the box around the Live that first gave the Circle", error.Message);
    }

    [Fact]
    public void Change_WhenItReadsItsOwnBoxAfterItHasSetItsSize_HasTheNewOne()
    {
        var box = _scene.Rectangle((0, 0), 1, 1);
        _scene.Add(box);

        // it stands on the floor
        _scene.Start(box.Change(b => { b.Height = 4; b.Center = (0, b.Bounds.Height / 2); }).After(2));
        _scene.Wait(4);

        Assert.Equal((0, 2), box.Center);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Change_WhenItGoesToTheBoxOfWhatItMovesAndThatMovesBefore_Throws(double seconds)
    {
        // it would put the middle of the group on a corner that it no longer has
        var group = _scene.Group(_dot, _other);
        _scene.Start(group.Change(g => g.Center = (_other.Bounds.Right, 0)).Over(seconds).After(2));
        _scene.Start(group.MoveTo((5, 5)));

        Assert.Throws<InvalidOperationException>(() => _scene.Wait(3));
    }

    [Fact]
    public void Change_WhenItGoesByWhatIsOnTheScene_ThrowsIfSomethingComes()
    {
        _scene.Start(_dot.Change(d => d.Layer = _scene.Shown.Count).After(1));
        _scene.Add(_scene.Dot((5, 5)));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Wait(2));

        Assert.Contains("worked out from what is on the scene", error.Message);
    }

    [Fact]
    public void Change_WhenItGoesToWhereAFunctionPutsSomething_ThrowsIfThatIsElsewhereThen()
    {
        var (x, size) = (_scene.Number(0), _scene.Number(1));
        var live = _scene.Live(() => _scene.Circle((x, 3), size));
        _scene.Add(live);
        _scene.Start(_dot.Change(d => d.Center = live.Center).After(1));
        _scene.Play(size.To(2));
        Assert.Equal((0, 3), _scene.At(1, () => live.Center));

        _scene.Start(_dot.Change(d => d.Center = live.Center).After(2));
        _scene.Play(x.To(1));

        Assert.Throws<InvalidOperationException>(() => _scene.Wait(1));
    }

    [Fact]
    public void Change_WhenItGoesToTheEndOfAnArrowBetweenTwoThings_ThrowsIfOneOfThemMovesBefore()
    {
        var arrow = _scene.Arrow(_dot, _other);
        var spot = _scene.Dot((0, 3));
        _scene.Add(arrow, spot);
        _scene.Start(spot.Change(s => s.Center = arrow.To).After(1));
        _scene.Play(_other.Recolor(SceneColor.Red));
        _scene.Start(spot.Change(s => s.Center = arrow.To).After(1));
        _scene.Start(_other.MoveBy((0, 1)).Over(0.5));

        Assert.Throws<InvalidOperationException>(() => _scene.Wait(1));
    }

    [Fact]
    public void MoveTo_WhenAFunctionPutsTheLiveSomewhereElseBeforeItsStart_Throws()
    {
        var x = _scene.Number(0);
        var live = _scene.Live(() => _scene.Dot((x, 0)));
        _scene.Add(live);
        _scene.Start(live.MoveTo((0, 3)).After(2));
        _scene.Start(x.To(4));

        Assert.Throws<InvalidOperationException>(() => _scene.Wait(4));
    }

    [Fact]
    public void MoveTo_WhenTheFunctionHasPutTheLiveThereFirst_GoesToThePlace()
    {
        var (x, size) = (_scene.Number(0), _scene.Number(1));
        var live = _scene.Live(() => _scene.Circle((x, 0), size));
        _scene.Add(live);
        _scene.Start(x.To(4));
        _scene.Start(live.MoveTo((0, 3)).After(2));
        _scene.Play(size.To(2));
        _scene.Wait(3);

        Near.Equal((0, 3), live.Center);
    }

    [Fact]
    public void MoveBy_WhenItsGroupTurnsBefore_ThrowsAlsoIfTheGroupIsMadeLater()
    {
        var group = _scene.Group(_dot, _other);
        _scene.Start(_dot.MoveBy((1, 0)).After(2));
        var single = _scene.Dot((0, 3));
        _scene.Add(single);
        _scene.Start(single.MoveBy((1, 0)).After(2));
        var later = _scene.Group(single, _scene.Dot((3, 3)));

        foreach (var it in new[] { group, later })
        {
            Assert.Throws<InvalidOperationException>(() => _scene.Play(it.Rotate(Math.PI / 2)));
            Assert.Throws<InvalidOperationException>(() => _scene.Play(it.ScaleBy(2)));
        }
    }

    [Fact]
    public void MoveBy_WhenItsGroupOnlyMovesBefore_GoesAlong()
    {
        var group = _scene.Group(_dot, _other);
        _scene.Start(_dot.MoveBy((1, 0)).After(2));

        _scene.Play(group.MoveBy((0, 2)));
        _scene.Wait(2);

        Near.Equal((1, 2), _dot.Center);
    }

    [Fact]
    public void MoveBy_ForALabelWhoseOwnerGrowsBefore_Throws()
    {
        // the label grows with its owner, so 1 to the right would be 2
        var label = _dot.Label("a");
        _scene.Start(label.MoveBy((1, 0)).After(2));
        _scene.Play(_dot.MoveBy((0, 1)));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_dot.ScaleBy(2)));
    }

    [Fact]
    public void Play_WhenOneGoesByWhatAnotherSetsAtThatMoment_ThrowsInEitherOrder()
    {
        var group = _scene.Group(_dot);
        Func<Animation>[] sets =
        [
            () => _other.MoveTo((5, 5)).Over(0),
            () => _other.Change(d => d.Center += (1, 0)).Over(0),
            () => group.MoveTo((5, 5)).Over(0),
            () => _dot.ScaleBy(2).Over(0),

            // the last one that goes by it comes before it, but not the first
            () => Animation.InTurn(
                group.Change(g => g.Layer = (int)_other.Center.X).Over(0), _other.MoveTo((5, 5)).Over(0)),
        ];
        Func<Animation>[] reads =
        [
            () => _dot.Change(d => d.Center = _other.Center).Over(0),
            () => _dot.Change(d => d.Center = _other.Center).Over(0),
            () => _dot.MoveTo((1, 1)).Over(0),
            () => _dot.Change(d => d.Center = (d.Scale, 0)).Over(0),
            () => _dot.Change(d => d.Center = _other.Center).Over(0),
        ];
        foreach (var (set, read) in sets.Zip(reads))
        {
            foreach (var both in new Animation[][] { [set(), read()], [read(), set()] })
            {
                var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(both));
                Assert.Contains("Put them in the order you mean with InTurn", error.Message);
                _scene.Wait();
            }
        }
    }

    [Fact]
    public void Play_WhenItSaysWhichComesFirst_GoesByThat()
    {
        _scene.Play(Animation.InTurn(
            _other.MoveTo((5, 5)).Over(0),
            _dot.Change(d => d.Center = _other.Center).Over(0),
            _other.MoveTo((6, 6)).Over(0),
            _dot.Change(d => { d.Layer = 1; d.Center += (1, 0); }).Over(0)));
        Assert.Equal((6, 5), _dot.Center);

        // one change may read what it sets, and a Live looks at itself
        var live = _scene.Live(() => _scene.Dot((1, 0)));
        _scene.Add(live);
        _scene.Play(live.Rotate(Math.PI / 2, about: (0, 0)).Over(0), _dot.Change(d => d.Center += (0, 1)).Over(0));
        Near.Equal((0, 1), live.Center);
        Assert.Equal((6, 6), _dot.Center);
        _scene.Play(live.ScaleBy(2).Over(0), live.Change(l => l.Center += (1, 0)).Over(0));
        Near.Equal((1, 1), live.Center);

        // what takes no time is before what takes some
        _scene.Play(_dot.Change(d => d.Center = _other.Center), _other.MoveTo((7, 7)).Over(0));
        Assert.Equal((7, 7), _dot.Center);
    }

    [Fact]
    public void Play_WhenAChangeReadsWhatAnotherOneInItDoesBefore_TakesEitherOrder()
    {
        _scene.Play(_dot.Change(d => d.Center = _other.Center).After(1), _other.MoveBy((1, 0)));

        Assert.Equal((4, 0), _dot.Center);
    }
}
