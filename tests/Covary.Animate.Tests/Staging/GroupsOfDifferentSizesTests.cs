using Covary.Animate.Drawing;
using Covary.Animate.Graphs;
using Covary.Animate.Shapes;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Staging;

/// <summary>Words go to words, closed shapes to closed shapes, and lines to lines.</summary>
public class GroupsOfDifferentSizesTests
{
    private static readonly string[] Sentence = ["meet", "me", "at", "the", "old", "clock", "at", "noon"];

    // what goes into what, and how many shapes, lines and letters are there in full halfway. Those are the letters that
    // both have, as all others are nearly gone or have hardly begun
    private static readonly Dictionary<string, Change> Changes = new()
    {
        ["rows into a tile with their words"] = new(
            s => s.Group(Sentence.Select((word, k) => Card(s, (-5, 3.5 - k), word))),
            s => Card(s, (2, 0), string.Join(' ', Sentence), width: 9),
            Shapes: 8, Lines: 0, Letters: 25),
        ["a chip into a column"] = new(
            s => Card(s, (-4, 0), "spring"), s => Column(s, (4, 0), "spring"), Shapes: 0, Lines: 0, Letters: 6),
        ["a chip and a column into a name"] = new(
            s => s.Group(Card(s, (-5, 1), "spring"), Column(s, (-1, 0), "spring")),
            s => s.Text((5, 0), "spring"),
            Shapes: 0, Lines: 0, Letters: 12),
        ["a labelled rectangle into a group"] = new(
            s =>
            {
                var cell = s.Rectangle((-4, 1), 2, 0.8, Blue);
                cell.Label("key", Side.Inside);

                return cell;
            },
            s => Card(s, (3, -1.1), "key", width: 5),
            Shapes: 1, Lines: 0, Letters: 3),
        ["a card into three"] = new(
            s => Card(s, (0, 3), "key"),
            s => s.Group(Card(s, (-4, -2), "key"), Card(s, (0, -2), "of"), Card(s, (4, -2), "key")),
            Shapes: 3, Lines: 0, Letters: 6),
        ["a row of a table into cards"] = new(
            s => s.Group(Enumerable.Range(0, 4).Select(k => Card(s, (2 * k - 3, 3), $"{k}{k}"))),
            s => s.Group(Enumerable.Range(1, 3).Select(k => Card(s, (4 * k - 8, -2), $"{k}{k}"))),
            Shapes: 4, Lines: 0, Letters: 6),
        ["dots into a curve"] = new(
            s => s.Group(Enumerable.Range(0, 5).Select(k => s.Dot((k - 2, 2), Rust, radius: 0.3))),
            s => s.Curve([(-3, -1), (0, -2), (3, -1)], Blue, lineWidth: 30),
            Shapes: 5, Lines: 0, Letters: 0),
        ["a word into a circle"] = new(
            s => s.Text((-4, 0), "spring"), s => s.Circle((4, 0), 1, Blue), Shapes: 0, Lines: 0, Letters: 0),
        ["a card with an arrow into a card"] = new(
            s => s.Group(
                s.Rectangle((-4, 0), 2, 0.8, Blue), s.Text((-4, 0), "key"), s.Arrow((-3, 0), (0, 2), Rust, 30)),
            s => Card(s, (4, 0), "key"),
            Shapes: 1, Lines: 0, Letters: 3),
        ["two cards into three, of which two say the same"] = new(
            s => s.Group(Card(s, (-3, 2), "query"), Card(s, (3, 2), "key")),
            s => s.Group(Card(s, (-4, -2), "query"), Card(s, (0, -2), "key"), Card(s, (4, -2), "sum")),
            Shapes: 3, Lines: 0, Letters: 8),
        ["a text with a word of its own into a cell of a table"] = new(
            s =>
            {
                var text = s.Text((-4, 2), "the quick fox");
                text["quick"].Color = Rust;

                return text;
            },
            s => s.Table((3, -1), [[Card(s, (0, 0), "quick")]]),
            Shapes: 0, Lines: 0, Letters: 5),
        ["bars into cards"] = new(
            s => Bars(s, hasLabels: false),
            s => s.Group(Enumerable.Range(0, 4).Select(k => Card(s, (4.1, 2 - k), $"{k}"))),
            Shapes: 4, Lines: 0, Letters: 0),
        ["bars that are cut off and have an outline into cards"] = new(
            s =>
            {
                var bars = s.Axes((0, 3), (0, 1), center: (-4, 0), width: 4, height: 3).Bars([1, 2], [0.5, 2]);
                foreach (var bar in bars.Members) bar.Outline = Ink;

                return bars;
            },
            s => s.Group(Card(s, (4, 1), "a"), Card(s, (4, -1), "b")),
            Shapes: 2, Lines: 0, Letters: 0),
        ["a graph into a curve"] = new(
            s => s.Axes((0, 5), (-1, 1), center: (-4, 0), width: 5, height: 3).Function(Math.Sin),
            s => s.Curve([(2, 1), (4, -1), (6, 2)], Rust),
            Shapes: 0, Lines: 1, Letters: 0),
        ["an area into a rectangle"] = new(
            s => s.Axes((0, 5), (-1, 1), center: (-4, 0), width: 5, height: 3).FillUnder(x => x / 5),
            s => s.Rectangle((4, 0), 2, 1, Rust),
            Shapes: 1, Lines: 0, Letters: 0),
        ["a table into bars with labels"] = new(
            s => s.Table((-4, 0), Heights.Select(height => new[] { s.Text((0, 0), "x"), s.Text((0, 0), $"{height}") })),
            s => Bars(s, hasLabels: true),
            Shapes: 0, Lines: 0, Letters: 12),
    };

