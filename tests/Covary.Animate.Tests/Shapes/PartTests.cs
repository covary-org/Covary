using Covary.Animate.Drawing;
using Covary.Animate.Shapes;
using Covary.Animate.Tests.Staging;
using Covary.Numerics.LinearAlgebra;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Shapes;

public class PartTests
{
    // a line of text is 1 high
    private readonly Scene _scene = new(Theme.Night with { TextSize = 1 });
    private readonly Text _sentence;

    public PartTests()
    {
        _sentence = _scene.Text((0, 0), "the quick fox and the dog");
        _scene.Add(_sentence);
    }

    [Fact]
    public void Part_AsLongAsNothingHappensToIt_LooksAsBeforeAlsoInEarlierPictures()
    {
        _scene.Wait();
        var before = _scene.PictureAt(1).ToSvg();

        var quick = _sentence["quick"];

        Assert.Single(_scene.PictureAt(0.5).Pieces); // the script had not taken it then
        Assert.Equal(before, _scene.PictureAt(0.5).ToSvg());
        AssertLooksLike(_scene.At(0.5, Outlines), _scene.At(1, Outlines));
        Assert.Same(quick, _sentence["quick"]);
        Assert.Equal([_sentence], _scene.Shown);
    }

    [Fact]
    public void Part_IsWhereItsWordsAre()
    {
        var (the, quick, dog) = (_sentence["the", 1], _sentence["quick"], _sentence["dog"]);

        // each is as high as the line, and as wide as it would be alone
        foreach (var (part, words) in new[] { (the, "the"), (quick, "quick"), (dog, "dog") })
        {
            var alone = _scene.Text((0, 0), words).Bounds;
            Assert.Equal(alone.Width, part.Bounds.Width, 1e-12);
            Assert.Equal((-0.5, 0.5), (part.Bounds.Bottom, part.Bounds.Top));
            Near.Equal(part.Bounds.Center, part.Center);
        }

        Assert.Equal(_sentence.Bounds.Right, dog.Bounds.Right, 1e-12);
        Assert.True(quick.Bounds.Right < the.Bounds.Left && the.Bounds.Right < dog.Bounds.Left);
    }

    [Fact]
    public void Part_OfASecondLine_IsInThatLine()
    {
        var code = _scene.Text((0, 0), "if (rain)\r\n    stay();", anchor: Side.Left);

        Assert.Equal((-1, 0), (code["stay()"].Bounds.Bottom, code["stay()"].Bounds.Top));

        // and over both it is as high as both
        var copy = _scene.Text((0, 0), "if (rain)\r\n    stay();", anchor: Side.Left);
        Assert.Equal((-1, 1), (copy["rain)\n    stay"].Bounds.Bottom, copy["rain)\n    stay"].Bounds.Top));
    }

    [Fact]
    public void Recolor_OfAPart_LeavesTheRestAndTheRestLeavesIt()
    {
        var (quick, dog) = (_sentence["quick"], _sentence["dog"]);

        _scene.Play(quick.Recolor(Red));
        Assert.Equal((Ink, Red, Ink), (_sentence.Color, quick.Color, dog.Color));

        // one without a colour of its own takes that of the text
        _scene.Play(_sentence.Recolor(Quiet));
        Assert.Equal((Quiet, Red, Quiet), (_sentence.Color, quick.Color, dog.Color));

        // and there and back is back to that, whatever it is
        _scene.Play(dog.Recolor(Blue).With(Easing.ThereAndBack));
        _sentence.Color = Green;
        Assert.Equal(Green, dog.Color);
        Assert.Equal(Blue, _scene.At(2.5, () => dog.Color));
    }

    [Fact]
    public void Part_WhenTheTextMovesTurnsAndGrows_GoesAlongAsALetterWould()
    {
        var other = _scene.Text((0, 0), "the quick fox and the dog");
        _scene.Add(other);
        _ = _sentence["quick"];

        foreach (var text in new[] { _sentence, other })
        {
            _scene.Start(text.MoveBy((1, 2)));
            _scene.Start(text.Rotate(0.7));
            _scene.Start(text.ScaleBy(2));
            _scene.Start(text.Change(t => t.Size = 0.6));
        }

        _scene.Wait(0.4);
        AssertLooksLike(OutlinesOf(other), OutlinesOf(_sentence));
        _scene.Wait(0.6);
        AssertLooksLike(OutlinesOf(other), OutlinesOf(_sentence));
    }

