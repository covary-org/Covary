using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Staging;

public class TurnIntoTests
{
    private readonly Scene _scene = new();
    private readonly Rectangle _square;
    private readonly Circle _circle;

    public TurnIntoTests()
    {
        _square = _scene.Rectangle((-3, 0), 2, 2, Blue);
        _circle = _scene.Circle((3, 2), 1, Red);
    }

    [Fact]
    public void TurnInto_WhenPlayed_LeavesTheSecondInPlaceOfTheFirst()
    {
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_circle));

        Assert.Equal([_circle], _scene.Shown);
        Assert.Equal([_square], _scene.At(0, () => _scene.Shown).Except([_circle]));
        Assert.Equal(4, AreaAt(0).Corners.Count);
        Near.Equal((0, 1), Box.Around(AreaAt(0.5).Corners).Center);
        Assert.Equal(256, AreaAt(1).Corners.Count);

        _scene.Play(_circle.MoveBy((1, 0)));
        Near.Equal((4, 2), _circle.Center);
    }

    [Fact]
    public void TurnInto_WhenBothMove_GoesFromWhereTheOneIsToWhereTheOtherIs()
    {
        _scene.Add(_square);
        _scene.Play(
            _square.TurnInto(_circle).With(Easing.Linear),
            _square.MoveBy((0, 4)).With(Easing.Linear),
            _circle.MoveBy((0, -4)).With(Easing.Linear));

        // a quarter of the way the square is at (-3, 1) and the circle at (3, 1)
        Near.Equal((-1.5, 1), Box.Around(AreaAt(0.25).Corners).Center);
    }

    [Fact]
    public void TurnInto_WhenTheFirstTurnsMeanwhile_NeverJumps()
    {
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_circle).Over(4), _square.Rotate(7).Over(4));

        var before = AreaAt(0.01).Corners;
        for (var k = 2; k < 400; k++)
        {
            var now = AreaAt(k / 100.0).Corners;
            Assert.Equal(before.Count, now.Count);
            Assert.All(before.Zip(now), it => Assert.InRange((it.Second - it.First).Length, 0, 0.1));
            Assert.InRange(Box.Around(now).Width, 1.9, 2.9); // and does not go through a point
            before = now;
        }
    }

    [Fact]
    public void PictureAt_WhileTheScriptGoesOn_ChangesNothing()
    {
        var pictures = new[] { true, false }.Select(looks =>
        {
            var (scene, square, _) = Fresh();
            var bar = scene.Rectangle((3, 0), 4, 1);
            scene.Start(square.TurnInto(bar).Over(2));
            if (looks) scene.PictureAt(1);
            scene.Play(bar.Rotate(1.4).Over(2));

            return ((Area)scene.PictureAt(1).Pieces[0]).Corners;
        }).ToArray();

        Near.Equal(pictures[0], pictures[1]);
    }

    [Fact]
    public void TurnInto_WhenOneIsPinnedAndTheCameraMoves_EndsWhereOneSeesIt()
    {
        _circle.Pinned = true;
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_circle), _scene.Camera.ZoomTo((-3, 0), 4));

        Near.Equal(new Box(2, 1, 4, 3), Box.Around(AreaAt(1).Corners));
        var nearly = Box.Around(AreaAt(0.9999).Corners);
        Assert.Equal((2, 1), (Math.Round(nearly.Left, 3), Math.Round(nearly.Bottom, 3)));
    }

    [Fact]
    public void TurnInto_InAChain_GoesOnFromOneToTheNext()
    {
        var last = _scene.Text((0, 0), "end");
        _scene.Add(_square);
        _scene.Play(Animation.InTurn(_square.TurnInto(_circle), _circle.TurnInto(last), last.TurnInto(_square)));

        Assert.Equal([_square], _scene.Shown);
        Assert.Equal([_circle, last], _scene.At(1.5, () => _scene.Shown));
        _scene.Play(Animation.InTurn(_square.TurnInto(_circle).Over(0), _circle.TurnInto(last).Over(0)));
        Assert.Equal([last], _scene.Shown);
        Assert.IsType<Silhouette>(Assert.Single(_scene.PictureAt(3).Pieces));
    }

    [Fact]
    public void TurnInto_OfACopy_KeepsTheFirst()
    {
        _scene.Add(_square);
        _scene.Play(_square.Copy().TurnInto(_circle));

        Assert.Equal([_square, _circle], _scene.Shown);
    }

    [Fact]
    public void TurnInto_ForGroups_GoesMemberByMemberAndSharesThemOut()
    {
        var row = _scene.Group(Enumerable.Range(0, 5).Select(k => _scene.Rectangle((k, 0), 0.5, 0.5, Blue)));
        var bars = _scene.Group(Enumerable.Range(0, 3).Select(k => _scene.Rectangle((k, 3), 0.5, 2, Red)));
        _scene.Add(row);
        _scene.Play(row.TurnInto(bars));

        double[] halfway = [.. _scene.PictureAt(0.5).Pieces.Select(piece => Box.Around(piece.Extent).Center.X)];

        // squares 0 and 1 go to bar 0, 2 and 3 to bar 1, and 4 to bar 2
        Assert.Equal([0, 0.5, 1.5, 2, 3], halfway.Select(x => Math.Round(x, 9)));
        Assert.Equal([bars], _scene.Shown);
        Assert.Equal(3, _scene.PictureAt(1).Pieces.Count);
    }

    [Fact]
    public void TurnInto_ForGroupsInGroups_KeepsTogetherWhatBelongsTogether()
    {
        // two cards of a shape and a word, into three of them. By leaves alone a word would become a shape
        var cards = _scene.Group(Card(0), Card(1));
        var more = _scene.Group(Card(0), Card(1), Card(2));
        _scene.Add(cards);
        _scene.Play(cards.TurnInto(more));

        // the last two come from the second, and the words have travelled with each
        var pieces = _scene.PictureAt(0.5).Pieces;
        Assert.Equal(3, pieces.OfType<Area>().Count());
        Assert.All(pieces.OfType<Silhouette>().Where(it => it.Parts.Count > 0), it => Assert.Equal(1, it.Opacity));

        Group Card(double x) => _scene.Group(_scene.Rectangle((x, 0), 1, 1), _scene.Text((x, 0), "card"));
    }

    [Fact]
    public void TurnInto_ForCards_KeepsTheirWordsOnThem()
    {
        string[] words = ["token", "place", "query", "key", "value"];
        Group[] cards = [.. words.Select((word, k) => Card(word, 3 * k - 6, k < 2 ? 3 : -3))];
        var (few, many) = (_scene.Group(cards[..2]), _scene.Group(cards[2..]));
        _scene.Add(few);
        _scene.Play(few.TurnInto(many));

        for (var time = 0.001; time < 1; time += 0.0999)
        {
            var pieces = _scene.PictureAt(time).Pieces;
            foreach (var (k, word) in pieces.Index().Where(it => it.Item is Silhouette { Parts.Count: > 0 }))
            {
                // on top of some card, and under none
                var middle = Box.Around(word.Extent).Center;
                Assert.Contains(pieces.Take(k), it => it is Area && Holds(it, middle));
                Assert.DoesNotContain(pieces.Skip(k), it => it is Area && Holds(it, middle));
            }
        }

        Group Card(string word, double x, double y) =>
            _scene.Group(_scene.Rectangle((x, y), 2, 1, Blue), _scene.Text((x, y), word));

        static bool Holds(Piece piece, Point point) => Box.Around(piece.Extent) is var box
            && point.X > box.Left && point.X < box.Right && point.Y > box.Bottom && point.Y < box.Top;
    }

    [Fact]
    public void TurnInto_WhenAMemberGoesInItsOwnWay_LetsItDoThat()
    {
        var row = _scene.Group(_square, _scene.Dot((0, 3)));
        _scene.Add(row);
        _scene.Start(row.Members[1].FadeOut().With(Easing.Linear));
        _scene.Play(row.TurnInto(_circle));

        // the dot stays where it is, and the circle comes only out of the square
        var pieces = _scene.PictureAt(0.5).Pieces;
        Assert.Equal(((0, 3), 0.5), (((Disc)pieces[1]).Center, pieces[1].Opacity));
        Near.Equal((0, 1), Box.Around(((Area)pieces[0]).Corners).Center);
        Assert.Equal(2, pieces.Count);
    }

    [Fact]
    public void TurnInto_WhenTheSecondChangesMeanwhile_KnowsWhichEndGoesWhere()
    {
        // from left to right, into a line from right to left that gets its ends the other way round
        var (first, second) = (_scene.Curve([(-1, 0), (1, 0)]), _scene.Curve([(1, 0), (-1, 0)]));
        _scene.Add(first);
        _scene.Play(
            first.TurnInto(second).With(Easing.Linear), second.ChangeTo([(-1, 0), (1, 0)]).With(Easing.Linear));

        // nobody can see that, but if each end went to the one with its number, it would be a point halfway
        for (var time = 0.0; time <= 1; time += 0.05)
        {
            var line = (Line)_scene.PictureAt(time).Pieces[0];
            Assert.Equal(2, Math.Abs(line.Points[1].X - line.Points[0].X), 1e-9);
        }
    }

    [Fact]
    public void TurnInto_WhenSomeMembersAreGone_IsForThoseThatAreThere()
    {
        var row = _scene.Group(Enumerable.Range(0, 4).Select(k => _scene.Dot((k, 0))));
        var pair = _scene.Group(_scene.Dot((0, 2)), _scene.Dot((1, 2)));
        _scene.Add(row);
        _scene.Remove(row.Members[0], row.Members[2]);
        _scene.Play(row.TurnInto(pair));

        // 1 goes to 0, and 3 to 1
        Assert.Equal([0.5, 2], _scene.PictureAt(0.5).Pieces.Select(it => Math.Round(((Disc)it).Center.X, 9)));
    }

    [Fact]
    public void TurnInto_FromBetweenOthers_StaysBetweenThem()
    {
        var (below, above) = (_scene.Dot((0, 0)), _scene.Text((0, 0), "words"));
        _scene.Add(below, _square, above);
        _scene.Play(_square.TurnInto(_circle));
        _scene.Play(_circle.TurnInto(_scene.Group(_scene.Dot((1, 0)), _scene.Dot((2, 0)))));

        foreach (var time in new[] { 0, 0.5, 1, 1.5, 2 })
        {
            var pieces = _scene.PictureAt(time).Pieces;
            Assert.Equal((0, 0), ((Disc)pieces[0]).Center);
            Assert.Equal("words", ((Silhouette)pieces[^1]).Words);
        }
    }

    [Fact]
    public void TurnInto_OfWhatCameOutOfAGroup_StaysWhereThatWasAmongTheRest()
    {
        // from the back to the front: a box, a spot on it, and a word on that
        var (box, spot) = (_scene.Rectangle((0, 0), 4, 4, Blue), _scene.Circle((0, 0), 1, Red));
        var word = _scene.Text((0, 0), "word");
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_scene.Group(box, spot, word)));
        Assert.Equal([box, spot, word], _scene.Everyone());

        // each turns into something else, again and again, and the one at the back into two
        Drawable[] all = [box, spot, word];
        for (var round = 0; round < 3; round++)
        {
            foreach (var k in new[] { 2, 0, 1 })
            {
                var next = _scene.Rectangle((k, round), 1, 1);
                _scene.Play(all[k].TurnInto(next));
                all[k] = next;
                Assert.Equal(all, _scene.Everyone());
            }
        }

        var pair = _scene.Group(_scene.Dot((0, 0)), _scene.Dot((1, 0)));
        _scene.Play(all[0].TurnInto(pair));
        _scene.Add(_square);
        Assert.Equal([.. pair.Members, all[1], all[2], _square], _scene.Everyone());
    }

    [Fact]
    public void TurnInto_WhenTheSecondIsOnAnotherLayer_GoesThereHalfway()
    {
        _circle.Layer = -1;
        var other = _scene.Dot((0, 0));
        _scene.Add(other, _square);
        _scene.Play(_square.TurnInto(_circle));

        Assert.IsType<Area>(_scene.PictureAt(0.01).Pieces[1]);
        Assert.IsType<Area>(_scene.PictureAt(0.49).Pieces[1]);
        Assert.IsType<Area>(_scene.PictureAt(0.51).Pieces[0]);
    }

    [Fact]
    public void TurnInto_WhenBothHaveAsManyLabels_TurnsThoseIntoEachOther()
    {
        var (old, next) = (_square.Label("0.4", Side.Inside), _circle.Label("0.4", Side.Inside, size: 1));
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_circle));

        // it stays in the middle of the shape
        foreach (var time in new[] { 0, 0.2, 0.5, 0.8, 1 })
        {
            var word = _scene.PictureAt(time).Pieces.OfType<Silhouette>().Single(it => it.Parts.Count > 0);
            Assert.Equal((3, 1), (word.Parts.Count, word.Opacity));
            Near.Equal(Box.Around(AreaAt(time).Corners).Center, word.Place.Center);
        }

        Assert.False(old.Presence.Now.IsThere);
        Assert.True(next.Presence.Now.IsInFull);
        Assert.Equal([_circle], _scene.Shown);
    }

    [Fact]
    public void TurnInto_WhenOnlyOneHasLabels_FadesThemSoon()
    {
        _square.Label("square");
        _square.Label("inside", Side.Inside);
        var last = _scene.Dot((0, 0));
        last.Label("dot");
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_circle).With(Easing.Linear));
        _scene.Play(_circle.TurnInto(last).With(Easing.Linear));

        Assert.Equal([("square", 0.5), ("inside", 0.5)], WordsAt(0.05));
        Assert.Empty(WordsAt(0.11));
        Assert.Empty(WordsAt(1.89));
        Assert.Equal([("dot", 0.5)], WordsAt(1.95));

        IEnumerable<(string?, double)> WordsAt(double time) => _scene.PictureAt(time).Pieces
            .OfType<Silhouette>().Select(it => (it.Words, Math.Round(it.Opacity, 9)));
    }

    [Fact]
    public void TurnInto_WhenTheSecondGetsALabelOrLosesWordsLater_LooksNoDifferentBefore()
    {
        var (circle, text) = (_scene.Circle((3, 0), 1), _scene.Text((-3, 0), "two words"));
        var (first, second) = (_scene.Circle((3, 2), 1), _scene.Circle((-3, 2), 1));
        _scene.Add(first, second);
        _scene.Play(first.TurnInto(circle), second.TurnInto(text));
        var before = _scene.PictureAt(0.95).ToSvg();

        circle.Label("new");
        _scene.Play(text["two"].FadeOut());

        Assert.Equal(before, _scene.PictureAt(0.95).ToSvg());
    }

    [Fact]
    public void TurnInto_IntoSomethingOnAPlaneThatIsThere_IsInFrontOfThat()
    {
        var (plane, last) = (_scene.Plane((-1, 1), (-1, 1)), _scene.Dot((5, 5)));
        _scene.Add(_square, plane, last);
        var dot = plane.Dot((0, 0));
        _scene.Play(_square.TurnInto(dot));

        Assert.Equal([plane, dot, last], _scene.Everyone());
    }

    [Fact]
    public void TurnInto_WhenALabelIsInFrontOfSomethingThatCoversItsOwner_PutsTheNewLabelThereToo()
    {
        var cover = _scene.Dot((0, 0), radius: 3);
        _scene.Add(_square, cover);
        _square.Label("old");
        var label = _circle.Label("new");
        _scene.Play(_square.TurnInto(_circle));

        Assert.Equal([_circle, cover, label], _scene.Everyone());
    }

    [Fact]
    public void TurnInto_ForANumberThatCounts_LetsNoDigitJump()
    {
        var x = _scene.Number(0);
        var counter = _scene.Text((-4, 0), () => $"{x:F0}");
        _scene.Add(counter);
        _scene.Play(counter.TurnInto(_scene.Text((4, 0), "42")).With(Easing.Linear), x.To(42).With(Easing.Linear));

        // all go in one line, also where the counter happens to have a 4 or a 2, as at 0.1 and 0.5
        for (var time = 0.02; time < 1; time += 0.02)
        {
            foreach (var word in _scene.PictureAt(time).Pieces.OfType<Silhouette>())
            {
                Assert.Equal(-4 + 8 * time, word.Place.Center.X, 1e-6);
                Assert.InRange(word.Opacity, 0, 0.99);
            }
        }
    }

    [Fact]
    public void TurnInto_ForAPlane_FadesWhatIsOnIt()
    {
        var plane = _scene.Plane((-1, 1), (-1, 1));
        var dot = plane.Dot((1, 0));
        _scene.Add(plane, dot);
        _scene.Play(plane.TurnInto(_circle), plane.Apply(Matrix<double>.From([[1, 1], [0, 1]])));

        Assert.Equal(0.5, Assert.Single(_scene.PictureAt(0.5).Pieces.OfType<Disc>()).Opacity);
        Assert.Equal([_circle], _scene.Shown);
    }

    [Fact]
    public void TurnInto_WhenThereIsNothingOnOneSide_FadesTheOther()
    {
        var empty = _scene.Group();
        _scene.Add(empty);
        _scene.Play(Animation.InTurn(empty.TurnInto(_square), _square.TurnInto(_scene.Group())));

        Assert.Equal([0.5, 0.5], new[] { 0.5, 1.5 }.Select(time => AreaAt(time).Opacity));
        Assert.Empty(_scene.PictureAt(2).Pieces);
    }

    [Fact]
    public void TurnInto_WhenALiveGivesAnotherKind_FadesFromThenOn()
    {
        var x = _scene.Number(0);
        var live = _scene.Live(() => x < 0.5 ? _scene.Dot((0, 0)) : _scene.Rectangle((0, 0), 1 + x, 1));
        _scene.Add(live);
        _scene.Play(live.TurnInto(_circle), x.To(1));

        Assert.Equal([1, 1, 2, 1], new[] { 0.1, 0.49, 0.51, 0.9 }.Select(time => _scene.PictureAt(time).Pieces.Count));
        Assert.Equal([_circle], _scene.Shown);
    }

    [Fact]
    public void TurnInto_WhenItCannot_SaysWhy()
    {
        var group = _scene.Group(_square, _scene.Dot((0, 0)));
        var plane = _scene.Plane((-1, 1), (-1, 1));
        Refuses<ArgumentException>("cannot turn into itself", () => _circle.TurnInto(_circle));
        Refuses<ArgumentException>("one is in the other", () => _square.TurnInto(group));
        Refuses<ArgumentException>("one is in the other", () => group.TurnInto(_square));
        Refuses<ArgumentException>("one is in the other", () => plane.TurnInto(plane.Dot((0, 0))));
        var beside = _scene.Dot((0, 0)).NextTo(_square, Side.Right);
        Refuses<ArgumentException>("follows what is to turn into it", () => _square.TurnInto(beside));
        Refuses<ArgumentException>("follows what is to turn into it", () => group.TurnInto(_scene.Group(beside)));
        Refuses<ArgumentException>("another scene", () => _circle.TurnInto(new Scene().Dot((0, 0))));
        Assert.Throws<ArgumentNullException>(() => _circle.TurnInto(null!));

        Drawable? gone = null;
        _scene.Live(() => gone = _scene.Dot((0, 0)));
        _scene.Add(plane);
        Refuses<InvalidOperationException>("in a function that draws", () => _scene.Play(plane.TurnInto(gone!)));
        var dot = _scene.Dot((0, 0));
        Refuses<InvalidOperationException>("not on the scene at 0 s", () => _scene.Play(_circle.TurnInto(dot)));
        _scene.Add(_square, _circle);
        Refuses<InvalidOperationException>("on the scene already", () => _scene.Play(_square.TurnInto(_circle)));

        // the plane has been told to take along what was on it by then
        var (scene, square, _) = Fresh();
        var going = scene.Plane((-1, 1), (-1, 1));
        scene.Add(going);
        scene.Start(going.FadeOut().Over(2));
        Refuses<InvalidOperationException>("Write that first", () => scene.Play(square.TurnInto(going.Dot((0, 0)))));
    }

    [Fact]
    public void TurnInto_WithSomethingElseThatTakesItAway_IsRefused()
    {
        foreach (var isFirst in new[] { true, false })
        {
            var (scene, square, circle) = Fresh();
            var (turn, fade) = (square.TurnInto(circle), square.FadeOut());

            Refuses<InvalidOperationException>(
                "The Rectangle at (-3, 0) already comes or goes from 0 s to 1 s, so it cannot also do so",
                () => scene.Play(isFirst ? [turn, fade] : [fade, turn]));
        }

        var (other, a, b) = Fresh();
        Assert.Throws<InvalidOperationException>(() => other.Play(a.TurnInto(b).With(Easing.ThereAndBack)));
    }

    [Fact]
    public void Play_OfTheFirstAfterwards_NamesTheSecond()
    {
        var group = _scene.Group(_square, _scene.Dot((-3, 0)));
        _scene.Add(group);
        _scene.Play(group.TurnInto(_circle).Over(3));

        const string Successor = "turned into the Circle at (3, 2) at 3 s, so use that one";
        Refuses<InvalidOperationException>(Successor, () => _scene.Play(group.MoveBy((1, 0))));
        Refuses<InvalidOperationException>(Successor, () => _scene.Play(_square.FadeOut()));
        Refuses<InvalidOperationException>(Successor, () => _scene.Arrow(_square, _circle));
        Refuses<InvalidOperationException>(Successor, () => _square.Label("a"));
        Refuses<InvalidOperationException>(Successor, () => _scene.Camera.ZoomTo(group));

        // it can come back, and is then like anything else
        _scene.Play(_square.FadeIn());
        _scene.Add(_scene.Arrow(_square, _circle));
        _scene.Play(_square.FadeOut());
        Refuses<InvalidOperationException>("It has gone by then", () => _scene.Play(_square.FadeOut()));
    }

    [Fact]
    public void Play_OfAMemberThatWentBefore_DoesNotNameWhatItsGroupIsStillTurningInto()
    {
        var group = _scene.Group(_square, _scene.Dot((-3, 0)));
        _scene.Add(group);
        _scene.Remove(_square);
        _scene.Start(group.TurnInto(_circle).Over(3));
        _scene.Wait();

        Refuses<InvalidOperationException>("It has gone by then", () => _scene.Play(_square.FadeOut()));
    }

    [Fact]
    public void PictureAt_WhenSomethingWasSetOnWhatHadTurnedIntoAnotherThing_NamesThat()
    {
        const string Reason = "the Rectangle at (-3, 0) had turned into the Circle at (3, 2) at 1 s, so use that one";
        Action<Scene, Rectangle>[] sets =
        [
            (_, square) => square.Fill = Green,
            (_, square) => square.Opacity = 0.5,
            (scene, square) => { square.Bind(s => s.Width = 1 + scene.Time); },
        ];
        foreach (var (set, name) in sets.Zip(["Fill", "Opacity", "Width"]))
        {
            var (scene, square, circle) = Fresh();
            scene.Play(square.TurnInto(circle));
            set(scene, square);
            scene.Wait();

            Refuses<InvalidOperationException>($"Rectangle.{name} was set at 1 s, but {Reason}", () =>
                scene.PictureAt(0));
        }

        // also through a group that has turned into something
        var group = _scene.Group(_square, _scene.Dot((-3, 0)));
        _scene.Add(group);
        _scene.Play(group.TurnInto(_circle));
        _square.Fill = Green;
        Refuses<InvalidOperationException>("Rectangle.Fill was set at 1 s", () => _scene.PictureAt(1));
    }

    [Fact]
    public void PictureAt_WhenWhatWasSetIsSeenAfterAll_HasIt()
    {
        // while it is still turning, before it comes back, for a time when it does, and for a copy
        Action<Scene, Rectangle, Circle>[] scripts =
        [
            (scene, square, circle) =>
            {
                scene.Start(square.TurnInto(circle));
                scene.Wait(0.5);
                square.Fill = Green;
                scene.Wait();
                scene.Add(square);
            },
            (scene, square, circle) =>
            {
                scene.Play(square.TurnInto(circle));
                square.Fill = Green;
                scene.Play(circle.TurnInto(square));
            },
            (scene, square, circle) =>
            {
                scene.Play(square.TurnInto(circle));
                scene.Start(square.FadeIn().After(1));
                square.Fill = Green;
                scene.Wait(2);
            },
            (scene, square, circle) =>
            {
                scene.Play(square.TurnInto(circle));
                square.Fill = Green;
                scene.Add(square.Copy());
            },
        ];
        foreach (var script in scripts)
        {
            var (scene, square, circle) = Fresh();
            script(scene, square, circle);

            Assert.Contains(scene.PictureAt(scene.Time).Pieces.OfType<Area>(), area => Green.Equals(area.Fill));
        }

        // nobody has said that something else is in its place
        _scene.Add(_square);
        _scene.Play(_square.FadeOut());
        _square.Fill = Green;
        Assert.Empty(_scene.PictureAt(1).Pieces);
    }

    [Fact]
    public void Play_WhenSomethingStaysThatFollowsTheFirst_IsRefused()
    {
        const string Reason = "follows the Rectangle at (-3, 0), which turned into the Circle at (3, 2) at 1 s";

        // something that is there, something beside it that nobody sees, and something that comes later
        var (scene, square, circle) = Fresh();
        scene.Add(scene.Arrow(square, scene.Dot((0, 3))));
        Refuses<InvalidOperationException>(Reason, () => scene.Play(square.TurnInto(circle)));

        (scene, square, circle) = Fresh();
        scene.Add(scene.Rectangle(scene.Text((0, 0), "a").NextTo(square, Side.Left)));
        Refuses<InvalidOperationException>(Reason, () => scene.Play(square.TurnInto(circle)));

        (scene, square, circle) = Fresh();
        var arrow = scene.Arrow(square, scene.Dot((0, 3)));
        scene.Play(square.TurnInto(circle));
        Refuses<InvalidOperationException>(Reason, () => scene.Add(arrow));

        (scene, square, circle) = Fresh();
        scene.Start(square.TurnInto(circle));
        scene.Add(scene.Arrow(square, scene.Dot((0, 3))));
        Refuses<InvalidOperationException>(Reason, () => scene.Wait());

        (scene, square, circle) = Fresh();
        scene.Add(scene.Live(() => scene.Arrow(square, circle)));
        Refuses<InvalidOperationException>("so use that one", () =>
        {
            scene.Play(square.TurnInto(circle));
            scene.Wait();
        });
    }

    [Fact]
    public void Wait_WhenAFunctionGoesByThePlaceOfTheFirst_IsRefused()
    {
        Func<Scene, (Drawable, Func<Point>)>[] readings =
        [
            scene => scene.Rectangle((0, 0), 1, 1) is var it ? (it, () => it.Center) : default,
            scene => scene.Rectangle((0, 0), 1, 1) is var it ? (it, () => it.Bounds.Center) : default,
            scene => scene.Plane((-1, 1), (-1, 1)) is var it ? (it, () => it.ToScene((1, 1))) : default,
            scene => scene.Curve(t => (t, 0), 0, 1) is var it ? (it, () => it.At(1)) : default,
            scene => scene.Segment((0, 0), (1, 0)) is var it ? (it, () => it.To) : default,
        ];
        Func<Scene, Func<Point>, Drawable?>[] functions =
        [
            (scene, place) => scene.Dot((0, 0)).Bind(d => d.Center = place()),
            (scene, place) => scene.Live(() => scene.Dot(place())),
            (scene, place) => { scene.Camera.Bind(c => c.Center = place()); return null; },
        ];

        foreach (var reading in readings)
        {
            foreach (var function in functions)
            {
                var scene = new Scene();
                var (first, place) = reading(scene);
                scene.Add(first);
                if (function(scene, place) is { } name) scene.Add(name);
                scene.Play(first.TurnInto(scene.Circle((3, 2), 1))); // until then it goes along

                Refuses<InvalidOperationException>(
                    "turned into the Circle at (3, 2) at 1 s, so use that one", () => scene.Wait());
            }
        }

        _circle.Bind(c => c.Center = _square.Center);
        _scene.Add(_square);
        _scene.Play(_square.TurnInto(_circle));
        Refuses<InvalidOperationException>("goes by its function until Unbind", () => _scene.Wait());
    }

    [Fact]
    public void Wait_WhenAFunctionGoesByAnythingElseOfTheFirst_IsFine()
    {
        // it looks a second back, or stops in time, or the first is back
        var echo = _scene.Dot((0, 0)).Bind(
            d => d.Center = _scene.At(Math.Max(0, _scene.Time - 1), () => _square.Center));
        var name = _scene.Dot((0, 0)).Bind(d => d.Center = _square.Center + (0, 1));
        _scene.Add(_square, echo, name);
        _scene.Play(_square.TurnInto(_circle), _square.MoveBy((1, 0)));
        name.Unbind();
        _scene.Wait();
        Near.Equal((-2, 1), name.Center);
        Near.Equal((-2, 0), echo.Center);
        echo.Unbind();

        _scene.Play(_circle.TurnInto(_square));
        name.Bind(d => d.Center = _square.Center);
        _scene.Play(_square.MoveBy((1, 0)));
        Near.Equal((-1, 0), name.Center);
        Near.Equal((-2, 0), _scene.At(3, () => name.Center));
    }

    [Fact]
    public void Play_WhenWhatFollowsTheFirstGoesInTime_Works()
    {
        var target = _scene.Dot((0, 3));
        var (old, next) = (_scene.Arrow(target, _square), _scene.Arrow(target, _circle));
        _scene.Add(_square, target, old);
        _scene.Play(_square.TurnInto(_circle), old.TurnInto(next));
        Assert.Equal([_circle, target, next], _scene.Shown);

        // the tails of both are at the dot, so it stays there on the way
        for (var time = 0.1; time < 1; time += 0.1)
        {
            var arrow = _scene.PictureAt(time).Pieces.OfType<Line>().Single();
            Assert.InRange((arrow.Points[0] - target.Center).Length, 0, 0.2);
        }

        // here the first has not come in yet when it is followed
        var late = _scene.Dot((1, 1));
        _scene.Start(Animation.InTurn(late.FadeIn(), late.TurnInto(_square)).After(1));
        var early = _scene.Segment(late, target);
        _scene.Add(early);
        _scene.Play(early.FadeOut());

        var (scene, square, circle) = Fresh();
        var other = scene.Segment(square, scene.Dot((0, 3)));
        scene.Add(other);
        scene.Start(square.TurnInto(circle).Over(2));
        scene.Play(other.FadeOut());
        scene.Wait();
        Assert.Equal([circle], scene.Shown);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TurnInto_FromAnyKindToAnyOther_LooksLikeTheFirstAtTheStartAndTheSecondAtTheEnd(string from)
    {
        foreach (var to in Kinds.Keys)
        {
            var scene = new Scene();
            var (first, second) = (Kinds[from](scene, (-1, 0.5)), Kinds[to](scene, (1, -0.5)));
            scene.Add(first);
            scene.Play(first.TurnInto(second));
            scene.Wait();

            Eye.AssertLooksAlike(scene.PictureAt(0), scene.PictureAt(0.001), $"{from} into {to} at the start");
            Eye.AssertLooksAlike(scene.PictureAt(1), scene.PictureAt(0.999), $"{from} into {to} at the end");
        }
    }

    public static TheoryData<string> Names => [.. Kinds.Keys];

    // one of everything that can be drawn, with wide lines so that they are seen
    private static Dictionary<string, Func<Scene, Point, Drawable>> Kinds { get; } = new()
    {
        ["dot"] = (scene, at) => scene.Dot(at, Red, radius: 0.8),
        ["segment"] = (scene, at) => scene.Segment(at - (2, 1), at + (2, 1), Blue, 30),
        ["dashes"] = (scene, at) => scene.Segment(at - (2, 1), at + (2, 1), Blue, 30, dashed: true),
        ["arrow"] = (scene, at) => scene.Arrow(at - (2, -1), at + (2, -1), Green, 30),
        ["glass circle"] = (scene, at) =>
            scene.Circle(at, 1.5, Blue.WithOpacity(0.3), Red.WithOpacity(0.6), 30),
        ["turned square"] = (scene, at) =>
        {
            var square = scene.Rectangle(at, 2, 2, Blue, Red, 30);
            (square.Angle, square.Opacity) = (2, 0.5);

            return square;
        },
        ["clockwise"] = (scene, at) => scene.Polygon([at, at + (0, 2), at + (2, 2), at + (1, 1)], null, Red, 30),
        ["curve"] = (scene, at) => scene.Curve(t => at + (t, Math.Sin(3 * t)), -2, 2, Blue, 30, samples: 40),
        ["words"] = (scene, at) => scene.Text(at, "all\nwords", size: 1.5),
        ["group"] = (scene, at) => scene.Group(
            scene.Circle(at, 1, Blue), scene.Text(at, "in", Ink, 0.8), scene.Dot(at + (1, 1), Red, 0.3)),
        ["nothing"] = (scene, _) => scene.Group(),
        ["plane"] = (scene, at) => scene.Plane((-1, 1), (-1, 1), Blue, at, unit: 1.5),
        ["axes"] = (scene, at) => scene.Axes((-1, 2), (0, 3), at, width: 3, height: 2, xLabel: "x"),
        ["graph"] = (scene, at) => AxesAt(scene, at).Function(Math.Tan, Blue, lineWidth: 30),
        ["cut area"] = (scene, at) => AxesAt(scene, at).FillUnder(x => 6 * Math.Sin(x), Blue),
        ["bars"] = (scene, at) => AxesAt(scene, at).Bars([-1, 0, 2], [1, -2, 4]),
        ["live"] = (scene, at) => scene.Live(() => scene.Circle(at, 1 + scene.Time / 3, Green)),
        ["labelled"] = (scene, at) =>
        {
            var spot = scene.Dot(at, Blue, radius: 0.5);
            spot.Label("spot", size: 1);

            return spot;
        },
    };

    private static Covary.Animate.Graphs.Axes AxesAt(Scene scene, Point at) =>
        scene.Axes((-3, 3), (-3, 3), at, width: 4, height: 3);

    private Area AreaAt(double time) => _scene.PictureAt(time).Pieces.OfType<Area>().Single();

    private static (Scene Scene, Rectangle Square, Circle Circle) Fresh()
    {
        var scene = new Scene();
        var (square, circle) = (scene.Rectangle((-3, 0), 2, 2, Blue), scene.Circle((3, 2), 1, Red));
        scene.Add(square);

        return (scene, square, circle);
    }

    private static void Refuses<T>(string reason, Action action) where T : Exception =>
        Assert.Contains(reason, Assert.Throws<T>(action).Message);
}
