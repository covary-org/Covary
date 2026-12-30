using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;

namespace Covary.Animate.Tests.Staging;

public class PairingTests
{
    private readonly Scene _scene = new();

    // each thing by where it is: x is the number of its card, and y is its place on that
    [Theory]
    [InlineData(2, 2, "0.0>0.0 0.1>0.1 1.0>1.0 1.1>1.1")]
    [InlineData(2, 3, "0.0>0.0+1.0 0.1>0.1+1.1 1.0>2.0 1.1>2.1")]
    [InlineData(3, 2, "0.0+1.0>0.0 0.1+1.1>0.1 2.0>1.0 2.1>1.1")]
    [InlineData(1, 3, "0.0>0.0+1.0+2.0 0.1>0.1+1.1+2.1")]
    [InlineData(1, 2, "0.0>0.0+1.0 0.1>0.1+1.1")] // as many cards as a card has members
    public void Of_ForCards_GoesCardByCardIfBothAreRows(int from, int to, string pairs)
    {
        Assert.Equal(pairs, Describe(Cards(from), Cards(to)));

        // a card that is alone is one, whether it is in a group or not
        if (from == 1) Assert.Equal(pairs, Describe(_scene.Group(Cards(from)), Cards(to)));

        Drawable Cards(int count) => count == 1 ? Card(0) : _scene.Group(Enumerable.Range(0, count).Select(Card));
    }

    [Theory]
    [InlineData("SSSSS", "SSSWS", true)] // a word goes where a square was
    [InlineData("SWL", "SWL", true)]
    [InlineData("SSW", "SW", true)]
    [InlineData("WWW", "SSSSS", true)] // no kind has its own on the other side, so the order is all there is
    [InlineData("SW", "WS", false)]
    [InlineData("SW", "WW", false)] // a card with a name, into the name and a number
    [InlineData("SW", "WWWWW", false)]
    [InlineData("SWL", "SW", true)] // the words are the same, so the line goes along with that
    [InlineData("WWW", "WWW", false)] // the pieces of a formula can go to any place
    [InlineData("WWW", "WW", false)]
    public void Of_ForMembersOfSeveralKinds_GoesInOrderOnlyIfThatTakesMostToTheirOwn(
        string from, string to, bool isInOrder)
    {
        var (first, second) = (Row(from), Row(to));

        Assert.Equal(isInOrder ? Math.Min(from.Length, to.Length) : 1, Describe(first, second).Split(' ').Length);

        Group Row(string kinds) => _scene.Group(kinds.Select((kind, x) => (Drawable)(kind switch
        {
            'S' => _scene.Rectangle((x, 0), 1, 1),
            'W' => _scene.Text((x, 0), "word"),
            _ => _scene.Segment((x, 0), (x, 1)),
        })));
    }

    [Theory]
    [InlineData("ab", "abc", "0>0 1>1+2")]
    [InlineData("abc", "ab", "0>0 1+2>1")]
    [InlineData("ab", "xaby", "0>0+1 1>2+3")]
    [InlineData("abcde", "de", "0+1+2+3>0 4>1")]
    [InlineData("ab", "xyzv", "0>0+1 1>2+3")] // nothing is the same, so it is even
    [InlineData("ab", "bxa", "0>0+1 1>2")] // the order comes first, and none is the same in that
    [InlineData("ab", "ba", "0>0 1>1")]
    public void Of_ForMoreCardsOnOneSide_TakesThemToThoseThatSayTheSame(string from, string to, string pairs)
    {
        var (first, second) = (Row(from), Row(to));

        // the cards are what is at a y of 0, and their words go the same way
        Assert.Equal(pairs, string.Join(' ', Describe(first, second).Split(' ').Where(it => !it.Contains(".1")))
            .Replace(".0", ""));

        Group Row(string words) => _scene.Group(words.Select((word, x) =>
            _scene.Group(_scene.Rectangle((x, 0), 1, 1), _scene.Text((x, 1), $"{word}"))));
    }

    [Theory]
    [InlineData("so", "soo", "0>0 1>1+2")] // a die with one spot, into one with two
    [InlineData("sooo", "soo", "0>0 1+2>1 3>2")]
    [InlineData("sooo", "oos", "0+1>0 2>1 3>2")] // the order comes first
    [InlineData("oo", "ooooo", "0>0+1+2 1>3+4")]
    public void Of_ForMoreShapesOnOneSide_TakesThemToThoseWithAsManyCorners(string from, string to, string pairs)
    {
        Assert.Equal(pairs, Describe(Row(from), Row(to)).Replace(".0", ""));

        Group Row(string shapes) => _scene.Group(shapes.Select((shape, x) =>
            shape == 's' ? (Drawable)_scene.Rectangle((x, 0), 1, 1) : _scene.Dot((x, 0))));
    }

    [Fact]
    public void Of_ForWordsTakenOutOfAText_LeavesThemWithTheRest()
    {
        var text = _scene.Text((0, 0), "old clock");
        var label = text["old"].Label("new");
        var second = Card(5);

        var pair = Assert.Single(Pairing.Of(
            [text],
            second,
            text.Contents.WithLabels.Concat(second.Contents.WithLabels).ToHashSet(),
            leaf => SceneDrawing.DrawInFull(leaf)));

        Assert.Equal([text, text["old"], label], pair.From);
    }

    [Fact]
    public void Of_ForALabel_TakesItForAMember()
    {
        var labelled = _scene.Dot((0, 0));
        labelled.Label("a", Side.Inside);

        Assert.Equal("0.0>5.0 0.0>5.1", Describe(labelled, Card(5)));
        Assert.Equal("5.0>0.0 5.1>0.0", Describe(Card(5), labelled));
    }

    [Fact]
    public void Of_WhenAMemberIsGone_LeavesItOut()
    {
        var first = _scene.Group(Enumerable.Range(0, 3).Select(x => _scene.Dot((x, 0))));
        var second = _scene.Group(Enumerable.Range(0, 2).Select(x => _scene.Dot((x, 1))));

        Assert.Equal("0.0>0.1 2.0>1.1", Describe(first, second, first.Members[1]));
    }

    private Group Card(int x) => _scene.Group(_scene.Rectangle((x, 0), 1, 1), _scene.Text((x, 1), "word"));

    private static string Describe(Drawable first, Drawable second, params Drawable[] gone)
    {
        var parts = first.Contents.WithLabels.Except(gone).Concat(second.Contents.WithLabels).ToHashSet();
        var pairs = Pairing.Of(
            [first], second, parts, leaf => SceneDrawing.DrawInFull(leaf));

        return string.Join(' ', pairs.Select(pair => $"{All(pair.From)}>{All(pair.To)}"));

        static string All(Drawable[] side) => string.Join('+', side.Select(it => $"{it.Center.X}.{it.Center.Y}"));
    }
}