    [Fact]
    public void Part_WhenItMovesWhileTheTextDoes_DoesBoth()
    {
        var quick = _sentence["quick"];
        var before = quick.Center;

        _scene.Play(_sentence.MoveBy((1, 0)), quick.MoveBy((0, 2)), quick.Pulse(), quick.Rotate(1));
        Near.Equal(before + (1, 2), quick.Center);

        _scene.Play(quick.MoveTo((3, 3)));
        Near.Equal((3, 3), quick.Bounds.Center);
        Near.Equal((1, 0), _sentence.Center);
        Assert.Throws<InvalidOperationException>(() => _scene.Play(_sentence.MoveBy((1, 0)), quick.MoveTo((0, 0))));
    }

    [Fact]
    public void MoveTo_WhileTheSizeOfTheTextChanges_EndsAtThePoint()
    {
        var quick = _sentence["quick"];

        _scene.Play(quick.MoveTo((3, 3)), _sentence.Change(t => t.Size = 2));

        Near.Equal((3, 3), quick.Bounds.Center);
    }

    [Fact]
    public void Part_OnAPlaneThatIsStretchedOrBent_StaysInLine()
    {
        var plane = _scene.Plane((-5, 5), (-5, 5));
        var (text, other) = (plane.Text((1, 1), "two words"), plane.Text((1, 1), "two words"));
        var words = text["words"];
        _scene.Add(plane, text, other);

        _scene.Play(plane.Apply(Matrix<double>.From([[2, 1], [0, 1]])));
        AssertLooksLike(OutlinesOf(other), OutlinesOf(text));
        AssertLooksLike(_scene.At(0.3, () => OutlinesOf(other)), _scene.At(0.3, () => OutlinesOf(text)));
        Near.Equal(plane.ToScene(words.Center), words.Bounds.Center);

        _scene.Play(words.MoveTo((2, 0)));
        Near.Equal(plane.ToScene((2, 0)), words.Bounds.Center);
        Assert.Throws<InvalidOperationException>(() => _scene.Play(words.MoveBy((1, 0))));

        _scene.Play(plane.Apply((x, y) => (x, y + 0.1 * x * x)));
        Assert.Equal(other.Bounds.Center.Y, text["two"].Bounds.Center.Y, 1e-12);
    }

    [Fact]
    public void MoveTo_WhileThePlaneIsStretched_EndsAtThePointOfThePlane()
    {
        var plane = _scene.Plane((-5, 5), (-5, 5));
        var text = plane.Text((1, 1), "two words");
        _scene.Add(plane, text);

        _scene.Play(text["words"].MoveTo((2, 2)), plane.Apply(Matrix<double>.From([[2, 1], [0, 1]])));

        Near.Equal(plane.ToScene((2, 2)), text["words"].Bounds.Center);
    }

    [Fact]
    public void FadeOut_OfAPart_LeavesAGapAndItCanComeBack()
    {
        var quick = _sentence["quick"];

        _scene.Play(quick.FadeOut());
        Assert.Single(_scene.PictureAt(1).Pieces);
        Assert.Equal(20 - 5, ((Silhouette)_scene.PictureAt(1).Pieces[0]).Parts.Count);

        _scene.Play(quick.FadeIn());
        _scene.Play(_sentence.FadeOut());
        Assert.Empty(_scene.PictureAt(3).Pieces);
    }

    [Fact]
    public void FadeIn_OfPartsOneByOne_BringsATextInWordByWord()
    {
        var text = _scene.Text((0, 3), "one two");
        var words = new[] { text["one"], text["two"] };

        _scene.Play(Animation.InTurn(words.Select(word => word.FadeIn())));

        Assert.Equal([1, 0.5], _scene.PictureAt(1.5).Pieces.Skip(1).Select(piece => piece.Opacity));
        Assert.Contains(text, _scene.Shown);
        _scene.Play(text.FadeOut());
        Assert.Single(_scene.PictureAt(3).Pieces);
    }

    [Fact]
    public void Draw_OfATextWithParts_GoesFromTheFirstLetterToTheLast()
    {
        // the same lines are drawn at the same time as if nothing had been taken out of it
        foreach (var time in new[] { 0.2, 0.5, 0.8 }) Near.Equal(Draw(null, time), Draw("two", time));

        static Point[] Draw(string? words, double time)
        {
            var scene = new Scene();
            var text = scene.Text((0, 0), "one two three");
            if (words is not null) text[words].Color = Red;
            scene.Play(text.Draw());

            return
            [
                .. scene.PictureAt(time).Pieces.OfType<Line>().SelectMany(line => line.Points)
                    .OrderBy(point => (point.X, point.Y)),
            ];
        }
    }

