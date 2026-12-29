using Covary.Animate.Drawing;
using Covary.Animate.Shapes;

namespace Covary.Animate.Tests.Shapes;

public class GroupTests
{
    private const double QuarterTurn = Math.PI / 2;

    private readonly Scene _scene = new();
    private readonly Dot _left;
    private readonly Dot _right;
    private readonly Group<Dot> _pair;

    public GroupTests()
    {
        _left = _scene.Dot((1, 1));
        _right = _scene.Dot((3, 1));
        _pair = _scene.Group(_left, _right);
    }

    [Fact]
    public void Center_WhenMade_IsTheMiddleOfTheBoxAndMovesNobody()
    {
        Assert.Equal((2, 1), _pair.Center);
        Assert.Equal((0, 1), (_pair.Angle, _pair.Scale));
        Assert.Equal((1, 1), _left.Center);
        Assert.Equal([_left, _right], _pair.Members);

        // a member of the group that stands out decides the box, and not how many there are
        var mixed = _scene.Group(_scene.Rectangle((0, 0), (4, 2)), _scene.Segment((0, 0), (10, 0)));
        Assert.Equal((5, 1), mixed.Center);
        Assert.IsType<Group>(mixed);
    }

    [Fact]
    public void Members_AfterTheGroupHasMovedTurnedAndGrown_SayWhereTheyAreSeen()
    {
        _right.Angle = 0.1;
        _right.Scale = 3;
        _scene.Add(_pair);

        // the right one is 1 to the right of the middle. Twice as far and a quarter turn on, it is 2 above
        _scene.Play(_pair.MoveBy((3, 0)), _pair.Rotate(QuarterTurn), _pair.ScaleBy(2));

        Near.Equal((5, 3), _right.Center);
        Near.Equal((5, -1), _left.Center);
        Assert.Equal((QuarterTurn + 0.1, 6), (_right.Angle, _right.Scale));
        Near.Equal((5, 1), _pair.Center);

        // halfway: 1.5 to the right, an eighth of a turn, and one and a half times as large
        var arm = 1.5 / Math.Sqrt(2);
        Near.Equal((3.5 + arm, 1 + arm), _scene.At(0.5, () => _right.Center));
    }

    [Fact]
    public void MoveTo_ForAMemberOfAGroupThatHasChanged_LandsThere()
    {
        // on the first draft of the design it went to 4 and said nothing
        _scene.Add(_pair);
        _scene.Play(_pair.MoveBy((3, 0)), _pair.Rotate(1), _pair.ScaleBy(2));

        _scene.Play(_left.MoveTo((1, 0)));
        Near.Equal((1, 0), _left.Center);

        _left.Center = (-2, 5);
        _left.Angle = 0.25;
        _left.Scale = 0.5;
        Near.Equal((-2, 5), _left.Center);
        Assert.Equal((0.25, 0.5), (_left.Angle, _left.Scale));
        Near.Equal((-2, 5), ((Disc)_scene.PictureAt(2).Pieces[0]).Center);
    }

    [Fact]
    public void MoveByRotateAndScaleBy_ForAMember_GoByWhatIsSeen()
    {
        _scene.Add(_pair);
        _scene.Play(_pair.Rotate(QuarterTurn), _pair.ScaleBy(2));
        var from = _left.Center;

        _scene.Play(_left.MoveBy((3, 1)));
        Near.Equal(from + (3, 1), _left.Center);

        _scene.Play(_left.Rotate(Math.PI, about: (0, 0)));
        Near.Equal(-(from + (3, 1)), _left.Center);

        _scene.Play(_left.ScaleBy(3, about: (0, 0)));
        Near.Equal(-3 * (from + (3, 1)), _left.Center);
        Assert.Equal(6, _left.Scale);
    }

    [Fact]
    public void RotateAndScaleBy_AfterTheGroupHasMoved_AreAboutWhereThePointIsByThen()
    {
        _scene.Add(_pair);

        // the group takes it from (1, 1) to (1, 3), and half a turn about (1, 1) from there to (1, -1)
        _scene.Play(_pair.MoveBy((0, 2)), _left.Rotate(Math.PI, about: (1, 1)).After(1));
        Near.Equal((1, -1), _left.Center);

        _scene.Play(_pair.MoveBy((0, 2)), _left.ScaleBy(3, about: (1, 0)).After(1));
        Near.Equal((1, 3), _left.Center);
    }

