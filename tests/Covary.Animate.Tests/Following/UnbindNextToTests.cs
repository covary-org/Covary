using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Following;

/// <summary>What was kept beside something and is let go: nothing jumps, and from then on it is free.</summary>
public class UnbindNextToTests
{
    private readonly Scene _scene = new();
    private readonly Dot _target;
    private readonly Rectangle _box;

    public UnbindNextToTests()
    {
        _target = _scene.Dot((1, 2), radius: 0.5);
        _box = _scene.Rectangle((0, 0), 4, 2).NextTo(_target, Side.Right, gap: 0.5);
        _scene.Add(_target, _box);
    }

    [Fact]
    public void Unbind_AfterNextTo_LeavesItThereAndLetsItMove()
    {
        _scene.Play(_target.MoveBy((0, -1)));
        _box.Unbind();
        _scene.Play(_target.MoveBy((-3, 0)));
        Near.Equal((4, 1), _box.Center);

        _scene.Play(_box.MoveTo((0, 0)));

        Near.Equal((0, 0), _box.Center);
        Near.Equal((4, 1.5), _scene.At(0.5, () => _box.Center)); // it followed before that
    }

    [Fact]
    public void Unbind_WhenItHasMovedTurnedAndGrownThere_LooksTheSame()
    {
        _scene.Play(_box.MoveBy((0, 1)), _box.Rotate(0.4), _box.ScaleBy(1.5));

        AssertNothingJumps(_box.Unbind);

        Assert.Equal((0.4, 1.5), (_box.Angle, _box.Scale));
    }

    [Fact]
    public void Unbind_InAGroupThatHasTurnedAndGrown_LooksTheSameAndThenGoesAlong()
    {
        var group = _scene.Group(_box, _scene.Dot((8, 0)));
        _scene.Play(group.Rotate(1), group.ScaleBy(2), group.MoveBy((1, 1)));

        AssertNothingJumps(_box.Unbind);

        var before = _box.Center;
        _scene.Play(group.MoveBy((0, -2)));
        Near.Equal(before + (0, -2), _box.Center);
    }

    [Fact]
    public void Unbind_WhileTheTargetAndTheGroupMove_GoesOnlyWithTheGroup()
    {
        var group = _scene.Group(_box);
        _scene.Start(_target.MoveBy((0, 2)).With(Easing.Linear));
        _scene.Start(group.MoveBy((2, 0)).With(Easing.Linear));
        _scene.Wait(0.5);
        Near.Equal((4, 3), _box.Center);

        _box.Unbind();
        _scene.Wait(0.5);

        Near.Equal((5, 3), _box.Center);
    }

    [Fact]
    public void Unbind_ForWordsWithAnAnchorOnAPlaneThatTurnedAndIsStretched_LooksTheSame()
    {
        var plane = _scene.Plane((-2, 2), (-2, 2), unit: 1.5);
        var word = plane.Text((0, 0), "word", anchor: Side.Left).NextTo(_target, Side.Below);
        _scene.Add(plane, word);
        _scene.Play(plane.Rotate(0.5), plane.ScaleBy(1.2));
        _scene.Play(plane.Apply(Matrix<double>.From([[2, 1], [0, 1]])));

        AssertNothingJumps(word.Unbind);

        _scene.Play(word.MoveTo((1, 1)));
        Near.Equal(plane.ToScene((1, 1)), word.Bounds.Center);
    }

    [Fact]
    public void Unbind_BesideSomethingPinned_StaysOnThePicture()
    {
        _target.Pinned = true;
        _scene.Play(_scene.Camera.ZoomTo((3, 1), width: 4));
        AssertNothingJumps(_box.Unbind);
        var before = _scene.PictureAt(1).Pieces[^1].Extent;

        _scene.Play(_scene.Camera.Reset());

        Assert.True(_box.Pinned);
        Near.Equal(before, _scene.PictureAt(2).Pieces[^1].Extent);
    }

    [Fact]
    public void Unbind_ForALive_GoesOnWithItsFunction()
    {
        var x = _scene.Number(0);
        var live = _scene.Live(() => _scene.Rectangle((x, 0), 1, 1)).NextTo(_target, Side.Above, gap: 0);
        _scene.Add(live);
        _scene.Play(x.To(2));

        AssertNothingJumps(live.Unbind);

        _scene.Play(x.To(3));
        Near.Equal((2, 3), live.Center); // one further than above the target
    }

    [Fact]
    public void Unbind_WhenItIsBoundAsWell_EndsBoth()
    {
        var x = _scene.Number(0.5);
        _box.Bind(b => b.Angle = x);

        AssertNothingJumps(_box.Unbind);

        _scene.Play(x.To(2), _box.MoveTo((0, 0)), _target.FadeOut());
        Assert.Equal(0.5, _box.Angle);
        Near.Equal((0, 0), _box.Center);
    }

    [Fact]
    public void Unbind_AfterThat_LetsTheTargetTurnIntoSomethingAndGoBesideIt()
    {
        Assert.Throws<ArgumentException>(() => _target.NextTo(_box, Side.Left));

        _box.Unbind();
        _target.NextTo(_box, Side.Left, gap: 0.5);
        Near.Equal((1, 2), _target.Center);

        _target.Unbind();
        var circle = _scene.Circle((0, 0), 1);
        _scene.Play(_target.TurnInto(circle));
        Assert.Contains(circle, _scene.Shown);
    }

    [Fact]
    public void Unbind_WhileItMovesThere_Throws()
    {
        _scene.Start(_box.MoveBy((1, 0)));
        _scene.Wait(0.5);

        Assert.Throws<InvalidOperationException>(_box.Unbind);
    }

    [Fact]
    public void Unbind_WhenItIsALabelOrAlreadyFree_Throws()
    {
        Assert.Throws<InvalidOperationException>(_target.Label("a").Unbind);

        _box.Unbind();
        Assert.Throws<InvalidOperationException>(_box.Unbind);
    }

    [Fact]
    public void MoveTo_ForWhatIsKept_SaysHowToLetItGo()
    {
        Assert.Contains("Unbind lets it go", MessageOf(_box));

        var group = _scene.Group(_scene.Dot((0, 0))).NextTo(_target, Side.Left);
        Assert.Contains("Unbind of the group lets that go", MessageOf(group.Members[0]));
        Assert.DoesNotContain("Unbind", MessageOf(_target.Label("a")));

        static string MessageOf(Drawable thing) =>
            Assert.Throws<InvalidOperationException>(() => thing.Center = (0, 0)).Message;
    }

    /// <summary>Compares where one sees everything right before and right after.</summary>
    private void AssertNothingJumps(Action change)
    {
        var before = _scene.PictureAt(_scene.Time).Pieces;
        change();
        var after = _scene.PictureAt(_scene.Time).Pieces;

        Assert.Equal(before.Count, after.Count);
        foreach (var (a, b) in before.Zip(after)) Near.Equal(a.Extent, b.Extent);
    }
}