    [Fact]
    public void Draw_OfOnePartAlone_DoesNotWaitForTheLettersBeforeIt()
    {
        var last = _scene.Text((0, 3), "one two three")["three"];

        _scene.Play(last.Draw());

        Assert.NotEmpty(_scene.PictureAt(0.1).Pieces.OfType<Line>());
    }

    [Fact]
    public void TurnInto_ForAPart_LeavesTheRestOfTheText()
    {
        var circle = _scene.Circle((0, 3), 1);

        _scene.Play(_sentence["fox"].TurnInto(circle));

        Assert.Equal(20 - 3, ((Silhouette)_scene.PictureAt(1).Pieces[0]).Parts.Count);
        Assert.Contains(circle, _scene.Shown);
        Assert.Throws<InvalidOperationException>(() => _scene.Play(_sentence["fox"].Recolor(Red)));
    }

    [Fact]
    public void TurnInto_ForATextWithParts_KeepsEveryLetterOnItsWay()
    {
        _ = _sentence["quick"];
        var next = _scene.Text((0, -3), "the quick fox and the dog");
        next["fox"].Color = Red;

        _scene.Play(_sentence.TurnInto(next));

        // nothing fades, as all of them are in both
        var halfway = _scene.PictureAt(0.5).Pieces.Where(piece => piece.Opacity > 0).Cast<Silhouette>().ToArray();
        Assert.All(halfway, piece => Assert.Equal(1, piece.Opacity));
        Assert.Equal(20, halfway.Sum(piece => piece.Parts.Count));
        Assert.Equal(Red, next["fox"].Color);
    }

    [Fact]
    public void Copy_OfAPart_StandsAlone()
    {
        var quick = _sentence["quick"];
        quick.Color = Red;

        var copy = quick.Copy();
        Near.Equal(quick.Bounds, copy.Bounds);
        _scene.Play(_sentence.FadeOut(), copy.MoveBy((0, 2)));

        var only = Assert.IsType<Silhouette>(Assert.Single(_scene.PictureAt(1).Pieces));
        Assert.Equal(("quick", Red), (only.Words, only.Color));
        _scene.Group(copy, _scene.Dot((0, 0)));
    }

    [Fact]
    public void Draw_OfACopyInAGroup_DoesNotWaitForTheTextThatItWasCopiedFrom()
    {
        // five letters are drawn at once, and none of them has 8 others before it
        var copy = _scene.Text((0, 3), "one two three")["three"].Copy();
        var group = _scene.Group(copy);

        _scene.Play(group.Draw());

        var first = _scene.PictureAt(0.2).Pieces.OfType<Line>().SelectMany(line => line.Points).ToArray();
        Assert.Equal(copy.Bounds.Left, first.Min(point => point.X), 0.1);
    }

    [Fact]
    public void Copy_OfATextWithParts_HasPartsOfItsOwn()
    {
        var quick = _sentence["quick"];
        _scene.Play(quick.MoveBy((0, 1)), quick.Recolor(Red), _sentence.ScaleBy(1.5));

        var copy = _sentence.Copy();
        AssertLooksLike(OutlinesOf(_sentence), OutlinesOf(copy));

        _scene.Play(copy.MoveBy((0, -3)), _sentence.Recolor(Blue));
        Assert.NotSame(quick, copy["quick"]);
        Near.Equal(quick.Center + (0, -3), copy["quick"].Center);
        Assert.Equal((Red, Ink), (copy["quick"].Color, copy.Color));
    }

    [Fact]
    public void Part_CanBeFramedPointedAtAndLabelled()
    {
        var quick = _sentence["quick"];
        var frame = _scene.Rectangle(quick, margin: 0.1);
        var arrow = _scene.Arrow(_scene.Dot((quick.Center.X, 3)), quick);
        quick.Label("fast", Side.Below);
        _scene.Add(frame, arrow);

        _scene.Play(quick.MoveBy((0, -1)), _sentence.MoveBy((1, 0)));

        Near.Equal(quick.Center, frame.Center);
        Assert.Equal(quick.Bounds.Width + 0.2, frame.Width, 1e-12);
        Assert.Equal(quick.Bounds.Top + 0.05, _scene.PictureAt(1).Pieces.OfType<Line>().Single().Points[^1].Y, 1e-2);
    }

