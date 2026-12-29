using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Bindings;

/// <summary>Things that are bound and go by others, or are gone by.</summary>
public class BoundAmongOthersTests
{
    private const double QuarterTurn = Math.PI / 2;

    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });
    private readonly Number _x;
    private readonly Dot _dot;

    public BoundAmongOthersTests()
    {
        // on a parabola
        _x = _scene.Number(1);
        _dot = _scene.Dot((0, 0), radius: 0.5).Bind(d => d.Center = (_x, _x * _x));
    }

    [Fact]
    public void Bind_ForSomethingThatIsOnlyFollowed_IsCheckedLikeAnythingElse()
    {
        // nobody sees the target, but the arrow goes there
        var place = 1.0;
        var target = _scene.Dot((0, 0)).Bind(d => d.Center = (place, 3));
        _scene.Add(_dot, _scene.Arrow(_dot, target));
        _scene.Wait();
        place = 2;

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0));
        Assert.Contains("reads a variable", error.Message);
    }

    [Fact]
    public void Bind_WhenAnotherFunctionReadsWhatThisOneHasSetSoFar_NeedsItsOwnAnswer()
    {
        // the width of the box goes by the place of the dot, and that by its height, which is set already
        var box = _scene.Rectangle((0, 0), 1, 1);
        var dot = _scene.Dot((0, 0)).Bind(d => d.Center = (box.Height, 0));

        var error = Assert.Throws<InvalidOperationException>(() => box.Bind(b =>
        {
            b.Height = 2;
            b.Width = dot.Center.X;
        }));
        Assert.Contains("needs its own answer", error.Message);
    }

    [Fact]
    public void Bind_ForTheCamera_KeepsADotInTheMiddle()
    {
        _scene.Add(_dot);
        Assert.Same(_scene.Camera, _scene.Camera.Bind(c => c.Center = _dot.Center));

        _scene.Play(_x.To(3).With(Easing.Linear));

        foreach (var time in new[] { 0, 0.3, 1 }) Near.Equal((0, 0), DiscAt(time).Center);
        Near.Equal((2, 4), _scene.At(0.5, () => _scene.Camera.Center));

        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(_scene.Camera.Reset()));
        Assert.Contains("Camera.Center goes by the function given to Bind from 0 s on", error.Message);
        _scene.Camera.Unbind();
        _x.Value = 0;
        Assert.Equal((3, 9), _scene.Camera.Center);
        Assert.Throws<InvalidOperationException>(_scene.Camera.Unbind);
    }

    [Fact]
    public void Bind_ForTheWidthOfTheCamera_CanGoByTheBoxAroundACircle()
    {
        // a circle has more corners close up, but the box around it does not go by the camera
        var circle = _scene.Circle((0, 0), 1).Bind(c => c.Radius = _x);
        var spot = _scene.Live(() => _scene.Dot((circle.Bounds.Right, 0)));
        _scene.Add(circle, spot, _dot);
        _scene.Camera.Bind(c =>
        {
            c.Width = 4 * circle.Bounds.Width;
            c.Center = spot.Center;
        });

        _scene.Play(_x.To(0.01).With(Easing.Linear));

        foreach (var (time, radius) in new[] { (0, 1), (0.5, 0.505), (1, 0.01) })
        {
            var (center, width) = _scene.At(time, () => (_scene.Camera.Center, _scene.Camera.Width));
            Near.Equal((radius, 0), center);
            Assert.Equal(8 * radius, width, 1e-12);
            Assert.Equal(4, Box.Around(CornersAt(time)).Width, 1e-9);
        }

        // 16 / 0.08 is 200 times closer
        Assert.Equal(256 * 15, CornersAt(1).Count);

        IReadOnlyList<Point> CornersAt(double time) =>
            _scene.PictureAt(time).Pieces.OfType<Area>().Single().Corners;
    }

    [Fact]
    public void Bind_ForBothEndsOfAnArrow_TakesThemThereHoweverItsGroupMoves()
    {
        var arrow = _scene.Arrow((9, 9)).Bind(a => { a.From = (_x, 0); a.To = _dot.Center; });
        var group = _scene.Group(arrow, _scene.Dot((5, 5)));
        _scene.Add(group, _dot);

        _scene.Play(_x.To(3).With(Easing.Linear), group.Rotate(1), group.MoveBy((3, 2)), arrow.Recolor(SceneColor.Red));

        foreach (var (time, x) in new[] { (0, 1), (0.5, 2), (1, 3) })
        {
            var line = (Line)_scene.PictureAt(time).Pieces.First(piece => piece is Line);
            Near.Equal([(x, 0), (x, x * x)], line.Points);
            Near.Equal((x, x * x / 2.0), _scene.At(time, () => arrow.Center));
        }

        Assert.Throws<InvalidOperationException>(() => arrow.To = (0, 0));
        arrow.Unbind();
        arrow.To = (0, 0);
        Near.Equal((3, 0), arrow.From);
    }

    [Fact]
    public void Bind_ForOneEndOfALine_LeavesTheOtherWhereItIs()
    {
        var line = _scene.Segment((1, 1), (2, 1));
        line.Angle = QuarterTurn; // so it is from (1.5, 0.5) to (1.5, 1.5)
        line.Bind(s => s.To = s.From + (0, _x));
        var other = _scene.Segment((0, 0), (1, 0)).Bind(s => s.From = _dot.Center);
        _scene.Add(line, other);
        _scene.Play(_x.To(4).With(Easing.Linear));

        Assert.All([0, 0.5, 1], time =>
        {
            var x = 1 + 3 * time;
            var ((from, to), (otherFrom, otherTo)) = _scene.At(
                time, () => ((line.From, line.To), (other.From, other.To)));
            Near.Equal((1.5, 0.5), from);
            Near.Equal((1.5, 0.5 + x), to);
            Near.Equal((x, x * x), otherFrom);
            Near.Equal((1, 0), otherTo);
        });

        line.Unbind();
        _x.Value = 0;
        Near.Equal((1.5, 0.5), line.From);
        Near.Equal((1.5, 4.5), line.To);
        Assert.Contains("needs its own answer",
            Assert.Throws<InvalidOperationException>(() => line.Bind(s => s.From += (_x, 0))).Message);
    }

    [Fact]
    public void Bind_ForAMemberOfAGroupThatMoves_IsWhereOneSeesIt()
    {
        var member = _scene.Rectangle((0, 0), 2, 1).Bind(r => r.Center = (_x, 0));
        var group = _scene.Group(member, _scene.Dot((0, 3)));
        _scene.Add(group);

        _scene.Play(group.MoveBy((5, 5)), group.Rotate(QuarterTurn), group.ScaleBy(2), _x.To(3));

        // it turns and grows with the group, and only its center is its own
        Near.Equal((3, 0), member.Center);
        Assert.Equal((QuarterTurn, 2), (member.Angle, member.Scale));
        Near.Equal(new Box(2, -2, 4, 2), member.Bounds);

        // from here on it goes along again
        member.Unbind();
        _scene.Play(group.MoveBy((1, 0)));
        Near.Equal((4, 0), member.Center);
        Near.Equal((3, 0), _scene.At(1, () => member.Center));
    }

    [Fact]
    public void Bind_ForAGroup_TakesItsMembersAlong()
    {
        var left = _scene.Dot((-1, 0));
        var group = _scene.Group(left, _scene.Dot((1, 0)));
        group.Bind(g => { g.Center = (0, _x); g.Angle = _x; });
        _scene.Add(group);
        _x.Value = Math.PI;

        Near.Equal((1, Math.PI), left.Center);
        _scene.Play(left.MoveBy((1, 0)));
        Near.Equal((2, Math.PI), left.Center);

        // nobody can say where the group will be
        var error = Assert.Throws<InvalidOperationException>(() => _scene.Play(left.MoveTo((0, 0))));
        Assert.Contains("has to stand still from 1 s to 2 s, but it changes from 0 s on", error.Message);
    }

    [Fact]
    public void Bind_ForAGroupWhoseMemberIsOnItsWay_Throws()
    {
        var member = _scene.Dot((0, 0));
        var group = _scene.Group(member, _scene.Dot((1, 0)));
        _scene.Add(group);
        _scene.Start(member.MoveTo((3, 3)).Over(2));
        _scene.Wait();

        Assert.Throws<InvalidOperationException>(() => group.Bind(g => g.Center = (_x, 0)));
        _scene.Wait();
        group.Bind(g => g.Center = (_x, 0));
        Near.Equal((3.5, 3), member.Center); // the group went from (0.5, 0) to (1, 0)
    }

    [Fact]
    public void Bind_OnAPlaneThatBends_IsAPointOfThatPlane()
    {
        var plane = _scene.Plane((-4, 4), (-4, 4));
        var dot = plane.Dot((0, 0)).Bind(d => d.Center = (_x, 1));
        _scene.Add(plane, dot);

        _scene.Play(plane.Apply((x, y) => (x, y + x * x)), _x.To(3).With(Easing.Linear));

        Near.Equal((3, 10), DiscAt(1).Center);

        // halfway in time and, with the easing of the plane, on the way up
        Near.Equal((2, 1 + 4 * 0.5), DiscAt(0.5).Center);
        Assert.Equal((3, 1), dot.Center);
    }

    [Fact]
    public void Bind_ForAPlane_TurnsWhatIsOnIt()
    {
        var plane = _scene.Plane((-4, 4), (-4, 4)).Bind(p => p.Angle = _x);
        _scene.Add(plane, plane.Dot((2, 0)));

        _scene.Play(_x.To(QuarterTurn), plane.Apply(Matrix<double>.From([[2, 0], [0, 1]])));

        Near.Equal((0, 4), DiscAt(1).Center);
    }

    [Fact]
    public void Bind_WhenOthersGoByIt_TakesThemAlong()
    {
        var label = _dot.Label("P");
        var other = _scene.Dot((9, 1), radius: 0.5);
        var arrow = _scene.Segment(_dot, other);
        var frame = _scene.Rectangle([_dot, other], margin: 0);
        var beside = _scene.Rectangle((0, 0), 1, 1).NextTo(_dot, Side.Left, gap: 0);
        _scene.Add(_dot, other, arrow, frame, beside);

        _scene.Play(_x.To(-3).With(Easing.Linear));

        // a line is 1 high, and 0.2 away. x is 1 at first, 0 at 0.25 and -3 at the end
        Near.Equal((-3, 9 + 0.5 + 0.2 + 0.5), label.Center);
        Near.Equal((0, 1.2), _scene.At(0.25, () => label.Center));
        Near.Equal((-4, 9), beside.Center);
        Near.Equal(new Box(-3.5, 0.5, 9.5, 9.5), frame.Bounds);
        Near.Equal((1.5, 1), _scene.At(0, () => arrow.From));
        Near.Equal((3, 5), arrow.Center);
    }

    [Fact]
    public void Bind_ToSomethingThatIsBound_FollowsInTheSamePicture()
    {
        // each is 1 to the right of the one before it
        var row = new Dot[40];
        row[0] = _dot;
        for (var k = 1; k < row.Length; k++)
        {
            var before = row[k - 1];
            row[k] = _scene.Dot((0, 0)).Bind(d => (d.Center, d.Radius) = (before.Center + (1, 0), before.Radius));
        }

        _scene.Add(row);
        _scene.Play(_x.To(3));

        Near.Equal((3 + 39, 9), row[39].Center);
        Near.Equal((2 + 39, 4), ((Disc)_scene.PictureAt(0.5).Pieces[39]).Center);
    }

    [Fact]
    public void Bind_WhenTwoNeedEachOther_SaysWhichWay()
    {
        var a = _scene.Dot((3, 0));
        var b = _scene.Dot((4, 0));
        a.Bind(d => d.Center = b.Center + (1, 0));
        var error = Assert.Throws<InvalidOperationException>(() => b.Bind(d => d.Center = a.Center + (1, 0)));
        Assert.Contains(
            "The function given to Bind of the Dot at (4, 0) needs its own answer, by way of the function given to "
            + "Bind of the Dot at (3, 0)", error.Message);

        // also through a Live, and through something that stands beside it
        var scene = new Scene();
        var dot = scene.Dot((0, 0));
        var live = scene.Live(() => scene.Dot(dot.Center));
        Assert.Contains("by way of the Live", Assert.Throws<InvalidOperationException>(
            () => dot.Bind(d => d.Center = live.Center)).Message);

        scene = new Scene();
        dot = scene.Dot((0, 0));
        var box = scene.Rectangle((0, 0), 1, 1).NextTo(dot, Side.Right);
        Assert.Contains("needs its own answer", Assert.Throws<InvalidOperationException>(
            () => dot.Bind(d => d.Center = box.Center)).Message);
    }

    [Fact]
    public void Bind_ComparedWithALiveThatDoesTheSame_GivesTheSamePictures()
    {
        var (bound, live) = (Film(isBound: true), Film(isBound: false));

        Assert.All([0, 0.4, 1, 1.7, 2.5], time =>
            Assert.Equal(live.PictureAt(time).ToSvg(), bound.PictureAt(time).ToSvg()));

        static Scene Film(bool isBound)
        {
            var scene = new Scene();
            var x = scene.Number(-1);
            var plane = scene.Plane((-3, 3), (-3, 3));
            Drawable dot = isBound
                ? plane.Dot((0, 0), SceneColor.Rust).Bind(d => (d.Center, d.Radius) = ((x, x * x), 0.1 + x * x / 9))
                : scene.Live(() => plane.Dot((x, x * x), SceneColor.Rust, 0.1 + x * x / 9));
            dot.Label("P", Side.Right);
            scene.Add(plane, scene.Rectangle(dot, margin: 0.2));
            scene.Play(dot.FadeIn(), x.To(0));
            scene.Play(x.To(1.5), plane.Apply(Matrix<double>.From([[1, 1], [0, 1]])), scene.Camera.ZoomTo((1, 1), 9));
            scene.Play(dot.Pulse(), plane.Rotate(1));

            return scene;
        }
    }

    [Fact]
    public void Bind_WhenItAsksForSomethingHalfway_DoesNotSpoilThePicture()
    {
        // with the dot at (0, 0) the word beside it is at 2. That is only so while the function runs
        var dot = _scene.Dot((0, 0), radius: 1);
        var word = _scene.Rectangle((0, 0), 2, 1).NextTo(dot, Side.Right, gap: 0);
        dot.Bind(d =>
        {
            d.Center = (0, 0);
            d.Center = (_x + word.Center.X, 0);
        });
        _scene.Add(dot, word);

        var pieces = _scene.PictureAt(0).Pieces;

        Near.Equal((3, 0), ((Disc)pieces[0]).Center);
        Near.Equal((5, 0), Box.Around(((Area)pieces[1]).Corners).Center);
    }

    [Fact]
    public void Bind_ForALive_PutsItThereWhateverItDraws()
    {
        var live = _scene.Live(() => _scene.Rectangle((3 * _x, 5), _x, 1));
        live.Bind(l => l.Center = (0, _x));
        _scene.Add(live);
        _scene.Play(_x.To(2).With(Easing.Linear));

        Near.Equal(new Box(-1, 1.5, 1, 2.5), live.Bounds);
        Near.Equal(new Box(-0.75, 1, 0.75, 2), _scene.At(0.5, () => live.Bounds));
    }

    [Fact]
    public void Bind_ForWordsThatAreHeldAtASide_GoesByTheirMiddleOrLeavesTheSideThere()
    {
        Assert.All<Action<Text>>(
        [
            t => { t.Center = (_x, 0); t.Size = _x; t.Angle = _x; },
            t => { t.Angle = _x; t.Size = _x; t.Center = (_x, 0); },
        ],
        set =>
        {
            _x.Value = 1;
            var words = _scene.Text((5, 5), "fox", anchor: Side.Left).Bind(set);
            _x.Value = 3;
            Near.Equal((3, 0), words.Center);
            Near.Equal((3, 0), words.Bounds.Center);
        });

        // only the size, so the left side stays, and the words can still move
        var word = _scene.Text((5, 5), "fox", anchor: Side.Left).Bind(t => t.Size = _x);
        _scene.Add(word);
        _scene.Play(word.MoveBy((1, 1)), _x.To(1));
        Assert.Equal(6, word.Bounds.Left, 1e-12);

        // turned about that side
        var other = _scene.Text((6, 6), "fox", anchor: Side.Left).Bind(t => t.Angle = _x);
        _x.Value = Math.PI;
        Assert.Equal(6, other.Bounds.Right, 1e-12);
    }

    [Fact]
    public void Bind_ForTheAngleAndScaleOfWordsThatGetLonger_TurnsThemAboutTheSideTheyAreHeldAt()
    {
        var length = _scene.Number(1);
        var plane = _scene.Plane((-9, 9), (-9, 9));
        var word = plane.Text((0, 0), () => new string('0', (int)length.Value), anchor: Side.Left);
        word.Bind(t => (t.Angle, t.Scale) = (_x, 1 + _x));
        _scene.Add(plane, word);
        _scene.Play(length.To(4), plane.Apply(Matrix<double>.From([[1, 0.5], [0, 1]])));
        _scene.Play(word.MoveTo((1, 1)));
        Near.Equal((1.5, 1), word.Bounds.Center);

        // x is 1, so they are twice as large and turned by that. The side is half of their width from the middle
        var arm = new Point(_scene.Text((0, 0), "0000").Bounds.Width / 2, 0);
        var side = (1.5, 1) - 2 * arm.Rotated(1);
        _scene.Play(_x.To(1.5));
        Near.Equal(side + 2.5 * arm.Rotated(1.5), word.Bounds.Center);

        // it does not jump when that ends, or when it goes on by hand
        word.Unbind();
        Near.Equal(side + 2.5 * arm.Rotated(1.5), word.Bounds.Center);
        _scene.Play(word.Rotate(1), word.ScaleBy(2));
        Near.Equal(side + 5 * arm.Rotated(2.5), word.Bounds.Center);
    }

    [Fact]
    public void Bind_ForWordsWhoseAngleAndScaleGoBySeparateFunctions_LeavesTheSideWhereItIs()
    {
        var word = _scene.Text((0, 0), "fox", anchor: Side.Left);
        var middle = word.Center;

        word.Bind(t => t.Angle = _x).Bind(t => t.Scale = 1 + _x);
        _x.Value = 2;
        Near.Equal(3 * middle.Rotated(2), word.Center);

        word.Unbind();
        Near.Equal(3 * middle.Rotated(2), word.Center);
        Near.Equal(word.Center, word.Bounds.Center);
    }

    [Fact]
    public void Bind_ForSomethingKeptBesideAnother_LeavesItThere()
    {
        var word = _scene.Text((0, 0), "a").NextTo(_dot, Side.Right).Bind(t => t.Opacity = _x / 4);
        _scene.Add(_dot, word);

        Assert.Contains("is kept beside the Dot", Assert.Throws<InvalidOperationException>(
            () => word.Bind(t => t.Center = (_x, 0))).Message);
        Assert.Contains("Text.Center goes by the function", Assert.Throws<InvalidOperationException>(
            () => _scene.Text((0, 0), "a").Bind(t => t.Center = (0, _x)).NextTo(_dot, Side.Right)).Message);
        Assert.Equal(0.25, word.Opacity);
    }

    [Fact]
    public void Bind_ToAnEarlierTime_IsAnEcho()
    {
        var echo = _scene.Dot((0, 0)).Bind(
            d => d.Center = _scene.At(Math.Max(0, _scene.Time - 1), () => _dot.Center));
        _scene.Add(_dot, echo);
        _scene.Play(_x.To(3).Over(2).With(Easing.Linear));
        _scene.Wait(2);

        Assert.All([0, 0.5, 1, 1.5, 3, 4], time => Assert.Equal(
            _scene.At(Math.Max(0, time - 1), () => _dot.Center), _scene.At(time, () => echo.Center)));
    }

    [Fact]
    public void Change_WhenItGoesByWhatIsBoundLater_NoticesWhatChangesThatBeforeIt()
    {
        var other = _scene.Dot((0, 0));
        _scene.Add(_dot, other);
        _scene.Start(other.Change(d => d.Center = _dot.Center).After(2));

        // x and the binding itself would both make it go somewhere else
        Assert.Contains("Number.Value cannot change",
            Assert.Throws<InvalidOperationException>(() => _scene.Start(_x.To(3))).Message);
        _scene.Wait();
        Assert.Contains("Dot.Center cannot change at 1 s",
            Assert.Throws<InvalidOperationException>(_dot.Unbind).Message);
    }

    [Fact]
    public void ZoomTo_ForSomethingThatIsBound_GoesToWhereItWillBe()
    {
        _scene.Add(_dot);

        _scene.Play(_scene.Camera.ZoomTo(_dot), _x.To(2));

        Near.Equal((2, 4), _scene.Camera.Center);
    }

    [Fact]
    public void Bind_BeforeItComesInAndAfterItHasGone_IsOnlyAskedForWhatIsSeen()
    {
        // it could not be drawn before 1
        var circle = _scene.Circle((0, 0), 1);
        _x.Value = 1;
        circle.Bind(c => c.Radius = _x - 1);
        _x.Value = 0;
        _scene.Play(_x.To(2));
        _scene.Play(circle.Draw());
        _scene.Play(circle.FadeOut());
        _scene.Play(_x.To(0));
        _scene.PictureAt(4);

        Assert.Equal(1, _scene.At(2, () => circle.Radius));
        Assert.Throws<InvalidOperationException>(() => circle.Radius);
    }

    private Disc DiscAt(double time) => _scene.PictureAt(time).Pieces.OfType<Disc>().First();
}