    private static double[] Heights => [0.2, 0.5, 0.9, 0.4];

    public static TheoryData<string, bool> Names
    {
        get
        {
            var names = new TheoryData<string, bool>();
            foreach (var name in Changes.Keys)
            {
                names.Add(name, false);
                names.Add(name, true);
            }

            return names;
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TurnInto_ForEachRowOfTheTable_TakesWordsToWordsAndShapesToShapes(string name, bool isBackwards)
    {
        var scene = new Scene();
        var change = Changes[name];
        var (from, to) = (change.From(scene), change.To(scene));
        scene.Add(isBackwards ? to : from);
        scene.Play(isBackwards ? to.TurnInto(from) : from.TurnInto(to));

        var halfway = scene.PictureAt(0.5).Pieces.Where(piece => piece.Opacity > 0.9).ToArray();
        Assert.Equal(change.Shapes, halfway.Count(piece => piece is Area or Disc));
        Assert.Equal(change.Lines, halfway.OfType<Line>().Count());
        Assert.Equal(change.Letters, halfway.OfType<Silhouette>().Sum(piece => piece.Parts.Count));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TurnInto_ForEachRowOfTheTable_LooksLikeBothAtTheEnds(string name, bool isBackwards)
    {
        var scene = new Scene();
        var (from, to) = (Changes[name].From(scene), Changes[name].To(scene));
        var (first, second) = isBackwards ? (to, from) : (from, to);
        scene.Add(first);
        var before = scene.PictureAt(0).ToSvg();
        scene.Play(Animation.Staggered(0.5, scene.Camera.ZoomTo((0, 0), 16).Over(0.1), first.TurnInto(second)));

        // it waits for half a second, and is over at 1.5 s
        Assert.Equal(before, scene.PictureAt(0).ToSvg());
        Assert.Equal(before, scene.PictureAt(0.5).ToSvg());
        Eye.AssertLooksAlike(scene.PictureAt(0.5), scene.PictureAt(0.501), $"{name} at the start");
        Eye.AssertLooksAlike(scene.PictureAt(1.5), scene.PictureAt(1.499), $"{name} at the end");

        var alone = new Scene();
        var (one, other) = (Changes[name].From(alone), Changes[name].To(alone));
        alone.Add(isBackwards ? one : other);
        Assert.Equal(alone.PictureAt(0).ToSvg(), scene.PictureAt(1.5).ToSvg());
    }

    [Fact]
    public void TurnInto_FromRowsToASentence_TakesEachWordInAStraightLineToItsPlace()
    {
        var scene = new Scene();
        var rows = scene.Group(Sentence.Select((word, k) => Card(scene, (-5, 3.5 - k), word)));
        var tile = Card(scene, (2, 0), string.Join(' ', Sentence), width: 9);
        scene.Add(rows);
        scene.Play(rows.TurnInto(tile));

        var (before, words, after) = (WordsAt(0), WordsAt(0.5), WordsAt(1)[0].Letters);
        Assert.Equal(8, words.Length);

        // by the first letter of each, which the sentence has at 0, 4, 6, 8, 11, 14, 19 and 21
        int[] places = [0, 4, 6, 8, 11, 14, 19, 21];
        for (var k = 0; k < 8; k++)
        {
            Near.Equal((before[k].Letters[0] + after[places[k]]) / 2, words[k].Letters[0]);

            // and no tile is on top of it
            Assert.True(words[k].Number >= 8);
        }

        (int Number, Point[] Letters)[] WordsAt(double time) =>
        [
            .. scene.PictureAt(time).Pieces.Index()
                .Where(it => it.Item is Silhouette)
                .Select(it => (it.Index, LettersOf((Silhouette)it.Item)))
        ];
    }

    [Fact]
    public void TurnInto_FromAChipToAColumn_KeepsTheNumbersUnderTheName()
    {
        var scene = new Scene();
        var chip = Card(scene, (-4, 0), "spring");
        var column = Column(scene, (4, 0), "spring"); // the numbers are 0.7 apart, and the first is 0.9 lower
        scene.Add(chip);
        scene.Play(chip.TurnInto(column));

        var words = scene.PictureAt(0.6).Pieces.OfType<Silhouette>()
            .OrderByDescending(it => it.Place.Center.Y).ToArray();
        Assert.Equal([6, 3, 3, 3, 3], words.Select(it => it.Parts.Count));
        Assert.Equal(1, words[0].Opacity);
        Assert.Equal(
            [0.9, 1.6, 2.3, 3.0],
            words[1..].Select(it => Math.Round(words[0].Place.Center.Y - it.Place.Center.Y, 9)));
        Assert.All(words, it => Assert.Equal(words[0].Place.Center.X, it.Place.Center.X, 1e-9));
    }

    [Fact]
    public void TurnInto_ForAWordBehindWhichACardComesIn_StaysInFrontOfThat()
    {
        var scene = new Scene();
        var word = scene.Text((0, 0), "spring");
        scene.Add(word);
        scene.Play(word.TurnInto(Card(scene, (0, 0), "spring")));

        foreach (var time in new[] { 0.85, 0.9, 0.95, 1 })
        {
            Assert.Equal(
                [typeof(Area), typeof(Silhouette)], scene.PictureAt(time).Pieces.Select(piece => piece.GetType()));
        }
    }

    [Fact]
    public void TurnInto_ForMembersOfSeveralGroups_LeavesTheOthersWhereTheyAre()
    {
        var scene = new Scene();
        var rows = Enumerable.Range(0, 3).Select(k => Card(scene, (-5, 2 - k), "key")).ToArray();
        var tile = scene.Rectangle((3, 0), 4, 2, Red);
        scene.Add(rows);
        scene.Play(rows.Select(row => row.Members[0]).TurnInto(tile), rows[0].Members[1].MoveBy((0, 1)));

        // the three tiles go to one, and the words stay
        var halfway = scene.PictureAt(0.5).Pieces;
        Assert.Equal(3, halfway.OfType<Area>().Count());
        Assert.All(halfway.OfType<Area>(), it => Assert.Equal(-1, Box.Around(it.Extent).Center.X, 1e-9));
        Assert.All(halfway.OfType<Silhouette>(), it => Assert.Equal(-5, it.Place.Center.X));
        Assert.Equal([.. rows, tile], scene.Shown.OrderBy(it => it == tile));

        // and are not under what goes past them
        foreach (var time in new[] { 0.3, 0.5, 0.95, 1 })
        {
            var pieces = scene.PictureAt(time).Pieces;
            Assert.All(pieces.TakeLast(3), piece => Assert.IsType<Silhouette>(piece));
        }
        Assert.Equal(4, scene.PictureAt(1).Pieces.Count);

        // each of them is gone, and says so
        var error = Assert.Throws<InvalidOperationException>(() => scene.Play(rows[2].Members[0].MoveBy((1, 0))));
        Assert.Contains("turned into the Rectangle at (3, 0) at 1 s, so use that one", error.Message);
        scene.Play(rows[2].MoveBy((1, 0)), tile.FadeOut());
    }

    [Fact]
    public void TurnInto_ForThingsThatCannotGoTogether_SaysWhy()
    {
        var scene = new Scene();
        var (dot, plane, circle) = (scene.Dot((0, 0)), scene.Plane((-1, 1), (-1, 1)), scene.Circle((3, 0), 1));
        var (group, label, onPlane) = (scene.Group(dot), dot.Label("a"), plane.Dot((0, 0)));
        var other = scene.Dot((1, 0));

        Refuses("There is nothing", []);
        Refuses("drawables[1] is null", dot, null!);
        Refuses("The Dot at (0, 0) is in drawables twice", dot, other, dot);
        Refuses("The Dot at (0, 0) is in the Group at (0, 0) or on it", dot, group);
        Refuses("The Dot at (0, 0) is in the Plane at (0, 0) or on it", plane, onPlane);
        Refuses("belongs to another scene", dot, new Scene().Dot((0, 0)));
        Refuses("is a label, and goes where its owner goes. Turn the Dot at (0, 0)", other, label);
        Refuses("on another canvas than the Dot at (0, 0)", dot, onPlane);
        Refuses("cannot turn into itself", dot, circle);
        circle.NextTo(other, Side.Right);
        Refuses("follows what is to turn into it", dot, other);
        Assert.Throws<ArgumentNullException>(() => new[] { dot }.TurnInto(null!));
        Assert.Throws<ArgumentNullException>(() => ((IEnumerable<Drawable>)null!).TurnInto(circle));

        void Refuses(string reason, params Drawable[] drawables) =>
            Assert.Contains(reason, Assert.Throws<ArgumentException>(() => drawables.TurnInto(circle)).Message);
    }

    [Fact]
    public void Play_WhenAMemberFadesBesideASequenceWithItsGroup_LetsItDoThat()
    {
        // the member goes first however they are written, as with one group alone
        foreach (var isFirst in new[] { true, false })
        {
            var scene = new Scene();
            var pair = scene.Group(scene.Dot((0, 0)), scene.Dot((1, 0)));
            var third = scene.Dot((2, 0));
            scene.Add(pair, scene.Group(third, scene.Dot((3, 0))));
            Animation[] both =
                [new Drawable[] { pair, third }.TurnInto(scene.Circle((5, 0), 1)), pair.Members[0].FadeOut()];
            scene.Play(isFirst ? both : both.Reverse());

            Assert.Equal((0, 0), scene.PictureAt(0.4).Pieces.OfType<Disc>().Select(it => it.Center).First());
        }
    }

    private static Group Card(Scene scene, Point center, string words, double width = 2) =>
        scene.Group(scene.Rectangle(center, width, 0.8, Blue), scene.Text(center, words));

    private static Bars Bars(Scene scene, bool hasLabels)
    {
        var bars = scene.Axes((0, 5), (0, 1), center: (3, 0), width: 5, height: 4).Bars([1, 2, 3, 4], Heights);
        foreach (var bar in bars.Members.Where(_ => hasLabels)) bar.Label($"{bar.Height}");

        return bars;
    }

    private static Group Column(Scene scene, Point center, string name) => scene.Group(
    [
        scene.Text(center + (0, 1.6), name),
        .. Enumerable.Range(0, 4).Select(k => scene.Text(center + (0, 0.7 - 0.7 * k), $"0.{k + 3}")),
    ]);

    private static Point[] LettersOf(Silhouette text) => [.. text.Parts.Select(part => text.Place.Map(part.Offset))];

    private sealed record Change(
        Func<Scene, Drawable> From, Func<Scene, Drawable> To, int Shapes, int Lines, int Letters);
}
