using Covary.Animate.Shapes;
using Complex = System.Numerics.Complex;

namespace Covary.Animate.Tests.Functions;

/// <summary>A function says the same later as it did while the script ran, or a picture is refused.</summary>
public class FunctionCheckTests
{
    private const string Advice = "Use a Number, or a variable that stays the same";

    private readonly Scene _scene = new();
    private readonly Dot _dot;
    private readonly Plane _plane;

    // when the next animation starts, for those that follow each other
    private int _after;

    public FunctionCheckTests()
    {
        _dot = _scene.Dot((1, 2));
        _plane = _scene.Plane(x: (-2, 2), y: (-2, 2));
        _scene.Add(_dot, _plane);
    }

    /// <summary>Everything that can be given a function, with what it shows made from a value.</summary>
    public static TheoryData<string, string> Functions => new()
    {
        { "Live", "Live that first gave the Dot at (0, 0) gives something else at 1.5 s" },
        { "Text", "Live that first gave the Text \"0\" at (0, 0) gives something else at 1.5 s" },
        { "Label", "Live beside the Dot at (1, 2) that first gave the Text \"0\" gives something else at 1.5 s" },
        { "Color", "Live that first gave the Circle at (0, 0) gives something else at 1.5 s" },
        { "LineWidth", "Live that first gave the Circle at (0, 0) gives something else at 1.5 s" },
        { "Dashes", "Live that first gave the Segment at (1, 0) gives something else at 1.5 s" },
        { "Apply", "function given to Apply of the Plane at (0, 0) gives something else at 1.5 s" },
        { "ApplyComplex", "function given to Apply of the Plane at (0, 0) gives something else at 1.5 s" },
        { "Easing", "easing of Dot.MoveBy gives something else at 1.5 s" },
    };

