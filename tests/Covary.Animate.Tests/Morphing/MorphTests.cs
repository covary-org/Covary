using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Lettering;
using Covary.Animate.Morphing;

namespace Covary.Animate.Tests.Morphing;

public class MorphTests
{
    private static readonly SceneColor Glass = SceneColor.Blue.WithOpacity(0.5);
    private static readonly Stroke Thin = new(SceneColor.Ink, 1);

    [Theory]
    [InlineData(5, 3, "2 2 1", "1 1 1")]
    [InlineData(3, 5, "1 1 1", "2 2 1")]
    [InlineData(4, 4, "1 1 1 1", "1 1 1 1")]
    [InlineData(9, 1, "9", "1")]
    public void Share_ForAnyNumbers_DealsAllOutInOrder(int from, int to, string mine, string its)
    {
        var parts = Morph.Share(Enumerable.Range(0, from).ToArray(), Enumerable.Range(0, to).ToArray()).ToArray();

        Assert.Equal(mine, string.Join(' ', parts.Select(part => part.From.Length)));
        Assert.Equal(its, string.Join(' ', parts.Select(part => part.To.Length)));
        Assert.Equal(Enumerable.Range(0, from), parts.SelectMany(part => part.From));
        Assert.Equal(Enumerable.Range(0, to), parts.SelectMany(part => part.To));
    }

    [Fact]
    public void At_BetweenTwoAreas_MixesColorsWidthsAndOpacities()
    {
        Point[] corners = [(0, 0), (1, 0), (0, 1)];
        var filled = new Area(corners, SceneColor.Blue, new Stroke(SceneColor.Blue, 2)) { Opacity = 0.2 };
        var empty = new Area(corners, null, new Stroke(SceneColor.Red, 6, Gaps: 1));

        var halfway = (Area)Between(filled, empty, 0.5);

        Assert.Equal((4, 0.5, 0.6), (halfway.Outline!.Value.Width, halfway.Outline.Value.Gaps, halfway.Opacity));
        Assert.Equal(SceneColor.Blue.Mix(SceneColor.Red, 0.5), halfway.Outline.Value.Color);
        Assert.Equal(0.5, OpacityOf(halfway.Fill)); // to no fill
    }

    [Fact]
    public void At_BetweenSpots_StaysRound()
    {
        var spot = Between(new Disc((0, 0), 1, SceneColor.Blue), new Disc((4, 2), 3, SceneColor.Blue), 0.5);

        Assert.Equal(new Disc((2, 1), 2, SceneColor.Blue).Extent, ((Disc)spot).Extent);
    }

    [Fact]
    public void At_FromASegmentToAnArrow_GrowsTheHead()
    {
        Point[] ends = [(0, 0), (4, 0)];
        var stroke = new Stroke(SceneColor.Ink, 4);

        var halfway = (Line)Between(new Line(ends, stroke), new Line(ends, stroke, HeadSize: 1), 0.25);

        Assert.Equal(0.25, halfway.HeadSize);
        Near.Equal(ends, halfway.Points);
    }

    [Fact]
    public void At_FromAnAreaToALine_PressesItFlatOntoThat()
    {
        var circle = new Disc((0, 0), 1, SceneColor.Blue);
        var line = new Line([(-3, 0), (3, 0)], new Stroke(SceneColor.Ink, 4));

        var nearly = (Area)Between(circle, line, 0.9);

        var box = Box.Around(nearly.Extent);
        Assert.Equal(0.2, box.Height, 0.01);
        Assert.Equal(2 * (0.1 + 0.9 * 3), box.Width, 1e-9);
        Assert.Equal(0.1, OpacityOf(nearly.Fill), 1e-9);
        Assert.Equal(0.9, OpacityOf(nearly.Outline?.Color), 1e-9);
    }