    [Fact]
    public void MoveBy_WhileTheGroupMovesAndTurns_AddsToThat()
    {
        _scene.Add(_pair);

        _scene.Play(_pair.MoveBy((3, 0)), _right.MoveBy((0, 1)), _right.Rotate(1));
        Near.Equal((6, 2), _right.Center);
        Assert.Equal(1, _right.Angle);
        Near.Equal((4, 1), _left.Center);

        // it walks 1 to the right on something that makes a quarter turn, and so ends up 1 higher
        var from = _right.Center - _pair.Center;
        _scene.Play(_right.MoveBy((1, 0)), _pair.Rotate(QuarterTurn));
        Near.Equal(_pair.Center + (-from.Y, from.X + 1), _right.Center);
    }

    [Fact]
    public void MoveTo_WhileTheGroupMoves_Throws()
    {
        // it would end 3 to the right of the point that was asked for
        Func<Animation>[] toFixedPlaces =
        [
            () => _left.MoveTo((1, 0)),
            () => _left.Change(d => d.Center = (1, 0)),
            () => _left.Change(d => d.Angle = 1),
            () => _left.Rotate(1, about: (0, 0)),
            () => _left.ScaleBy(2, about: (0, 0)),
        ];

        _scene.Add(_pair);
        foreach (var make in toFixedPlaces)
        {
            var error = Assert.Throws<InvalidOperationException>(
                () => _scene.Play(_pair.MoveBy((3, 0)), make()));
            Assert.Contains("Group.Center has to stand still", error.Message);
            _scene.Wait();
            Assert.Throws<InvalidOperationException>(() => _scene.Play(make(), _pair.MoveBy((3, 0))));
            _scene.Wait();
        }
    }

    [Fact]
    public void MoveTo_BeforeOrAfterTheGroupMoves_IsFine()
    {
        _scene.Add(_pair);

        _scene.Play(Animation.InTurn(_pair.MoveBy((3, 0)), _left.MoveTo((1, 0)), _pair.MoveBy((0, 2))));

        Near.Equal((1, 0), _scene.At(2, () => _left.Center));
        Near.Equal((1, 2), _left.Center);
    }

