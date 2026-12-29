using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Shapes;

/// <summary>The two ends of an arrow, which a segment has in the same way.</summary>
public class LineTests
{
    private readonly Scene _scene = new();
    private readonly Arrow _arrow;

    public LineTests()
    {
        _arrow = _scene.Arrow((1, 1), (3, 1));
        _scene.Add(_arrow);
    }

    [Fact]
    public void Ends_WhenItHasMovedTurnedAndGrown_AreWhereTheyAreSeen()
    {
        _scene.Play(_arrow.MoveBy((3, 0)), _arrow.Rotate(Math.PI / 2), _arrow.ScaleBy(2));

        Near.Equal((5, -1), _arrow.From);
        Near.Equal((5, 3), _arrow.To);
    }

    [Fact]
    public void To_WhenSetAfterThat_LandsThereAndLeavesTheOtherEnd()
    {
        _arrow.Angle = 0.7;
        _arrow.Scale = 3;
        var from = _arrow.From;

        _arrow.To = (-2, 5);

        Near.Equal((-2, 5), _arrow.To);
        Near.Equal(from, _arrow.From);
        Near.Equal((from + (-2, 5)) / 2, _arrow.Center);
        Assert.Equal((0.7, 3), (_arrow.Angle, _arrow.Scale));
    }

    [Fact]
    public void Change_WhenToIsSet_TakesItInAStraightLineAndKeepsFrom()
    {
        _arrow.Angle = 0.7;
        var (from, to) = (_arrow.From, _arrow.To);

        _scene.Play(_arrow.Change(a => a.To = (3, 4)));

        Near.Equal(from, _scene.At(0.3, () => _arrow.From));
        Near.Equal((to + (3, 4)) / 2, _scene.At(0.5, () => _arrow.To));
        Near.Equal((3, 4), _arrow.To);
    }

    [Fact]
    public void Change_WhenBothEndsAreSet_IsTheSameAsMoveTo()
    {
        var segment = _scene.Segment((1, 1), (3, 1));
        _scene.Add(segment);

        _scene.Play(
            _arrow.Change(a => { a.To = (0, 4); a.From = (0, 2); }),
            segment.MoveTo((0, 2), (0, 4)));

        foreach (var time in new[] { 0, 0.3, 1 })
        {
            Near.Equal(_scene.At(time, () => segment.From), _scene.At(time, () => _arrow.From));
            Near.Equal(_scene.At(time, () => segment.To), _scene.At(time, () => _arrow.To));
        }

        Near.Equal((0, 2), segment.From);
        Near.Equal((0, 4), segment.To);
    }

    [Fact]
    public void To_WhenItTurnsOrMovesAtTheSameTime_Throws()
    {
        // otherwise it would end somewhere else than at the point that was asked for
        Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_arrow.Change(a => a.To = (3, 4)), _arrow.Rotate(1)));
        _scene.Wait();
        Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_arrow.MoveBy((1, 0)), _arrow.Change(a => a.To = (3, 4))));
    }

    [Fact]
    public void Rotate_WhenAnEndHasBeenMoved_TurnsAboutTheNewMiddle()
    {
        _arrow.To = (1, 5);

        _scene.Play(_arrow.Rotate(Math.PI), _arrow.MoveBy((2, 0)));

        Near.Equal((3, 5), _arrow.From);
        Near.Equal((3, 1), _arrow.To);
    }

    [Fact]
    public void FromAndTo_WhenNotFinite_Throw()
    {
        Assert.Contains("To", Assert.Throws<ArgumentException>(() => _arrow.To = (double.NaN, 0)).Message);
        Assert.Throws<ArgumentException>(() => _arrow.From = (0, double.NegativeInfinity));
        Assert.Throws<ArgumentException>(() => _arrow.MoveTo((0, 0), (0, double.NaN)));
    }
}
