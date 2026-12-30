using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Following;

public class NextToTests
{
    // a line of text is 1 high
    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });
    private readonly Dot _target;
    private readonly Rectangle _box;

    public NextToTests()
    {
        _target = _scene.Dot((1, 2), radius: 0.5);
        _box = _scene.Rectangle((0, 0), width: 4, height: 2);
    }

    [Theory]
    [InlineData(Side.Above, 1, 2 + 0.5 + 0.3 + 1)]
    [InlineData(Side.Below, 1, 2 - 0.5 - 0.3 - 1)]
    [InlineData(Side.Left, 1 - 0.5 - 0.3 - 2, 2)]
    [InlineData(Side.Right, 1 + 0.5 + 0.3 + 2, 2)]
    [InlineData(Side.Inside, 1, 2)]
    public void NextTo_OnEachSide_LeavesTheGapBetweenThem(Side side, double x, double y)
    {
        Rectangle box = _box.NextTo(_target, side, gap: 0.3);

        Assert.Same(_box, box);
        Near.Equal(new Box(x - 2, y - 1, x + 2, y + 1), _box.Bounds);
    }

    [Fact]
    public void NextTo_WhenTheTargetMovesAndGrows_StaysBesideItInItsOwnSize()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        _scene.Add(_box, _target);

        _scene.Play(_target.MoveBy((-2, 0)), _target.ScaleBy(3));

        Near.Equal(new Box(0.5, 1, 4.5, 3), _box.Bounds);
        Near.Equal(new Box(1, 1, 5, 3), _scene.At(0.5, () => _box.Bounds));
        Assert.Equal(1, _box.Scale);
    }

    [Fact]
    public void NextTo_AndThenMoveBy_KeepsItsDistanceFromThere()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        _scene.Add(_box, _target);

        _scene.Play(_box.MoveBy((0, 1)), _target.MoveBy((1, 0)));
        Near.Equal((4.5, 3), _box.Center);

        // turned, it is 2 wide and still leaves no gap
        _scene.Play(_box.Rotate(Math.PI / 2));
        Near.Equal((3.5, 3), _box.Center);
        _scene.Play(_box.ScaleBy(2));
        Near.Equal(new Box(2.5, -1, 6.5, 7), _box.Bounds);
    }

    [Fact]
    public void NextTo_ForATextThatIsHeldAtItsSide_PutsItsBoxThere()
    {
        var text = _scene.Text((9, 9), "fox", anchor: Side.Left).NextTo(_target, Side.Below, gap: 0);

        Near.Equal((1, 1), text.Bounds.Center);
        Near.Equal((1, 1), text.Center);

        // it gets larger on every side, and does not run into what it is beside
        text.Size = 2;
        Near.Equal((1, 0.5), text.Bounds.Center);
        text.Angle = Math.PI;
        Near.Equal((1, 0.5), text.Bounds.Center);
    }

    [Fact]
    public void NextTo_WhenItIsThereAlready_KeepsItsPastAndCanChangeSides()
    {
        _scene.Add(_box, _target);
        _scene.Wait();
        _box.NextTo(_target, Side.Above, gap: 0);
        _scene.Wait();
        _box.NextTo(_target, Side.Below, gap: 0);

        Assert.Equal((0, 0), _scene.At(0.5, () => _box.Center));
        Near.Equal((1, 3.5), _scene.At(1.5, () => _box.Center));
        Near.Equal((1, 0.5), _box.Center);
    }

    [Fact]
    public void NextTo_ForAGroupWithAnArrowInIt_PutsAllOfItThere()
    {
        var (a, b) = (_scene.Dot((-2, 0), radius: 0.5), _scene.Dot((2, 0), radius: 0.5));
        var arrow = _scene.Segment(a, b);
        var group = _scene.Group<Drawable>(a, b, arrow).NextTo(_target, Side.Below, gap: 0);

        Near.Equal(new Box(-1.5, 0.5, 3.5, 1.5), group.Bounds);
        Near.Equal((1, 1), group.Center);
        Near.Equal((-1, 1), a.Center);
        Near.Equal((-0.5, 1), arrow.From);

        // a member can still move by itself, but not to a fixed place
        _scene.Add(group);
        Assert.Contains(
            "in a group below the Dot at (1, 2)",
            Assert.Throws<InvalidOperationException>(() => a.Center = (0, 0)).Message);
        a.Angle = 1;
        group.Scale = 2;
        Near.Equal(new Box(-4, -0.5, 6, 1.5), group.Bounds);
    }

    [Fact]
    public void NextTo_InAGroupWithItsTarget_MovesOnceWithIt()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        var group = _scene.Group(_target, _box);
        _scene.Add(group);
        var before = _box.Center;

        _scene.Play(group.MoveBy((0, -3)), _box.Change(b => b.Angle = 0));

        Near.Equal(before + (0, -3), _box.Center);
    }

    [Fact]
    public void NextTo_WhenTheGroupOfBothGrows_KeepsTheRowTogether()
    {
        // a dot from 0.5 to 1.5, a box from 2 to 6 and one from 6.5 to 7, so the middle is at 3.75
        _box.NextTo(_target, Side.Right, gap: 0.5);
        var last = _scene.Rectangle((0, 0), 0.5, 1).NextTo(_box, Side.Right, gap: 0.5);
        var row = _scene.Group(_target, _box, last);
        var all = _scene.Group(row, _scene.Dot((3.75, 2), radius: 0));
        _scene.Add(all);
        Near.Equal(new Box(0.5, 1, 7, 3), row.Bounds);

        _scene.Play(row.ScaleBy(3));

        // each side is three times as far from (3.75, 2)
        Near.Equal(new Box(-6, -1, 13.5, 5), row.Bounds);
        Near.Equal(new Box(-1.5, -1, 10.5, 5), _box.Bounds);
        Near.Equal(new Box(12, 0.5, 13.5, 3.5), last.Bounds);
        Assert.Equal((3, 3), (_box.Scale, last.Scale));

        // and with every group around that
        _scene.Play(all.ScaleBy(0.5));
        Near.Equal(new Box(3.75 - 4.875, 0.5, 3.75 + 4.875, 3.5), row.Bounds);
    }

    [Fact]
    public void NextTo_WhenItMovesOffInAGroupThatGrows_GrowsAsOne()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        var group = _scene.Group(_target, _box);
        _scene.Add(group);
        _scene.Play(_box.MoveBy((0, 1)), _box.ScaleBy(0.5));
        var (before, middle) = (_box.Bounds, group.Center);

        _scene.Play(group.ScaleBy(2));
        Near.Equal(middle + 2 * (before.Center - middle), _box.Bounds.Center);
        Assert.Equal(2 * before.Width, _box.Bounds.Width, 1e-12);

        // 1 is 1 on the scene, however large it is by now
        _scene.Play(_box.MoveBy((0, 1)));
        Near.Equal(middle + 2 * (before.Center - middle) + (0, 1), _box.Bounds.Center);
    }

    [Fact]
    public void NextTo_WhenOnlyOneOfThemIsInTheGroup_KeepsItsSize()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        var (own, others) = (_scene.Group(_box), _scene.Group(_target));
        _scene.Add(own, others);

        _scene.Play(own.ScaleBy(3), others.ScaleBy(2));

        Near.Equal(new Box(2, 1, 6, 3), _box.Bounds);
        Assert.Equal(1, _box.Scale);
    }

    [Fact]
    public void NextTo_ForSomethingOnAPlaneInTheGroup_GrowsWithBoth()
    {
        // a unit of the plane is 2 on the scene, and the group makes it 6
        var plane = _scene.Plane(x: (0, 1), y: (0, 1), unit: 2);
        var spot = plane.Rectangle((0.5, 0.5), 1, 1);
        _box.NextTo(spot, Side.Right, gap: 1);
        var group = _scene.Group(plane, _box);
        _scene.Add(plane, spot, _box);

        _scene.Play(group.ScaleBy(3));

        Assert.Equal((6, 12, 6), (Round(spot.Bounds.Width), Round(_box.Bounds.Width), Round(_box.Bounds.Height)));
        Assert.Equal(3, Round(_box.Bounds.Left - spot.Bounds.Right));

        // both on the plane, which makes them larger already
        var beside = plane.Rectangle((0, 0), 1, 1).NextTo(spot, Side.Above, gap: 0);
        plane.Group(beside);
        Assert.Equal(6, Round(beside.Bounds.Width));

        static double Round(double value) => Math.Round(value, 12);
    }

    [Fact]
    public void NextTo_WhenItIsToHaveAScaleWhileTheGroupGrows_Throws()
    {
        _box.NextTo(_target, Side.Right);
        var label = _target.Label("a");
        var group = _scene.Group(_target, _box);
        _scene.Add(group);
        _scene.Start(group.ScaleBy(2).Over(2));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_box.Change(b => b.Scale = 5)));
        Assert.Throws<InvalidOperationException>(() => _scene.Play(label.Change(l => l.Scale = 5)));
        _scene.Start(label.Change(l => l.Angle = 1));
        _scene.Start(_box.Change(b => b.Angle = 1));

        _scene.Wait(2);
        _scene.Play(_box.Change(b => b.Scale = 5), label.Change(l => l.Scale = 5), group.MoveBy((1, 0)));
        Assert.Equal((5, 5), (_box.Scale, label.Scale));
    }

    [Fact]
    public void NextTo_InALiveThatGrows_GrowsWithIt()
    {
        var live = _scene.Live(() =>
        {
            var dot = _scene.Dot((0, 0), radius: 0.5);

            return _scene.Group<Drawable>(dot, _scene.Rectangle((0, 0), 1, 1).NextTo(dot, Side.Right, gap: 0));
        });
        _scene.Add(live);

        _scene.Play(live.ScaleBy(2));

        Assert.Equal((4, 2), (live.Bounds.Width, live.Bounds.Height));
    }

    [Fact]
    public void NextTo_OnAPlane_KeepsItsShapeAlsoWhenThatIsFlat()
    {
        var plane = _scene.Plane(unit: 2);
        var dot = plane.Dot((1, 1), radius: 0.5);
        var box = plane.Rectangle((0, 0), width: 1, height: 1).NextTo(dot, Side.Right, gap: 0.5);
        _scene.Add(plane, dot, box);
        Near.Equal(new Box(3, 1, 5, 3), box.Bounds);
        Near.Equal((2, 1), box.Center); // in the coordinates of the plane

        _scene.Play(plane.Apply(Matrix<double>.From([[1, 1], [0, 0]])));

        Near.Equal(new Box(5, -1, 7, 1), box.Bounds);
        Near.Equal([(5, -1), (7, -1), (7, 1), (5, 1)], ((Area)_scene.PictureAt(1).Pieces[^1]).Corners);
    }

    [Fact]
    public void NextTo_SomethingPinned_KeepsItsPlaceOnThePictureToo()
    {
        _target.Pinned = true;
        _box.NextTo(_target, Side.Below);
        var third = _scene.Text((0, 0), "fox").NextTo(_box, Side.Below);
        _scene.Add(_target, _box, third);
        var before = _scene.PictureAt(0).ToSvg();

        _scene.Play(_scene.Camera.ZoomTo((3, 1), width: 4));

        Assert.Equal(before, _scene.PictureAt(1).ToSvg());
        Assert.Contains(
            "Pin what it is beside", Assert.Throws<InvalidOperationException>(() => _box.Pinned = true).Message);
        Assert.Throws<InvalidOperationException>(() => _target.NextTo(_scene.Dot((0, 0)), Side.Left));
    }

    [Fact]
    public void NextTo_WhenItIsToGoToAFixedPlace_SaysWhatToWriteInstead()
    {
        _box.NextTo(_target, Side.Left);
        _scene.Add(_box, _target);

        Animation[] moves = [_box.MoveTo((0, 0)), _box.Rotate(1, about: (0, 0)), _box.ScaleBy(2, about: (0, 0))];
        foreach (var move in moves)
        {
            var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(move));
            Assert.Contains("kept beside the Dot at (1, 2)", error.Message);
            Assert.Contains("MoveBy", error.Message);
        }

        Assert.Throws<InvalidOperationException>(() => _box.Center = (0, 0));

        // and the other way round: it is on its way somewhere already
        var other = _scene.Dot((0, 0));
        _scene.Add(other);
        _scene.Start(other.MoveTo((3, 3)).After(1));
        Assert.Throws<InvalidOperationException>(() => other.NextTo(_target, Side.Left));
        _scene.Wait(2);
        other.NextTo(_target, Side.Left);
    }

    [Fact]
    public void NextTo_InACircle_NamesBoth()
    {
        _box.NextTo(_target, Side.Right);

        AssertCircle(_target, _box, "Rectangle beside the Dot at (1, 2) goes where the Dot at (1, 2) goes");
        AssertCircle(_box, _box, "cannot be put beside itself");

        // through a third, a label, a frame, an arrow, a group and a plane
        var third = _scene.Dot((5, 5)).NextTo(_box, Side.Above);
        AssertCircle(_target, third, "Dot above the Rectangle beside the Dot at (1, 2)");
        AssertCircle(_target, _target.Label("fox"), "Text \"fox\" beside the Dot at (1, 2)");
        AssertCircle(_target, _scene.Rectangle(_target), "Rectangle around the Dot at (1, 2)");
        AssertCircle(_target, _scene.Arrow(_scene.Dot((7, 7)), third), "Arrow between");
        AssertCircle(_target, _scene.Group(_scene.Dot((8, 8)), third), "Group");
        var group = _scene.Group(_target, _scene.Dot((3, 3)));
        AssertCircle(group, _box, "goes where the Group");
        AssertCircle(group, _target, "goes where the Group");
        var plane = _scene.Plane(x: (0, 1), y: (0, 1));
        AssertCircle(plane, plane.Dot((1, 1)), "goes where the Plane");

        // these only look like it: a segment goes nowhere with its plane, and the box does not go with that group
        plane.NextTo(plane.Segment(_scene.Dot((0, 0)), _target), Side.Left);
        third.NextTo(group, Side.Left);

        void AssertCircle(Drawable thing, Drawable target, string message) => Assert.Contains(
            message, Assert.Throws<ArgumentException>(() => thing.NextTo(target, Side.Left)).Message);
    }

    [Fact]
    public void NextTo_WhenItCannotBePutThere_Throws()
    {
        var arrow = _scene.Arrow(_box, _target);

        Assert.Throws<InvalidOperationException>(() => arrow.NextTo(_target, Side.Left));
        Assert.Contains(
            "follows something outside of it",
            Assert.Throws<ArgumentException>(
                () => _scene.Group(_box, arrow).NextTo(_scene.Dot((5, 5)), Side.Left)).Message);
        Assert.Throws<ArgumentException>(() => _target.NextTo(new Scene().Dot((0, 0)), Side.Left));
        Assert.Throws<InvalidOperationException>(() => _target.NextTo(_scene.Plane(), Side.Left));
        Assert.Throws<ArgumentOutOfRangeException>(() => _target.NextTo(_scene.Dot((0, 0)), Side.Left, gap: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _target.NextTo(_scene.Dot((0, 0)), (Side)5));
        Assert.Throws<ArgumentNullException>(() => _target.NextTo(null!, Side.Left));
    }

    [Fact]
    public void NextTo_InAFunctionThatDraws_IsForWhatIsMadeThere()
    {
        Near.Equal((1, 3.5), _scene.At(0, () => _scene.Rectangle((0, 0), 4, 2).NextTo(_target, Side.Above, 0).Center));
        Assert.Throws<InvalidOperationException>(() => _scene.At(0, () => _box.NextTo(_target, Side.Above)));

        _scene.Add(_box);
        Assert.Throws<InvalidOperationException>(
            () => _scene.Play(_box.Change(b => b.NextTo(_target, Side.Above))));
    }

    [Fact]
    public void Copy_OfSomethingBesideAnother_IsBesideTheSameOrItsCopy()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        _box.Opacity = 0.5;
        var alone = _box.Copy();
        var pair = _scene.Group<Drawable>(_box, _target).Copy();

        _target.Center = (0, 0);
        pair.Members[1].Center = (-5, 0);

        Near.Equal((2.5, 0), alone.Center);
        Near.Equal((-2.5, 0), pair.Members[0].Center);

        // and that of a member of a group that is beside something is where one saw it
        var other = _scene.Dot((0, 1), radius: 0.5);
        _scene.Group(other, _scene.Dot((0, 0), radius: 0.5)).NextTo(_target, Side.Below, gap: 0);
        Near.Equal((0, -1), other.Center);
        Near.Equal((0, -1), other.Copy().Center);
    }

    [Fact]
    public void Copy_OfOneFromAGroupThatHasGrown_LooksTheSame()
    {
        _box.NextTo(_target, Side.Right, gap: 0.5);
        var pair = _scene.Group(_target, _box);
        var all = _scene.Group(pair);
        _scene.Add(all);
        _scene.Play(_box.MoveBy((0, 1)));
        _scene.Play(pair.ScaleBy(3), all.ScaleBy(0.5));

        foreach (var (original, copy) in new (Drawable, Drawable)[]
        {
            (_box, _box.Copy()), (_box, pair.Copy().Members[1]), (_box, ((Group)all.Copy().Members[0]).Members[1]),
        })
        {
            Near.Equal(original.Bounds, copy.Bounds);
            Assert.Equal(1.5, copy.Scale, 1e-12);
        }
    }

    [Fact]
    public void Copy_WhenItHasMovedAwayFromThere_KeepsTheSameDistance()
    {
        _box.NextTo(_target, Side.Right, gap: 0);
        _scene.Add(_box, _target);
        _scene.Play(_box.MoveBy((0, 1)));

        Near.Equal((3.5, 3), _box.Center);
        Near.Equal((3.5, 3), _box.Copy().Center);
    }
}
