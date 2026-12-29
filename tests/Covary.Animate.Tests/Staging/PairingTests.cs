using Covary.Animate.Shapes;
using Covary.Animate.Staging;

namespace Covary.Animate.Tests.Staging;

public class PairingTests
{
    private readonly Scene _scene = new();

    // each thing by where it is: x is the number of its card, and y is its place on that
    [Theory]
    [InlineData(1, 3, "0.0>0.0+1.0+2.0 0.1>0.1+1.1+2.1")] // the picture into all pictures, and the words into all words
    [InlineData(3, 1, "0.0+1.0+2.0>0.0 0.1+1.1+2.1>0.1")]
    [InlineData(1, 2, "0.0>0.0+1.0 0.1>0.1+1.1")] // as many cards as a card has members
    [InlineData(2, 3, "0.0>0.0+1.0 0.1>0.1+1.1 1.0>2.0 1.1>2.1")]
    [InlineData(2, 2, "0.0>0.0 0.1>0.1 1.0>1.0 1.1>1.1")]
    public void Of_ForCards_PairsPicturesWithPicturesAndWordsWithWords(int from, int to, string pairs)
    {
        Assert.Equal(pairs, Describe(Cards(from), Cards(to)));

        // one alone is not in a row
        Drawable Cards(int count) => count == 1 ? Card(0) : _scene.Group(Enumerable.Range(0, count).Select(Card));
        Group Card(int x) => _scene.Group(_scene.Rectangle((x, 0), 1, 1), _scene.Text((x, 1), "word"));
    }

    [Fact]
    public void Of_ForARowWithOnlyOneCardInIt_TakesThatForTheCard()
    {
        var (row, one) = (_scene.Group(Card(0), Card(1)), _scene.Group(Card(5)));

        Assert.Equal("0.0+1.0>5.0 0.1+1.1>5.1", Describe(row, one));
        Assert.Equal("5.0>0.0+1.0 5.1>0.1+1.1", Describe(one, row));

        Group Card(int x) => _scene.Group(_scene.Rectangle((x, 0), 1, 1), _scene.Text((x, 1), "word"));
    }

    [Fact]
    public void Of_ForPiecesOfAFormula_KeepsThemTogether()
    {
        var (first, second) = (Words(0, 1, 2), _scene.Group(Words(3), Words(4, 5)));

        Assert.Equal("0.0+1.0+2.0>3.0+4.0+5.0", Describe(first, second));

        Group Words(params int[] places) => _scene.Group(places.Select(x => _scene.Text((x, 0), "a")));
    }

    [Fact]
    public void Of_WhenAMemberIsGone_LeavesItOut()
    {
        var first = _scene.Group(Enumerable.Range(0, 3).Select(x => _scene.Dot((x, 0))));
        var second = _scene.Group(Enumerable.Range(0, 2).Select(x => _scene.Dot((x, 1))));

        Assert.Equal("0.0>0.1 2.0>1.1", Describe(first, second, first.Members[1]));
    }

    private static string Describe(Drawable first, Drawable second, params Drawable[] gone)
    {
        var there = first.Contents.Leaves.Except(gone).ToHashSet();

        return string.Join(' ', Pairing.Of(first, second, there).Select(pair => $"{All(pair.From)}>{All(pair.To)}"));

        static string All(Drawable[] side) => string.Join('+', side.Select(it => $"{it.Center.X}.{it.Center.Y}"));
    }
}