    [Theory]
    [MemberData(nameof(Functions))]
    public void PictureAt_WhenAVariableHasChangedSince_SaysWhichFunctionAndWhen(string what, string message)
    {
        var value = 0.0;
        _scene.Wait();
        Use(what, () => value);

        value = 1;
        _scene.Wait();

        // every picture is refused, and not only those in which it shows
        foreach (var time in new[] { 0, 1.2, 1.7, 3 })
        {
            var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(time));
            Assert.Contains(message, error.Message);
            Assert.Contains(Advice, error.Message);
        }
    }

    [Fact]
    public void PictureAt_WhenAVariableChangesWhileTheLastStartGoesOn_Throws()
    {
        var (x, size) = (1.0, _scene.Number(1));
        _scene.Add(_scene.Live(() => _scene.Dot((x, 0), radius: size)));

        // any jump may change what the function gives, and rightly so
        size.Value = 2;
        _scene.Start(_dot.MoveBy((1, 0)).Over(5));
        _scene.PictureAt(3);

        x = 3;

        foreach (var time in new[] { 0, 3, 5 })
        {
            var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(time));
            Assert.Contains("gives something else at 2.5 s", error.Message);
        }
    }

    [Fact]
    public void PictureAt_WhenSomethingIsSetAfterTheLastStart_TakesTheNewAnswer()
    {
        var x = _scene.Number(1);
        _scene.Add(_scene.Live(() => _scene.Dot((x, _scene.Shown.Count))));
        _scene.Start(_dot.MoveBy((1, 0)).Over(5));

        x.Value = 2;
        _scene.Add(_scene.Dot((5, 5)));
        _scene.PictureAt(3);

        _scene.Start(_dot.FadeTo(0.5).Over(2));
        _scene.PictureAt(3);
        _scene.Wait(6);
        _scene.PictureAt(6);
    }

    [Fact]
    public void At_WhenPictureAtWouldThrow_DoesTheSame()
    {
        var x = 1.0;
        var live = _scene.Live(() => _scene.Dot((x, 0)));
        _scene.Add(live);
        _scene.Wait();
        Assert.Equal((1, 0), _scene.At(0.5, () => live.Center));

        x = 2;
        var error = Assert.Throws<InvalidOperationException>(() => _scene.At(0.5, () => live.Center));
        Assert.Contains(Advice, error.Message);
        x = 1;
        Assert.Equal((1, 0), _scene.At(0.5, () => live.Center));
    }

    [Fact]
    public void Live_WhenTheVariableOfALoopIsSharedAndSomethingIsSetAfterIt_Throws()
    {
        for (var k = 0; k < 3; k++) _scene.Add(_scene.Live(() => _scene.Dot((k, 0))));

        // what is set may change what a function gives, so they are asked again before that
        var error = Assert.Throws<InvalidOperationException>(() => _dot.Center = (0, 0));
        Assert.Contains("Live that first gave the Dot at (0, 0) gives something else at 0 s", error.Message);
        Assert.Throws<InvalidOperationException>(() => _scene.Play(_dot.MoveTo((0, 0)).Over(0)));

        var other = new Scene();
        var dot = other.Dot((1, 2));
        for (var k = 0; k < 3; k++)
        {
            var own = k;
            other.Add(other.Live(() => other.Dot((own, dot.Center.Y))));
        }

        dot.Center = (0, 0);
        other.Wait();
        Assert.Equal(3, other.PictureAt(1).Pieces.Count);
    }

    [Theory]
    [MemberData(nameof(Functions))]
    public void PictureAt_WhenOnlyNumbersChange_IsGiven(string what, string message)
    {
        Assert.NotEmpty(message);
        var value = _scene.Number(0);
        _scene.Wait();
        Use(what, () => value);

        // jumps, changes that go on during a step, and changes in the middle of nowhere
        value.Value = 1;
        value.Value = 0.5;
        _scene.Start(value.To(3).Over(1.5));
        _scene.Wait();
        _scene.Wait();
        value.Value = 7;
        _scene.Wait();

        for (var time = 0.0; time <= 4; time += 0.25) _scene.PictureAt(time);
    }

    [Theory]
    [MemberData(nameof(Functions))]
    public void Wait_WhenTheVariableOfALoopIsSharedByAll_Throws(string what, string message)
    {
        // each of them reads the same k, which is 3 by the time that anything is drawn
        for (var k = 0; k < 3; k++) Use(what, () => k, atOnce: true);

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0));
        Assert.Contains(message.Replace("1.5 s", "0 s"), error.Message);
        Assert.Throws<InvalidOperationException>(() => _scene.Wait());
    }

    [Fact]
    public void PictureAt_WhenTheVariableChangesAfterAPicture_ThrowsForThatStep()
    {
        var value = 0.0;
        _scene.Add(_scene.Live(() => _scene.Dot((value, 0))));
        _scene.Wait();
        _scene.PictureAt(0.5);

        value = 1;

        Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0.5));
        value = 0;
        _scene.PictureAt(0.5);
    }

    [Theory]
    [InlineData("Live")]
    [InlineData("Plane")]
    public void PictureAt_WhenOnlyAnArrowToItIsThere_StillChecksTheFunction(string what)
    {
        var value = 0.0;
        var plane = _scene.Plane(x: (0, 1), y: (0, 1));
        Drawable target = what == "Live" ? _scene.Live(() => _scene.Dot((value, 0))) : plane.Dot((0, 0));
        _scene.Add(_scene.Arrow(_dot, target));
        if (what == "Plane")
        {
            _scene.Add(plane);
            _scene.Play(plane.Apply((x, y) => (x + value, y)));
            _scene.Remove(plane);
        }

        // the function gave something else only while neither was on the scene
        _scene.Wait();
        value = 1;
        _scene.Wait();
        value = 0;

        var error = Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(_scene.Time - 0.5));
        Assert.Contains(Advice, error.Message);
    }

    [Fact]
    public void PictureAt_WhenASecondApplyReadsAVariable_AsksItWhereTheFirstHasTakenThePlane()
    {
        // the plane is 1 wide, and only 10 further on does the variable matter
        var value = 0.0;
        var plane = _scene.Plane(x: (0, 1), y: (0, 1));
        _scene.Add(plane);
        _scene.Play(plane.Apply((x, y) => (x + 10, y)));
        _scene.Play(plane.Apply((x, y) => (x > 5 ? x + value : x, y)));

        value = 1;

        Assert.Contains(Advice, Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(1.5)).Message);
    }

    [Fact]
    public void Wait_WhenAFunctionDrawsRandomNumbers_Throws()
    {
        var random = new Random(1);
        _scene.Add(_scene.Live(() => _scene.Dot((random.NextDouble(), 0))));
        Assert.Contains("a random number", Assert.Throws<InvalidOperationException>(() => _scene.Wait()).Message);

        // drawn before, they stay
        var other = new Scene();
        Point[] places = [.. Enumerable.Range(0, 5).Select(_ => new Point(random.NextDouble(), 0))];
        other.Add(other.Live(() => other.Group(places.Select(place => other.Dot(place)))));
        other.Wait();
        other.PictureAt(0.5);
    }

    [Fact]
    public void PictureAt_WhenTheFunctionReadsTimeOrThingsInTheFilm_IsGiven()
    {
        var count = _scene.Text((0, 3), () => $"{_scene.Shown.Count}");
        var follower = _scene.Live(() => _scene.Segment((0, 0), _dot.Center, _dot.Color));
        var clock = _scene.Live(() => _scene.Dot(Point.Polar(1, _scene.Time)));
        _scene.Add(count, follower, clock);
        _scene.Add(_scene.Dot((3, 3)));
        _dot.Center = (4, 4);

        _scene.Play(_dot.MoveBy((1, 1)), _dot.Recolor(SceneColor.Red), _plane.FadeOut());
        _dot.Color = SceneColor.Blue;
        _scene.Remove(_dot);
        _scene.Wait();

        for (var time = 0.0; time <= 2; time += 0.25) _scene.PictureAt(time);
    }

    [Fact]
    public void Wait_WhenTheSceneChangesAtTheMomentAFunctionIsAdded_IsNotItsFault()
    {
        var x = _scene.Number(0);
        _scene.Add(_scene.Live(() => _scene.Dot((x, _scene.Shown.Count))));
        _scene.Add(_scene.Dot((3, 3)));
        _scene.Wait();

        // a change that takes no time is one at this moment as well
        _scene.Add(_scene.Live(() => _scene.Dot((x, 0))));
        _scene.Play(x.To(3).Over(0));
        _scene.Wait();

        _scene.PictureAt(0);
        _scene.PictureAt(1);
    }

    [Fact]
    public void PictureAt_WhenTheVariableChangesWhileNothingNeedsIt_IsGiven()
    {
        var value = 0.0;
        var live = _scene.Live(() => _scene.Dot((value, 0)));
        _scene.Wait();
        value = 1;
        _scene.Play(live.FadeIn());
        _scene.Play(live.FadeOut());
        value = 2;
        _scene.Wait();

        // it was 1 for as long as it was on the scene, but it is asked with 2 now
        Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(2));
        value = 1;
        _scene.PictureAt(2);
    }

    [Theory]
    [InlineData(1e-12, true)]
    [InlineData(1e-8, false)]
    public void PictureAt_WhenAnswersDifferByLessThanAnybodyCouldSee_IsGiven(double difference, bool isTheSame)
    {
        var value = 1.0;
        _scene.Add(_scene.Live(() => _scene.Dot((value, 0))));
        _scene.Wait();

        value += difference;

        if (isTheSame) _scene.PictureAt(0.5);
        else Assert.Throws<InvalidOperationException>(() => _scene.PictureAt(0.5));
    }

    [Fact]
    public void Play_WhenAnEasingOrAPlaneNeedsItself_Throws()
    {
        var easing = _dot.MoveBy((1, 0)).With(t => t is 0 or 1 ? t : t * _dot.Center.X);
        AssertNeedsItself("easing of Dot.MoveBy needs its own answer", () => _scene.Play(easing));

        var apply = _plane.Apply((x, y) => (x + _plane.ToScene((0, 0)).X, y));
        AssertNeedsItself("Apply of the Plane at (0, 0) needs its own answer", () => _scene.Play(apply));

        static void AssertNeedsItself(string message, Action play) =>
            Assert.Contains(message, Assert.Throws<InvalidOperationException>(play).Message);
    }

    private void Use(string what, Func<double> value, bool atOnce = false)
    {
        Animation? animation = null;
        switch (what)
        {
            case "Live":
                _scene.Add(_scene.Live(() => _scene.Dot((value(), 0))));
                break;
            case "Text":
                _scene.Add(_scene.Text((0, 0), () => $"{value():F0}"));
                break;
            case "Label":
                _dot.Label(() => $"{value():F0}");
                break;
            case "Color":
                _scene.Add(_scene.Live(() => _scene.Circle((0, 0), 1, SceneColor.Blue.WithOpacity(1 / (1 + value())))));
                break;
            case "LineWidth":
                _scene.Add(_scene.Live(() => _scene.Circle((0, 0), 1, lineWidth: 1 + value())));
                break;
            case "Dashes":
                _scene.Add(_scene.Live(() => _scene.Segment((0, 0), (2, 0), dashed: value() > 0)));
                break;
            case "Apply":
                animation = _plane.Apply((x, y) => (x + value(), y));
                break;
            case "ApplyComplex":
                animation = _plane.Apply((Complex z) => z * (1 + value()));
                break;
            case "Easing":
                animation = _dot.MoveBy((1, 0)).With(t => Math.Pow(t, 1 + value()));
                break;
        }

        // in a loop they follow each other, as one plane or one dot cannot do two things at once
        if (animation is not null) _scene.Start(atOnce ? animation.After(_after++) : animation);
        else _after++;
        if (!atOnce) _scene.Wait();
    }
}
