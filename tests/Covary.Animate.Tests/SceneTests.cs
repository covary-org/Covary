namespace Covary.Animate.Tests;

public class SceneTests
{
    private readonly Scene _scene = new();

    [Fact]
    public void Constructor_WhenNothingIsSaid_IsSixteenByNineAtNight()
    {
        Assert.Equal((16, 9), (_scene.Width, _scene.Height));
        Assert.Equal(Theme.Night, _scene.Theme);
        Assert.Equal(0, _scene.Time);
        Assert.Empty(_scene.Shown);
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(16, -1)]
    [InlineData(double.NaN, 9)]
    public void Constructor_WhenASizeIsNotAboveZero_Throws(double width, double height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Scene(width: width, height: height));

    [Fact]
    public void Play_WhenAnimationsDiffer_GoesOnWhenTheLongestIsOver()
    {
        var (a, b) = (_scene.Dot((0, 0)), _scene.Dot((1, 0)));

        _scene.Play(a.FadeIn(), b.FadeIn().Over(2).After(0.5));

        Assert.Equal(2.5, _scene.Time);
    }

    [Fact]
    public void Start_WhenTheScriptGoesOn_LetsBothHappenAtOnce()
    {
        var (a, b) = (_scene.Dot((0, 0)), _scene.Dot((0, 1)));
        _scene.Add(a, b);

        var slow = _scene.Start(a.MoveTo((4, 0)).Over(4).With(Easing.Linear));
        Assert.Equal(0, _scene.Time);
        _scene.Play(b.MoveTo((1, 1)));
        Assert.Equal((1, 0), a.Center);
        _scene.WaitFor(slow);

        Assert.Equal(4, _scene.Time);
        Assert.Equal((4, 0), a.Center);
    }

    [Fact]
    public void WaitFor_WhenItIsOverAlready_LetsNoTimePass()
    {
        var dot = _scene.Dot((0, 0));
        var arrival = _scene.Start(dot.FadeIn());
        _scene.Wait(3);

        _scene.WaitFor(arrival);

        Assert.Equal(3, _scene.Time);
    }

    [Fact]
    public void WaitFor_WhenItWasNeverStarted_NamesIt()
    {
        var error = Assert.Throws<InvalidOperationException>(() => _scene.WaitFor(_scene.Dot((0, 0)).FadeIn()));

        Assert.Contains("Dot.FadeIn was never started", error.Message);
    }

    [Theory]
    [InlineData(-1e-6)]
    [InlineData(-3)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Wait_WhenTheTimeIsNegativeOrNotFinite_Throws(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Wait(seconds));
        _scene.Wait(0);
        Assert.Equal(0, _scene.Time);
    }

    [Fact]
    public void Mark_WhenTheScriptHasGotToATime_NamesThatTime()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Mark("start");
        _scene.Start(dot.FadeIn().Over(3));
        _scene.Wait(1.5);
        _scene.Mark("a-dot", "Here's a dot.");