    [Fact]
    public void At_FromAnArrowToAnArea_LetsTheHeadFadeWithIt()
    {
        var arrow = new Line([(-1, 0), (1, 0)], new Stroke(SceneColor.Ink, 4), HeadSize: 1);
        var square = new Area([(-1, -1), (1, -1), (1, 1), (-1, 1)], SceneColor.Blue, null);

        Assert.Equal(["Area", "Line"], KindsAt(0.3));
        Assert.Equal(["Area"], KindsAt(0.7));
        Assert.Equal(["Area"], new Morph([square], [arrow]).At([square], [arrow], 0.3).Where(IsSeen).Select(KindOf));

        IEnumerable<string> KindsAt(double fraction) =>
            new Morph([arrow], [square]).At([arrow], [square], fraction).Where(IsSeen).Select(KindOf);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0.5)]
    [InlineData(0)]
    public void At_WhenSeveralComeOutOfOne_LooksLikeTheOneAtFirst(double opacity)
    {
        var one = new Disc((0, 0), 1, Glass) { Opacity = opacity };
        Piece[] many = [.. Enumerable.Range(0, 9).Select(k => new Disc((k, 0), 0.1, SceneColor.Red))];

        foreach (var (from, to, fraction) in new[] { ((Piece[])[one], many, 1e-12), (many, [one], 1 - 1e-12) })
        {
            var pieces = new Morph(from, to).At(from, to, fraction).Select(it => (Disc)it.Piece).ToArray();

            // what the layers let through together is as much as the one does
            Assert.Equal(9, pieces.Length);
            Assert.Equal(1 - 0.5 * opacity, pieces.Aggregate(1.0, (rest, it) => rest * (1 - LayerOf(it))), 1e-9);
        }

        // once they have come apart, all are as strong
        var copies = new[] { true, false }.Select(isMain => LayerOf((Disc)new OverlappingCopy(9, isMain).Of(one, 0.3)));
        Assert.All(copies, layer => Assert.Equal(1 - Math.Pow(1 - 0.5 * opacity, 1 / 9.0), layer, 1e-9));

        static double LayerOf(Disc disc) => disc.Opacity * OpacityOf(disc.Color);
    }

    [Fact]
    public void At_WhenThereIsNothingOnOneSide_FadesTheOther()
    {
        Piece[] spots = [new Disc((0, 0), 1, SceneColor.Blue), new Disc((1, 0), 1, SceneColor.Blue)];

        var coming = new Morph([], spots).At([], spots, 0.25).ToArray();
        var going = new Morph(spots, []).At(spots, [], 0.25).ToArray();

        Assert.Equal<(int?, double)>([(0, 0.25), (1, 0.25)], coming.Select(it => (it.To, it.Piece.Opacity)));
        Assert.Equal([0.75, 0.75], going.Select(it => it.Piece.Opacity));
        Assert.Empty(new Morph([], []).At([], [], 0.5));
    }

    [Theory]
    [InlineData("arriving", "arrived", "arriv")]
    [InlineData("10", "20", "0")]
    [InlineData("Step 1 of 10", "Step 12 of 10", "Step1of10")]
    [InlineData("The matrix turns every vector", "The vector turns", "Thevector")]
    [InlineData("matrix", "vector", "")] // a t and an r, each on its own
    [InlineData("a b", "b a", "b")] // in the same order, so not both
    [InlineData("8", "O", "")]
    [InlineData("Five points", "One curve", "")] // ve is half of Five, and less of curve
    [InlineData("input layer", "output layer", "putlayer")]
    [InlineData("91%", "94%", "9%")] // each is less than half, but stays in its place
    [InlineData("1,024", "2,048", ",0")]
    [InlineData("one\ntwo", "two", "two")]
    [InlineData("", "word", "")]
    [InlineData("same", "same", "same")]
    public void At_BetweenWords_CarriesTheLettersThatBothHave(string from, string to, string carried)
    {
        var (first, second) = (Words(from, (0, 0)), Words(to, (0, -4)));

        // halfway they are the only ones that are there in full
        var halfway = new Morph([first], [second]).At([first], [second], 0.5).Select(it => (Silhouette)it.Piece);
        var full = halfway.Where(it => it.Opacity == 1).SelectMany(it => it.Parts.Select(part => part.Lines));

        // a line of text knows nothing of the letters, but each letter has lines of its own
        Assert.Equal(Words(carried, (0, 0)).Parts.Select(part => part.Lines), full);
    }

    [Fact]
    public void At_BetweenWords_TakesEachLetterInAStraightLineToItsPlace()
    {
        var (first, second) = (Words("ab", (0, 0)), Words("ab", (2, 6), scale: 3));

        var halfway = (Silhouette)Between(first, second, 0.5, at: 0);

        Assert.Equal(2, halfway.Place.Scale);
        for (var k = 0; k < 2; k++)
        {
            var (a, b) = (first.Place.Map(first.Parts[k].Offset), second.Place.Map(second.Parts[k].Offset));
            Near.Equal((a + b) / 2, halfway.Place.Map(halfway.Parts[k].Offset));
        }
    }

    [Fact]
    public void At_BetweenWords_LetsThoseThatFadeGoAlongWithTheirText()
    {
        var (first, second) = (Words("no", (0, 0)), Words("yes", (4, 2), scale: 3));

        var pieces = new Morph([first], [second]).At([first], [second], 0.25).Select(it => (Silhouette)it.Piece);

        Assert.Equal([first.Parts.Count, second.Parts.Count], pieces.Select(it => it.Parts.Count));
        Assert.All(pieces, it => Assert.Equal(((1, 0.5), 1.5), (it.Place.Center, it.Place.Scale)));
    }

    [Fact]
    public void At_WhenAWordStays_KeepsTheOthersAsFarFromItAsInTheirText()
    {
        var first = Words("spring", (-4, 2));
        var second = Words("how much spring listens to each word", (0, 0), scale: 2);

        foreach (var (from, to, fraction) in new[] { (first, second, 0.7), (second, first, 0.3) })
        {
            // all are the sentence, 1.7 times as large as the word, with the letters of "spring" from the 8th on
            var now = new Morph([from], [to]).At([from], [to], fraction)
                .Where(IsSeen).Select(it => (Silhouette)it.Piece).ToArray();
            var spring = Assert.Single(now, it => it.Opacity == 1);
            var start = spring.Place.Map(spring.Parts[0].Offset);
            var rest = now.Where(it => it.Opacity < 1)
                .SelectMany(it => it.Parts.Select(part => it.Place.Map(part.Offset)));

            Near.Equal(
                [.. second.Parts.Where((_, k) => k is < 7 or >= 13).Select(it => it.Offset - second.Parts[7].Offset)],
                [.. rest.OrderBy(it => it.X).Select(it => (it - start) / 1.7)]);
        }
    }

    [Fact]
    public void At_WhenTwoWordsGoFromBetweenOthers_KeepsThemApart()
    {
        // both go along with the same letter, though each is closer to another one
        var (first, second) = (Words("the big old clock", (0, 0)), Words("the clock", (3, 0)));

        var going = new Morph([first], [second]).At([first], [second], 0.3).First();

        Assert.Equal(6, ((Silhouette)going.Piece).Parts.Count);
    }

    [Theory]
    [InlineData("the big old clock", "the clock", 0.3)]
    [InlineData("the clock", "the big old clock", 0.7)]
    public void At_WhenAGapBetweenWordsCloses_LetsWhatIsInItShrink(string from, string to, double fraction)
    {
        var (first, second) = (Words(from, (0, 0)), Words(to, (3, 1), scale: 2));

        var pieces = new Morph([first], [second]).At([first], [second], fraction).Where(IsSeen)
            .Select(it => (Silhouette)it.Piece).ToArray();
        var inGap = Assert.Single(pieces, it => it.Opacity < 1);
        var others = Assert.Single(pieces, it => it.Opacity == 1);

        // "the" ends before it, and "clock" begins after it
        var x = pieces.ToDictionary(it => it, it => it.Parts.Select(part => part.ToPolylines(1).SelectMany(line => line)
            .Select(point => it.Place.Map(point).X).ToArray()).ToArray());
        Assert.InRange(x[inGap].Min(letter => letter.Min()), x[others][2].Max(), x[others][3].Min());
        Assert.InRange(x[inGap].Max(letter => letter.Max()), x[others][2].Max(), x[others][3].Min());
        Assert.InRange(inGap.Place.Scale / others.Place.Scale, 0.4, 0.9);
    }

    [Fact]
    public void At_ForATextInPieces_KeepsThemTogether()
    {
        var all = Words("old clock", (0, 0));
        object text = new();
        int[] few = [0, 1, 2];
        int[] rest = [3, 4, 5, 6, 7];
        Piece[] two = [Piece(rest), Piece(few) with { Place = Similarity.MoveBy((0, 1)) }];
        Piece[] next = [Words("yes", (4, 2), scale: 3)];

        var pieces = new Morph(two, next).At(two, next, 0.25)
            .Where(it => it.From is not null && IsSeen(it)).Take(2).Select(it => (Silhouette)it.Piece).ToArray();

        // the one that was 1 above the other still is, and that has gone a quarter of the way
        Assert.Equal([((1, 2), 1.5), ((1, 0.5), 1.5)], pieces.Select(it => (it.Place.Center, it.Place.Scale)));

        Silhouette Piece(int[] numbers) =>
            all.Only(numbers) with { InWhole = new LettersInWhole(text, numbers, Count: 8) };
    }

    [Fact]
    public void At_ForAShapeThatIsCutOff_FadesTheRestOfItsLineWhereItIs()
    {
        var bar = new Area([(0, 0), (1, 0), (1, 5), (0, 5)], SceneColor.Blue, Thin);
        Piece[] cut = [.. new Edges(4, 6, Similarity.Identity).Cut(bar)];
        Piece[] card = [new Area([(5, 0), (6, 0), (6, 1), (5, 1)], SceneColor.Blue, Thin), Words("ab", (5, 0))];
        Assert.Equal(["Area", "Line"], cut.Select(it => it.GetType().Name));

        // it is not taken for a line, which would turn into the word
        var morph = new Morph(cut, card);
        Assert.Equal((0, 0, "Area"), Assert.Single(
            morph.At(cut, card, 0.5).Where(IsSeen).Select(it => (it.From, it.To, KindOf(it)))));
    }

    [Theory]
    [InlineData(false, 0.6)] // "no" is 1 below "yes", which has gone that far to the right, and 1 to the left of that
    [InlineData(true, 0.0)]
    public void At_ForTextsOnCards_LetsEachGoItsOwnWay(bool areOnShapes, double x)
    {
        Piece[] one = [Words("yes", (0, 0))];
        Piece[] two = [Words("yes", (1, 0)), Words("no", (0, -1))];

        var pieces = new Morph(one, two, areOnShapes).At(one, two, 0.6).Select(it => (Silhouette)it.Piece);

        Assert.Equal(x - (areOnShapes ? 0 : 1), pieces.Single(it => it.Parts.Count == 2).Place.Center.X, 1e-9);
    }

    [Fact]
    public void At_ForAShapeIntoALineAndAWord_BendsItIntoTheLine()
    {
        Piece[] square = [new Area([(0, 0), (1, 0), (1, 1), (0, 1)], SceneColor.Blue, null)];
        Piece[] both = [Words("ab", (0, 0)), new Line([(3, 0), (5, 0)], Thin)];

        // the word has not come in yet
        var halfway = Assert.Single(new Morph(square, both).At(square, both, 0.5), IsSeen);

        Assert.Equal((0, 1, "Area"), (halfway.From, halfway.To, KindOf(halfway)));

        // of a word and a shape, it is also the shape that goes to a line
        Piece[] card = [both[0], .. square];
        var bent = Assert.Single(new Morph(card, both[1..]).At(card, both[1..], 0.5), IsSeen);
        Assert.Equal((1, 0, "Area"), (bent.From, bent.To, KindOf(bent)));
    }

    [Fact]
    public void At_ForALetterInTheSamePlaceOfAnotherText_CarriesItOnlyBetweenTwo()
    {
        // the b is in the middle of both, but of several texts nobody knows which it belongs to
        Piece[] one = [Words("abc", (0, 0))];
        Piece[] two = [Words("xbz", (3, 0)), Words("no", (0, 3))];

        Assert.Equal([1, 0], new[] { two[..1], two }.Select(to =>
            new Morph(one, to).At(one, to, 0.5).Where(IsSeen).Count(it => it.Piece.Opacity == 1)));
    }

    [Fact]
    public void At_WhenOnlyAPartOfATextIsAlsoInAnother_TakesTheLettersOnlyOnce()
    {
        // "0.1" goes to "0.10", and "0.2" has only the "0." of that
        Piece[] two = [Words("0.1", (0, 0)), Words("0.2", (2, 0))];
        Piece[] one = [Words("0.10", (1, 1))];

        var halfway = new Morph(two, one).At(two, one, 0.5).Select(it => (Silhouette)it.Piece);

        Assert.Equal(3, halfway.Where(it => it.Opacity == 1).Sum(it => it.Parts.Count));
    }

    [Fact]
    public void At_WhenAWordStaysInPart_KeepsItTogether()
    {
        var (first, second) = (Words("we were arriving", (0, 0)), Words("have arrived", (3, 0)));

        // "ed" is next to the v as in the finished text
        var pieces = new Morph([first], [second]).At([first], [second], 0.6).Where(IsSeen).ToArray();
        var carried = pieces.Select(it => (Silhouette)it.Piece).Single(it => it.Opacity == 1);
        var coming = pieces.Select(it => (Silhouette)it.Piece).Single(it => it.Parts.Count == 2);

        var (v, e) = (carried.Place.Map(carried.Parts[^1].Offset), coming.Place.Map(coming.Parts[0].Offset));
        Near.Equal(second.Parts[9].Offset - second.Parts[8].Offset, e - v);
    }

    [Fact]
    public void At_FromOneTextToSeveral_LetsItFadeOnTheWayToTheOneInTheMiddle()
    {
        var token = Words("token", (0, 0));
        Piece[] words = [Words("a", (-3, 0)), Words("b", (0, 1)), Words("c", (3, 0))];

        var (_, to, piece) = new Morph([token], words).At([token], words, 0.1).First();

        Assert.Equal((1, 5), (to, ((Silhouette)piece).Parts.Count));
        Near.Equal((0, 0.1), ((Silhouette)piece).Place.Center);
    }

    [Fact]
    public void At_FromOneTextToSeveral_CarriesLettersToEach()
    {
        var sentence = Words("two words", (0, 0));
        Piece[] apart = [Words("two", (-3, 0)), Words("words", (3, 0))];

        var halfway = new Morph([sentence], apart).At([sentence], apart, 0.5).Where(IsSeen).ToArray();

        Assert.Equal([(0, 3), (1, 5)], halfway.Select(it => (it.To, ((Silhouette)it.Piece).Parts.Count)));
    }

    [Fact]
    public void At_FromWordsToAShape_FadesThemOverAndBendsNothing()
    {
        var words = Words("words", (0, 0));
        var box = new Area([(9, -1), (11, -1), (11, 1), (9, 1)], SceneColor.Blue, null);
        var morph = new Morph([words], [box]);

        // both are in the middle of the way, where one is nearly gone and the other has just begun
        var halfway = morph.At([words], [box], 0.5).Select(it => it.Piece).ToArray();
        Assert.Equal(5, ((Silhouette)halfway[0]).Parts.Count);
        Assert.Equal(4, ((Area)halfway[1]).Corners.Count);
        Assert.All(halfway, piece =>
        {
            Near.Equal((5, 0), Box.Around(piece.Extent).Center);
            Assert.Equal(1 / 6.0, piece.Opacity, 1e-12);
        });

        // with a shape for each letter, each of them goes to its own
        Piece[] boxes = [.. Enumerable.Range(0, 5).Select(k => box with { Corners = [(k, 1), (k + 1, 1), (k, 2)] })];
        var letters = new Morph([words], boxes).At([words], boxes, 0.2).Where(IsSeen).ToArray();
        Assert.Equal([0, 1, 2, 3, 4], letters.Select(it => it.To));
        Assert.All(letters, it => Assert.Single(((Silhouette)it.Piece).Parts));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void At_FromSeveralWordsToOneShape_HasItOnceAroundAllOfThem(bool isBackwards)
    {
        // a name at the left and a number at the right, as in the row of a table
        var words = new[] { "tea", "7" }.Select((word, k) => (Piece)(Wording.Of(word, anchor: null).Pieces[0] with
        {
            Place = Similarity.MoveBy((4 * k, 0)),
        })).ToArray();
        var bar = new Area([(8, 0), (9, 0), (9, 5), (8, 5)], SceneColor.Blue, null);
        var box = Box.Around([.. words.SelectMany(word => word.Extent)]);

        var pieces = isBackwards
            ? new Morph([bar], words).At([bar], words, 0.2)
            : new Morph(words, [bar]).At(words, [bar], 0.8);

        // the words are gone by then, and the bar has a fifth of the way to go
        var shape = Assert.Single(pieces.Select(it => it.Piece), piece => piece.Opacity > 0);
        var expected = new Box(
            double.Lerp(box.Left, 8, 0.8),
            double.Lerp(box.Bottom, 0, 0.8),
            double.Lerp(box.Right, 9, 0.8),
            double.Lerp(box.Top, 5, 0.8));
        Near.Equal(expected, Box.Around(shape.Extent));
    }

    [Fact]
    public void At_FromWordsToAShape_MakesThemAsLargeAsFit()
    {
        // twice as wide and three times as high, so they are twice as large at the end
        var words = Words("words", (0, 0));
        var (width, height) = (Box.Around(words.Extent).Width, 3);
        var box = new Area([(0, 0), (2 * width, 0), (2 * width, height), (0, height)], SceneColor.Blue, null);

        Assert.Equal(1.5, ((Silhouette)Between(words, box, 0.5)).Place.Scale, 1e-12);
    }

    [Fact]
    public void At_WhenThreeComeOutOfOne_LetsTheOneInTheMiddleBeThereFromTheStart()
    {
        Piece[] one = [new Disc((0, 0), 1, SceneColor.Blue)];
        Piece[] three = [.. Enumerable.Range(-1, 3).Select(x => new Disc((x, 0), 1, SceneColor.Blue))];

        var shown = new Morph(one, three).At(one, three, 0.01).Select(it => OpacityOf(((Disc)it.Piece).Color));

        Assert.Equal([false, true, false], shown.Select(opacity => opacity > 0.99));
    }

    [Fact]
    public void At_ForAGrid_TurnsNoLineAcrossIntoOneThatGoesUp()
    {
        var (large, small) = (Grid(9, 5), Grid(3, 3));

        var halfway = new Morph(large, small).At(large, small, 0.5).Select(it => (Line)it.Piece).ToArray();

        Assert.Equal(14, halfway.Length);
        Assert.All(halfway, line => Assert.True(
            line.Points[0].X == line.Points[1].X || line.Points[0].Y == line.Points[1].Y));

        static Piece[] Grid(int up, int across) =>
        [
            .. Enumerable.Range(0, up).Select(k => Line((k, 0), (k, across)) with { Family = 1 }),
            .. Enumerable.Range(0, across).Select(k => Line((0, k), (up, k)) with { Family = 2 }),
        ];

        static Piece Line(Point from, Point to) => new Line([from, to], new Stroke(SceneColor.Ink, 1));
    }

    [Fact]
    public void At_FromAGridToAShape_FadesItAsOneThing()
    {
        Piece[] grid = [.. Enumerable.Range(0, 5).Select(k => new Line([(k, 0), (k, 4)], Thin) { Family = 1 })];
        Piece[] circle = [new Disc((10, 2), 1, SceneColor.Blue)];

        foreach (var (from, to, fraction) in new[] { (grid, circle, 0.3), (circle, grid, 0.7) })
        {
            // each line only once, and closer together as all of them become 2 wide
            var lines = new Morph(from, to).At(from, to, fraction).Select(it => it.Piece).Where(it => it.Opacity > 0);
            Assert.Equal(5, lines.Count());
            Assert.All(lines, it => Assert.Equal(0.5, it.Opacity, 1e-12));
            Near.Equal(new Box(2.7, 0.3, 6.1, 3.7), Box.Around([.. lines.SelectMany(it => it.Extent)]));
        }
    }

    [Fact]
    public void At_FromSeveralSpotsToOneLine_GivesEachAPartOfIt()
    {
        Piece[] spots = [.. Enumerable.Range(0, 4).Select(k => new Disc((k, 5), 0.1, SceneColor.Red))];
        Piece[] arrow = [new Line([(0, 0), (4, 0), (4, 4)], Thin, HeadSize: 1)];

        // nearly there, the parts are 2 long and follow each other. Only the last has the head
        var parts = new Morph(spots, arrow).At(spots, arrow, 0.9999).Select(it => it.Piece).ToArray();
        var boxes = parts.OfType<Area>().Select(it => Box.Around([.. it.Corners.Select(Round)]));
        Assert.Equal([new Box(0, 0, 2, 0), new Box(2, 0, 4, 0), new Box(4, 0, 4, 2), new Box(4, 2, 4, 4)], boxes);
        Assert.Equal([(4, 2), (4, 4)], Assert.Single(parts.OfType<Line>()).Points.Select(Round));

        // the line goes on moving after that has been found out
        Piece[] longer = [new Line([(0, 0), (8, 0), (8, 1)], Thin)];
        var back = new Morph(longer, spots).At([new Line([(0, 1), (8, 1), (8, 2)], Thin)], spots, 0.0001);
        Assert.All(back, it => Assert.InRange(Box.Around(it.Piece.Extent).Bottom, 0.999, 2));

        // several lines keep it whole
        Piece[] lines = [.. Enumerable.Range(0, 3).Select(k => new Line([(0, k), (4, k)], Thin))];
        Assert.All(
            new Morph(lines, longer).At(lines, longer, 0.9999),
            it => Assert.Equal(8, Box.Around(it.Piece.Extent).Width, 1e-2));

        static Point Round(Point point) => (Math.Round(point.X, 2) + 0.0, Math.Round(point.Y, 2) + 0.0);
    }

    [Fact]
    public void At_ForPiecesOfAFormula_CarriesEachToItsNewPlace()
    {
        Piece[] first = [.. "y-c=mx".Select((letter, k) => Words($"{letter}", (k, 2)))];
        Piece[] second = [.. "y=mx+c".Select((letter, k) => Words($"{letter}", (k, 0)))];

        var full = new Morph(first, second).At(first, second, 0.5).Where(it => it.Piece.Opacity == 1 && IsSeen(it));

        // y stays, and =, m and x go two to the left
        Assert.Equal(
            [(0, (0, 1)), (1, (2, 1)), (2, (3, 1)), (3, (4, 1))],
            full.Select(it => (it.To, Box.Around(it.Piece.Extent).Center)));
    }

    [Fact]
    public void Fits_WhenTheyOnlyMove_IsTrueAndOtherwiseNot()
    {
        Piece[] first = [new Disc((0, 0), 1, Glass), Words("ab", (0, 0))];
        Piece[] second = [new Line([(0, 0), (1, 0)], new Stroke(Glass, 1)), Words("c", (0, 0))];
        var morph = new Morph(first, second);

        Assert.True(morph.Fits([new Disc((5, 5), 2, SceneColor.Red), Words("ab", (3, 3))], second));
        Assert.False(morph.Fits([first[0]], second));
        Assert.False(morph.Fits([first[0], Words("abc", (0, 0))], second));
        Assert.False(morph.Fits([first[0], Words("ac", (0, 0))], second));
        Assert.False(morph.Fits(first, [new Line([(0, 0), (1, 0), (2, 0)], new Stroke(Glass, 1)), second[1]]));
        Assert.False(morph.Fits(second, first));
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(1.6)]
    public void At_WhenAnEasingGoesTooFar_StaysSomethingThatCanBeDrawn(double fraction)
    {
        Piece[] all =
        [
            new Disc((0, 0), 1, Glass), new Disc((0, 0), 0.1, SceneColor.Red), Words("ab", (0, 0)),
            Words("abc", (0, 0), scale: 9), new Line([(0, 0), (1, 0)], new Stroke(Glass, 1)),
            new Line([(0, 0), (1, 0)], new Stroke(Glass, 9), 1),
            new Area([(0, 0), (1, 0), (0, 1)], Glass, new Stroke(Glass, 1, 1)),
            new Area([(0, 0), (1, 0), (0, 1)], Glass, null) { Opacity = 0.1 },
        ];

        foreach (var from in all)
        {
            foreach (var to in all)
            {
                foreach (var (_, _, piece) in new Morph([from], [to]).At([from], [to], fraction))
                {
                    Assert.InRange(piece.Opacity, 0, 1);
                    Assert.All(piece.Extent, point => Assert.True(point.IsFinite));
                    var (width, gaps, size) = piece switch
                    {
                        Line line => (line.Stroke.Width, line.Stroke.Gaps, line.HeadSize),
                        Area area => (area.Outline?.Width ?? 0, area.Outline?.Gaps ?? 0, 0),
                        Disc disc => (0, 0, disc.Radius),
                        Silhouette words => (0, 0, words.Place.Scale),
                        _ => throw new InvalidOperationException(),
                    };
                    Assert.True(width >= 0 && gaps is >= 0 and <= 1 && size >= 0);
                }
            }
        }
    }

    private static Piece Between(Piece from, Piece to, double fraction, int at = 0) =>
        new Morph([from], [to]).At([from], [to], fraction).ElementAt(at).Piece;

    private static Silhouette Words(string words, Point at, double scale = 1) =>
        Wording.Of(words, anchor: null).Pieces[0] with { Place = new Similarity(at, 0, scale) };

    private static double OpacityOf(SceneColor? color) => color?.In(Theme.Night).Opacity ?? 0;

    private static bool IsSeen(PieceOnTheWay it) =>
        it.Piece.Opacity > 0 && it.Piece is not Silhouette { Parts.Count: 0 };

    private static string KindOf(PieceOnTheWay it) => it.Piece.GetType().Name;
}