    [Fact]
    public void Part_WhenItIsTakenWhileTheTextIsBehindSomething_StaysThere()
    {
        var cover = _scene.Rectangle((0, 0), 20, 2, Blue);
        _scene.Add(cover);
        _sentence["quick"].Color = Red;

        Assert.IsType<Area>(_scene.PictureAt(0).Pieces[^1]);
    }

    [Fact]
    public void Part_InALive_CanBeColouredForEachPicture()
    {
        var k = _scene.Number(0);
        string[] words = ["one", "two"];
        _scene.Remove(_sentence);
        _scene.Add(_scene.Live(() =>
        {
            var text = _scene.Text((0, 0), "one two");
            text[words[(int)Math.Min(1, k)]].Color = Red;

            return text;
        }));
        _scene.Play(k.To(1));

        Assert.Equal(Red, ((Silhouette)_scene.PictureAt(0).Pieces[1]).Color);
        Assert.True(CenterOfRed(0) < CenterOfRed(1));

        double CenterOfRed(double time) =>
            Box.Around(_scene.PictureAt(time).Pieces[1].Extent).Center.X;
    }

    [Fact]
    public void This_WhenTheWordsAreNotThereOrSeveralTimes_SaysSo()
    {
        Assert.Contains(
            "There is no \"slow\" in the Text \"the quick fox and the dog\"",
            Assert.Throws<ArgumentException>(() => _sentence["slow"]).Message);
        Assert.Contains("2 times", Assert.Throws<ArgumentException>(() => _sentence["the"]).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => _sentence["the", 2]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _sentence["the", -1]);
        Assert.Throws<ArgumentException>(() => _sentence[" "]);

        _ = _sentence["quick fox"];
        Assert.Contains(
            "belong to the Part \"quick fox\"",
            Assert.Throws<InvalidOperationException>(() => _sentence["quick"]).Message);
    }

    [Fact]
    public void This_WhileTheTextComesGoesOrChanges_Throws()
    {
        var text = _scene.Text((0, 3), "one two");
        _scene.Start(text.FadeIn());
        Assert.Throws<InvalidOperationException>(() => text["one"]);
        _scene.Wait();

        _scene.Start(text.ChangeTo("two one"));
        Assert.Contains("until 2 s", Assert.Throws<InvalidOperationException>(() => text["one"]).Message);
        _scene.Wait(0.5);
        Assert.Throws<InvalidOperationException>(() => text["one"]);
        _scene.Wait(0.5);
        Assert.True(text["one"].Center.X > 0);
        Assert.Contains(
            "TurnInto", Assert.Throws<InvalidOperationException>(() => _scene.Play(text.ChangeTo("one"))).Message);

        _scene.Remove(text);
        _scene.Start(_sentence.FadeOut().After(1));
        Assert.Throws<InvalidOperationException>(() => _sentence["quick"]);
    }

    [Fact]
    public void Bounds_AtATimeWhenTheTextStillChangedWhatItSays_AreThoseOfTheWords()
    {
        _scene.Play(_sentence.ChangeTo("a slow fox"));
        var slow = _sentence["slow"];

        Assert.Equal(slow.Bounds, _scene.At(0.5, () => slow.Bounds));
    }

    [Fact]
    public void Group_OfAPart_ThrowsAndSaysWhatToGroup() =>
        Assert.Contains(
            "Put the text in the group, or a copy",
            Assert.Throws<ArgumentException>(() => _scene.Group(_sentence["quick"])).Message);

    /// <summary>Where the letters of everything in the picture are.</summary>
    private Point[] Outlines() => OutlinesOf([.. _scene.Everyone()]);

    private static Point[] OutlinesOf(params Drawable[] things) =>
    [
        .. things.SelectMany(thing => thing.PiecesOnScene()).Cast<Silhouette>()
            .SelectMany(text => text.Parts.Select(part => text.Place.Map(part.Offset)))
            .OrderBy(point => Math.Round(point.X, 9)).ThenBy(point => Math.Round(point.Y, 9)),
    ];

    private static void AssertLooksLike(Point[] expected, Point[] actual) => Near.Equal(expected, actual);
}