        // not where the fade ends, which is later than the script has got
        Assert.Equal(
            [("start", 0, null), ("a-dot", 1.5, "Here's a dot.")],
            _scene.Marks.Select(mark => (mark.Name, mark.Time.Seconds, mark.Narration)));
        Assert.Equal(3, _scene.End.Seconds);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData(" ", "empty")]
    [InlineData("start", "mark start already, at 2 s")]
    public void Mark_WhenTheNameIsEmptyOrTaken_Throws(string name, string message)
    {
        _scene.Wait(2);
        _scene.Mark("start");

        var error = Assert.Throws<ArgumentException>(() => _scene.Mark(name));

        Assert.Contains(message, error.Message);
        _scene.Mark("Start");
        Assert.Equal(["start", "Start"], _scene.Marks.Select(mark => mark.Name));
    }

    [Fact]
    public void At_WhenAskedInAnyOrder_ReadsTheValueOfThatTime()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        _scene.Play(dot.MoveTo((2, 4)).Over(2).With(Easing.Linear));

        Assert.Equal((2, 4), _scene.At(2, () => dot.Center));
        Assert.Equal((0.5, 1), _scene.At(0.5, () => dot.Center));
        Assert.Equal(1.5, _scene.At(1.5, () => _scene.Time));
        Assert.Equal((2, 4), dot.Center);
    }

    [Fact]
    public void At_WhenAnAnimationIsNotPlayedYet_ThrowsOnlyForATimeThatItCanChange()
    {
        var (dot, other) = (_scene.Dot((3, 0)), _scene.Dot((0, 0)));
        _scene.Add(dot);

        // both animations are made before Play is called, and At is asked in between
        _scene.Play(other.FadeIn(), dot.MoveTo(_scene.At(0, () => dot.Center) + (2, 0)));
        Assert.Equal((5, 0), dot.Center);

        _scene.Start(other.MoveBy((0, 1)).Over(3));
        var forgotten = dot.MoveBy((1, 0));
        Assert.Equal((5, 0), _scene.At(1, () => dot.Center));
        var error = Assert.Throws<InvalidOperationException>(() => _scene.At(1.5, () => dot.Center));
        Assert.Contains("Dot.MoveBy was made and never played", error.Message);

        _scene.Start(forgotten.With(Easing.Linear));
        Assert.Equal((5.5, 0), _scene.At(1.5, () => dot.Center));
    }

    [Fact]
    public void AtAndPictureAt_WhenTheTimeIsOutsideTheFilm_Throw()
    {
        // started, and not waited for, so the film is longer than the script has got
        var dot = _scene.Dot((0, 0));
        _scene.Start(dot.FadeIn().Over(2));
        Assert.Equal(2, _scene.At(2, () => _scene.Time));
        _scene.PictureAt(0);
        _scene.PictureAt(2);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => _scene.At(2.001, () => 0));
        Assert.Contains("ends at 2 s", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.PictureAt(-0.001));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.PictureAt(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.PictureAt(1, height: 0));
    }

    [Fact]
    public void Shown_WhenThingsHaveLayers_IsInTheOrderOfDrawing()
    {
        var (a, b, c) = (_scene.Dot((0, 0)), _scene.Dot((1, 0)), _scene.Dot((2, 0)));
        _scene.Add(c, a, b);
        Assert.Equal([c, a, b], _scene.Shown);

        _scene.Wait();
        c.Layer = 1;
        a.Layer = -1;

        Assert.Equal([a, b, c], _scene.Shown);
        Assert.Equal([c, a, b], _scene.At(0.5, () => _scene.Shown));
    }

    [Fact]
    public void Shown_WhenSomethingComesBack_HasItOnTopFromThenOn()
    {
        var (a, b) = (_scene.Dot((0, 0)), _scene.Dot((1, 0)));
        _scene.Add(a, b);
        _scene.Wait();
        _scene.Remove(a);
        Assert.Equal([b], _scene.Shown);
        _scene.Wait();
        _scene.Add(a);

        Assert.Equal([b, a], _scene.Shown);
        Assert.Equal([a, b], _scene.At(0, () => _scene.Shown));
    }

    [Fact]
    public void Shown_WhenSeveralComeInOnePlay_HasThemAsTheyWereWritten()
    {
        // the second is over first, which must not put it below
        var (disc, arrow) = (_scene.Circle((0, 0), 1), _scene.Arrow((1, 0)));

        _scene.Play(disc.Draw().Over(3), arrow.Grow());

        Assert.Equal([disc, arrow], _scene.Shown);
    }

    [Theory]
    [InlineData(1.000001e9)]
    [InlineData(1e13)]
    [InlineData(1e300)]
    public void Times_WhenTheyAreFarTooLong_SayHowLongAFilmCanBe(double seconds)
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        Action[] calls =
        [
            () => _scene.Wait(seconds),
            () => _scene.Play(dot.MoveBy((1, 0)).Over(seconds)),
            () => _scene.Play(dot.MoveBy((1, 0)).After(seconds)),
            () => _scene.Play(Animation.Staggered(seconds, dot.MoveBy((1, 0)), dot.Pulse())),
        ];
        foreach (var call in calls)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(call);
            Assert.Contains("A film can go on until 1000000000 s", error.Message);
        }

        var scene = new Scene();
        scene.Wait(2);
        var late = Assert.Throws<ArgumentOutOfRangeException>(() => scene.PictureAt(seconds));
        Assert.Contains("The film ends at 2 s", late.Message);
    }

    [Fact]
    public void Wait_ForThirtyYears_StillKnowsEachMicrosecond()
    {
        _scene.Wait(1e9 - 1);
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        _scene.Play(dot.MoveBy((1, 0)).With(Easing.Linear));

        Assert.Equal(0.000001, _scene.At(1e9 - 0.999999, () => dot.Center.X), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.Wait(0.000001));
        Assert.Throws<ArgumentOutOfRangeException>(() => _scene.At(1e300, () => 0));
    }

    [Fact]
    public void PictureAt_WhenAnAnimationWasForgotten_NamesIt()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        var forgotten = dot.MoveTo((1, 0)).Over(2);

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0));
        Assert.Contains("Dot.MoveTo was made and never played", error.Message);

        _scene.Play(forgotten);
        Assert.Single(_scene.PictureAt(0).Pieces);
    }

    [Fact]
    public void CheckBeforePreview_WhenThereWouldBeNoPicture_ThrowsAsPictureAtDoes()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        _scene.CheckBeforePreview();
        var move = dot.MoveTo((1, 0));

        var error = Assert.Throws<InvalidOperationException>(_scene.CheckBeforePreview);
        Assert.Contains("Dot.MoveTo was made and never played", error.Message);

        _scene.Play(move);
        _scene.CheckBeforePreview();
    }

    [Fact]
    public void PictureAt_WhenTheScriptGoesOnAfterwards_NeverChanges()
    {
        var dot = _scene.Dot((0, 0));
        _scene.Add(dot);
        var picture = _scene.PictureAt(0);
        var svg = picture.ToSvg();

        dot.Center = (3, 3);

        Assert.Equal(svg, picture.ToSvg());
        Assert.NotEqual(svg, _scene.PictureAt(0).ToSvg());
    }

    [Fact]
    public void AddPlayStartWaitAndSetting_InsideAFunctionThatDraws_Throw()
    {
        var (dot, other) = (_scene.Dot((0, 0)), _scene.Dot((1, 0)));
        _scene.Add(dot);
        var move = dot.MoveTo((1, 1));

        Action[] changes =
        [
            () => _scene.Add(other),
            () => _scene.Remove(dot),
            () => _scene.Play(move),
            () => _scene.Start(move),
            () => _scene.Wait(),
            () => dot.Opacity = 0.5,
            () => dot.FadeOut(),
        ];

        foreach (var change in changes)
        {
            Assert.Throws<InvalidOperationException>(() => _scene.At(0, () =>
            {
                change();

                return 0;
            }));
        }

        Assert.Equal([dot], _scene.Shown);
        Assert.Equal(1, dot.Opacity);
    }

    [Fact]
    public void AddAndPlay_WhenTheThingIsFromAnotherScene_Throw()
    {
        var stranger = new Scene().Dot((1, 2));

        var error = Assert.Throws<ArgumentException>(() => _scene.Add(stranger));
        Assert.Contains("The Dot at (1, 2) belongs to another scene", error.Message);
        Assert.Throws<InvalidOperationException>(() => _scene.Play(stranger.FadeIn()));
    }
}