    [Fact]
    public void GroupMove_WhenAMemberGoesSomewhereLater_CannotComeInBetween()
    {
        _scene.Add(_pair);
        _scene.Start(_left.MoveTo((1, 0)).After(5));

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_pair.MoveBy((3, 0))));
    }

    [Fact]
    public void Group_WhenAMemberIsAlreadyOnItsWay_CannotMoveUntilThatIsThere()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        var move = _scene.Start(dot.MoveTo((1, 0)).Over(3));

        var group = _scene.Group(dot);

        Assert.Throws<InvalidOperationException>(() => _scene.Play(group.MoveBy((3, 0))));
        _scene.WaitFor(move);
        _scene.Play(group.MoveBy((3, 0)));
        Near.Equal((4, 0), dot.Center);
    }

    [Fact]
    public void Ends_OfAnArrowInAGroupThatHasChanged_CanBeReadAndSet()
    {
        var arrow = _scene.Arrow((0, 0), (2, 0));
        var group = _scene.Group(arrow);
        _scene.Add(group);
        _scene.Play(group.Rotate(QuarterTurn), group.ScaleBy(2));
        Near.Equal((1, 2), arrow.To);

        _scene.Play(arrow.Change(a => a.To = (5, 5)));

        Near.Equal((5, 5), arrow.To);
        Near.Equal((1, -2), arrow.From);
    }

    [Fact]
    public void Groups_InsideAGroup_AddUp()
    {
        var other = _scene.Dot((8, 1));
        var all = _scene.Group(_pair, other);
        _scene.Add(all);

        _scene.Play(_pair.ScaleBy(2), all.MoveBy((0, 3)));

        Near.Equal((0, 4), _left.Center);
        Near.Equal((8, 4), other.Center);
        Near.Equal((2, 4), _pair.Center);
        Assert.Equal([all], _scene.Shown);

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_left.MoveTo((0, 0)), all.MoveBy((1, 0))));
    }

    [Fact]
    public void Group_OfThingsThatAreShown_ChangesNothingUntilItMoves()
    {
        var between = _scene.Dot((2, 2));
        _scene.Add(_left, between);
        _scene.Wait();
        var before = _scene.PictureAt(1).ToSvg();

        var group = _scene.Group(_scene.Circle((0, 0), 1), between);
        Assert.Equal(before, _scene.PictureAt(1).ToSvg());
        Assert.Equal([_pair, group], _scene.Shown);

        _scene.Play(group.MoveBy((1, 0)));
        Near.Equal((3, 2), between.Center);
        Near.Equal((2, 2), _scene.At(0.5, () => between.Center));
    }

    [Fact]
    public void FadeInAndOut_OfAGroup_TakesAllMembers()
    {
        _scene.Play(_pair.FadeIn());
        Assert.Equal([0.5, 0.5], _scene.PictureAt(0.5).Pieces.Select(piece => piece.Opacity));
        Assert.Equal([_pair], _scene.Shown);
        Assert.Throws<InvalidOperationException>(() => _scene.Add(_left));
        _scene.Wait();

        _scene.Play(_pair.FadeOut());
        Assert.Empty(_scene.Shown);
        Assert.Contains(
            "The Group at (2, 1) is not on the scene at 3 s, so it cannot go. It has gone by then",
            Assert.Throws<InvalidOperationException>(() => _scene.Remove(_pair)).Message);
    }

    [Fact]
    public void Members_ThatComeOneByOne_BringTheGroup()
    {
        // the words of a title
        _scene.Play(Animation.Staggered(0.5, _pair.Members.Select(dot => dot.FadeIn())));
        Assert.Equal([_pair], _scene.At(0.25, () => _scene.Shown));

        // one has gone already, and the rest go with the group
        _scene.Remove(_left);
        _scene.Play(_scene.Shown.Select(it => it.FadeOut()));
        Assert.Empty(_scene.Shown);
    }

    [Fact]
    public void FadeOut_OfAGroupAndAMember_LetsEachGoInItsOwnWay()
    {
        _scene.Add(_pair);

        _scene.Play(_pair.FadeOut().Over(2), _left.FadeOut());

        Assert.Equal([_right], _scene.At(1.5, () => _scene.Everyone()));
        Assert.Empty(_scene.Shown);

        // and it can come back at once
        _scene.Play(_pair.FadeIn());
        _scene.Play(Animation.InTurn(_pair.FadeOut(), _pair.FadeIn()));
        Assert.Equal([_pair], _scene.Shown);
    }

    [Fact]
    public void FadeOut_WhenAMemberWouldStayLonger_SaysWhich()
    {
        _scene.Add(_pair);
        _scene.Start(_left.FadeOut().After(2));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_pair.FadeOut()));

        Assert.Contains("The Group at (2, 1) goes from 0 s to 1 s", error.Message);
        Assert.Contains("the Dot at (1, 1) has been told to be there longer", error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FadeOut_WhenAMemberTakesLongerInTheSamePlay_LetsItInEitherOrder(bool isGroupFirst)
    {
        var all = _scene.Group(_pair, _scene.Dot((5, 5)));
        _scene.Add(all);

        // two groups and a member, and each inner one takes longer
        Animation[] leaving = [all.FadeOut(), _pair.FadeOut().Over(2), _left.FadeOut().Over(4)];
        if (!isGroupFirst) Array.Reverse(leaving);
        _scene.Play(leaving);

        Assert.Equal([0.5, 1 - Easing.Smooth(0.25), 1 - Easing.Smooth(0.125)], OpacitiesAt(0.5).Order());
        Assert.Equal([_left, _right], _scene.At(1, () => _scene.Everyone()));
        Assert.Equal([_left], _scene.At(2, () => _scene.Everyone()));
        Assert.Equal([0.5], OpacitiesAt(2));
        Assert.Empty(_scene.Everyone());
    }

    [Fact]
    public void FadeOut_WhenEachMemberIsInTheSamePlay_LetsAllGoInTheirOwnWay()
    {
        _scene.Add(_pair);

        _scene.Play(_pair.FadeOut(), _left.FadeOut().Over(2), _right.Erase().Over(3));

        Assert.Equal([_right], _scene.At(2, () => _scene.Everyone()));
        Assert.Empty(_scene.Everyone());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void FadeOut_WhenAPlaneOrAnOwnerInAGroupWouldGoFirst_Throws(bool isLabel, bool isGroupFirst)
    {
        var plane = _scene.Plane();
        var dot = plane.Dot((1, 0));
        Drawable inside = isLabel ? _left.Label("a") : dot;
        var group = _scene.Group(plane, _pair);
        _scene.Add(group, dot);
        Animation[] leaving = [group.FadeOut(), inside.FadeOut().Over(2)];
        if (!isGroupFirst) Array.Reverse(leaving);

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(leaving));

        Assert.Contains($"the {inside.Description} has been told to be there longer", error.Message);
    }

    [Fact]
    public void FadeOut_WhenAMemberIsToComeMeanwhile_ThrowsAndLaterDoesNot()
    {
        _scene.Add(_left);
        _scene.Start(_right.FadeIn().After(1));
        Assert.Throws<InvalidOperationException>(() => _scene.Play(_pair.FadeOut().Over(2)));

        var scene = new Scene();
        var (a, b) = (scene.Dot((0, 0)), scene.Dot((1, 0)));
        var group = scene.Group(a, b);
        scene.Add(a);
        scene.Start(b.FadeIn().After(1));
        scene.Play(group.FadeOut());
        scene.Wait();
        Assert.Equal([b], scene.Everyone());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Enter_ForAMemberWhoseGroupIsAboutToGo_Throws(bool atOnce)
    {
        _scene.Add(_left);
        _scene.Start(_pair.FadeOut().After(2));

        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            if (atOnce) _scene.Add(_right);
            else _scene.Play(_right.FadeIn());
        });

        Assert.Contains("The Group at (2, 1) goes from 2 s to 3 s", error.Message);
    }

    [Fact]
    public void FadeIn_OfAMember_WorksIfItsGroupIsToldLaterOrHasGone()
    {
        _scene.Add(_left);

        // the group takes it along if it is there by then, also in the same Play
        _scene.Play(_right.FadeIn(), _pair.FadeOut().After(2));
        Assert.Equal([_left, _right], _scene.At(1.5, () => _scene.Everyone()));
        Assert.Equal([0.5, 0.5], _scene.PictureAt(2.5).Pieces.Select(piece => piece.Opacity));
        Assert.Empty(_scene.Shown);

        _scene.Play(_right.FadeIn());
        Assert.Equal([_right], _scene.Everyone());
    }

    [Fact]
    public void FadeOut_WhenAllAreGoingAlready_Throws()
    {
        var outer = _scene.Group(_pair);
        _scene.Add(outer);
        _scene.Start(_pair.FadeOut());

        Assert.Throws<InvalidOperationException>(() => _scene.Play(_pair.FadeOut()));
        Assert.Throws<InvalidOperationException>(() => _scene.Play(outer.FadeOut()));

        // twice in one Play, or once with the group around it, which has taken all of it along by then
        _scene.Wait(2);
        _scene.Play(_pair.FadeIn());
        Assert.Throws<InvalidOperationException>(() => _scene.Play(_pair.FadeOut(), _pair.FadeOut().Over(2)));
        _scene.Wait(3);
        _scene.Play(_pair.FadeIn());
        Assert.Throws<InvalidOperationException>(
            () => _scene.Play(outer.FadeOut().Over(2), _pair.FadeOut().After(0.5)));
    }

    [Fact]
    public void GrowAndPulse_OfAGroup_AreAboutItsMiddle()
    {
        _scene.Play(_pair.Grow());
        Near.Equal([(1.5, 1), (2.5, 1)], CentersAt(0.5));
        Assert.Equal(0.045, ((Disc)_scene.PictureAt(0.5).Pieces[0]).Radius, 1e-15);

        _scene.Play(_pair.Pulse());
        Near.Equal([(0.8, 1), (3.2, 1)], CentersAt(1.5));
        Assert.Equal((1, 1), _scene.At(1.5, () => _left.Center));
    }

    [Fact]
    public void Pulse_WhileSomethingGrows_SwellsWhatThereIsOfIt()
    {
        var arrow = _scene.Arrow((4, 0));

        _scene.Play(arrow.Grow(), arrow.Pulse());

        // halfway it goes from (0, 0) to (2, 0), and swells by a fifth about its middle at (2, 0)
        Near.Equal([(-0.4, 0), (2, 0)], ((Line)_scene.PictureAt(0.5).Pieces[0]).Points);
    }

    [Fact]
    public void OpacityAndLayer_OfAGroup_HoldForItsMembers()
    {
        var above = _scene.Dot((9, 0));
        _scene.Add(_pair, above);
        _pair.Opacity = 0.5;
        _left.Opacity = 0.5;
        _pair.Layer = 1;
        _left.Layer = 1;

        Assert.Equal([1, 0.5, 0.25], _scene.PictureAt(0).Pieces.Select(piece => piece.Opacity));
        Assert.Equal(1, _right.Opacity);
    }

    [Fact]
    public void Group_WhenMembersCannotBeOne_NamesThem()
    {
        var plane = _scene.Plane();
        var stranger = new Scene().Dot((7, 7));

        AssertRefused("members[1] is null", [_scene.Dot((0, 0)), null!]);
        AssertRefused("The Dot at (1, 1) is in a group already, and stays in that", [_left]);
        AssertRefused("The Dot at (7, 7) is on another canvas", [stranger]);
        AssertRefused("The Dot at (4, 4) is on another canvas", [plane.Dot((4, 4))]);
        var twice = _scene.Dot((5, 5));
        AssertRefused("The Dot at (5, 5) is in the group twice", [twice, _scene.Dot((6, 6)), twice]);

        // nothing has been changed by the attempts, and a plane may bring what is on it
        Assert.Equal(2, _scene.Group(twice, _scene.Dot((6, 6))).Members.Count);
        _scene.Group(plane, plane.Dot((4, 4)));

        void AssertRefused(string message, Drawable[] members) =>
            Assert.Contains(message, Assert.Throws<ArgumentException>(() => _scene.Group(members)).Message);
    }

    [Fact]
    public void Group_WhenItIsEmpty_ComesMovesAndGoesAndDrawsNothing()
    {
        // such as the packets on their way before there are any
        var empty = _scene.Group();
        var dots = _scene.Group<Dot>([]);
        Assert.Equal((0, 0), empty.Center);

        _scene.Play(empty.FadeIn(), dots.Grow());
        Assert.Equal([empty, dots], _scene.Shown);
        _scene.Play(empty.MoveTo((3, 1)), dots.Pulse(), empty.Rotate(1), dots.FadeTo(0.5));
        Assert.Equal((3, 1), empty.Copy().Center);
        Assert.Equal(3, _scene.Shown.Count);
        _scene.Play(empty.FadeOut(), dots.Erase());

        Assert.Equal((3, 1), empty.Center);
        Assert.Single(_scene.Shown);
        foreach (var time in new[] { 0, 0.5, 1.5, 2.5, 3 }) Assert.Empty(_scene.PictureAt(time).Pieces);

        // it still has to be there, as everything else does
        Assert.Throws<InvalidOperationException>(() => _scene.Play(dots.MoveBy((1, 0))));
        Assert.Throws<InvalidOperationException>(() => _scene.Remove(empty));
        _scene.Add(empty);
        Assert.Throws<InvalidOperationException>(() => _scene.Add(empty));
    }

    [Fact]
    public void Group_WhenOnlyAPartOfItIsEmpty_IsTheSameAsWithoutThat()
    {
        var group = _scene.Group(_scene.Group(), _scene.Rectangle((5, 5), 2, 2));
        _scene.Add(group);

        _scene.Play(group.MoveBy((1, 0)), _scene.Camera.ZoomTo(group));

        Near.Equal(new Box(5, 4, 7, 6), group.Bounds);
        Near.Equal((6, 5), _scene.Camera.Center);
        Assert.Equal([group], _scene.Shown);
        _scene.Play(group.FadeOut());
        Assert.Empty(_scene.Shown);
    }

    [Fact]
    public void Group_WhenItIsEmpty_RefusesWhateverNeedsABox()
    {
        var empty = _scene.Group(_scene.Group());
        var dot = _scene.Dot((1, 0));
        _scene.Add(empty, dot);

        Assert.All(
        [
            () => _ = empty.Bounds,
            () => _scene.Camera.ZoomTo(empty),
            () => dot.NextTo(empty, Side.Right),
            () => empty.NextTo(dot, Side.Right),
            () => empty.Label("a"),
            () => _scene.Arrow(dot, empty),
            () => _scene.Segment(empty, dot),
            () => _scene.Rectangle(empty),
            () => _scene.Rectangle([dot, empty]),
        ],
        (Action act) => Assert.Contains(
            "The Group at (0, 0) is empty at 0 s, so there is no box around it",
            Assert.Throws<InvalidOperationException>(act).Message));
    }

    [Fact]
    public void Group_InsideAFunctionThatDraws_CanOnlyHaveWhatWasMadeThere()
    {
        var outside = _scene.Dot((0, 0));

        Assert.Throws<InvalidOperationException>(() => _scene.At(0, () => _scene.Group(outside)));
        Assert.Equal((0, 0), _scene.At(0, () => _scene.Group(_scene.Dot((0, 0))).Center));
        _scene.Group(outside);
    }

    private double[] OpacitiesAt(double time) => [.. _scene.PictureAt(time).Pieces.Select(piece => piece.Opacity)];

    private Point[] CentersAt(double time) =>
        [.. _scene.PictureAt(time).Pieces.Select(piece => ((Disc)piece).Center)];
}
