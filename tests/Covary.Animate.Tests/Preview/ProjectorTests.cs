using System.Globalization;
using System.Text;
using System.Text.Json;
using Covary.Animate.Preview;

namespace Covary.Animate.Tests.Preview;

/// <summary>What the page in the browser gets, with no server and no browser.</summary>
public class ProjectorTests
{
    private const string Host = "127.0.0.1:20123";

    private readonly Scene _scene = new(Theme.Paper);
    private readonly Projector _projector;

    public ProjectorTests()
    {
        var dot = _scene.Dot((1, 2));
        _scene.Mark("dot", "Here's a dot, and 1 < 2.");
        _scene.Play(dot.FadeIn());
        _scene.Wait();
        _scene.Mark("closer");
        _scene.Start(_scene.Camera.ZoomTo((1, 2), width: 8));
        _projector = new Projector(Host, new SourceFile(path: null), _scene);
    }

    [Fact]
    public void AnswerTo_ForThePage_GivesOneThatAsksNoOtherServer()
    {
        var page = Ask("/");

        Assert.Equal((200, "text/html"), (page.Status, page.ContentType));
        Assert.StartsWith("<!DOCTYPE html>", page.Text);
        Assert.DoesNotContain("://", page.Text);

        var head = Encoding.UTF8.GetString(page.ToBytes()).Split("\r\n\r\n")[0];
        Assert.Contains("default-src 'none'; connect-src 'self';", head);
        Assert.Contains("frame-ancestors 'none'\r\n", head + "\r\n");
        Assert.Contains("\r\nCross-Origin-Resource-Policy: same-origin\r\n", head);

        // the address stays the same when the program starts again with a newer page
        Assert.Contains("\r\nCache-Control: no-store\r\n", head);
    }

    [Fact]
    public void AnswerTo_ForTheFilm_SaysWhatThePageHasToKnow()
    {
        var answer = Ask("/film");
        var film = JsonDocument.Parse(answer.Text).RootElement;

        Assert.Equal((200, "application/json"), (answer.Status, answer.ContentType));

        // the zoom was started and not waited for, and the film goes on until it is over
        Assert.Equal(3, film.GetProperty("end").GetDouble());
        Assert.Equal((16, 9), (film.GetProperty("width").GetInt32(), film.GetProperty("height").GetInt32()));
        Assert.Equal("#fffcf6", film.GetProperty("colors").GetProperty("background").GetString());
        Assert.Null(film.GetProperty("waiting").GetString());
        Assert.Equal(
            [("dot", 0, "Here's a dot, and 1 < 2."), ("closer", 2, null)],
            film.GetProperty("marks").EnumerateArray().Select(mark => (
                mark.GetProperty("name").GetString(),
                mark.GetProperty("time").GetInt32(),
                mark.GetProperty("narration").GetString())));
    }

    [Fact]
    public void AnswerTo_ForAPicture_GivesThatTimeAndWhereTheCameraIs()
    {
        foreach (var time in new[] { 0, 0.5, 2.5, 3 })
        {
            var answer = AskForPicture(time);

            Assert.Equal((200, "image/svg+xml"), (answer.Status, answer.ContentType));
            Assert.Equal(_scene.PictureAt(time).ToSvg(), answer.Text);
        }

        // a zoom starts and stops gently, so in the middle it is half way
        Assert.Equal(((0, 0), 16), AskForPicture(0).Camera);
        Assert.Equal(((0.5, 1), 12), AskForPicture(2.5).Camera);
        Assert.Equal(((1, 2), 8), AskForPicture(3).Camera);
    }

    [Fact]
    public void AnswerTo_WhenTheComputerWritesNumbersWithAComma_StillUsesPoints()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var head = Encoding.UTF8.GetString(AskForPicture(2.5).ToBytes()).Split("\r\n\r\n")[0];

            Assert.Contains("\r\nCamera: 0.5 1 12\r\n", head);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("evil.example")]
    [InlineData("evil.example:20123")]
    [InlineData("127.0.0.1:20124")]
    [InlineData("127.0.0.1")]
    [InlineData(null)]
    public void AnswerTo_WhenTheBrowserWentToAnotherName_GivesNothing(string? host)
    {
        foreach (var target in new[] { "/", "/film", $"/picture/{FindId()}/1" })
        {
            var answer = _projector.AnswerTo(new Request("GET", target, host));

            Assert.Equal(403, answer.Status);
            Assert.Equal($"The preview is at http://{Host}/", answer.Text);
        }
    }

    [Theory]
    [InlineData("/film/", 404)]
    [InlineData("/../film.cs", 404)]
    [InlineData("film", 404)]
    [InlineData("/picture/ID", 404)]
    [InlineData("/picture/ID/1", 200)]
    [InlineData("/picture/other/1", 410)]
    [InlineData("/picture/ID/one", 400)]
    [InlineData("/picture/ID/3.01", 500)]
    [InlineData("/picture/ID/-1", 500)]
    [InlineData("/picture/ID/NaN", 500)]
    public void AnswerTo_ForOtherPaths_SaysWhatIsWrong(string target, int status)
    {
        var answer = Ask(target.Replace("ID", FindId()));

        Assert.Equal(status, answer.Status);
        Assert.Equal(status != 200, answer.IsRefusal);
        Assert.Equal(status != 200, Encoding.UTF8.GetString(answer.ToBytes()).Contains("\r\nConnection: close\r\n"));
    }

    [Fact]
    public void AnswerTo_WhenItIsNotToRead_Refuses() =>
        Assert.Equal(405, _projector.AnswerTo(new Request("POST", "/film", Host)).Status);

    [Fact]
    public void AnswerTo_WhenAFunctionThrowsLater_GivesItsMessage()
    {
        // an easing that takes the radius below 0 on its way
        var scene = new Scene();
        var circle = scene.Circle((0, 0), 1);
        scene.Add(circle);
        scene.Play(circle.Change(it => it.Radius = 2).With(t => t - 8 * t * (1 - t)));
        _projector.Show(scene);

        Assert.Equal(200, AskForPicture(0).Status);
        var answer = AskForPicture(0.5);

        Assert.Equal(500, answer.Status);
        Assert.Contains("Radius", answer.Text);
    }

    [Fact]
    public void Show_WhenThereIsAnotherFilm_GivesNoPictureOfTheOldOne()
    {
        var old = FindId();
        _projector.Show(new Scene());

        Assert.NotEqual(old, FindId());
        Assert.Equal(410, Ask($"/picture/{old}/0").Status);
        Assert.Equal(200, AskForPicture(0).Status);
        Assert.Equal(500, AskForPicture(1).Status);
    }

    [Fact]
    public void Report_WhenTheScriptFails_KeepsTheFilmAndSaysWhy()
    {
        var film = FindId();
        _projector.Report("It has stopped: no");

        Assert.Equal(film, FindId());
        Assert.Equal("It has stopped: no", FindProperty("waiting"));
        Assert.Equal(200, AskForPicture(1).Status);

        _projector.Show(_scene);
        Assert.Null(FindProperty("waiting"));
    }

    [Fact]
    public void AnswerTo_WhenTheScriptWasSavedAndHasNotRun_SaysSo()
    {
        var path = Path.GetTempFileName();
        try
        {
            var projector = new Projector(Host, new SourceFile(path), _scene);
            File.WriteAllText(path, "scene.Wait(;");

            var film = projector.AnswerTo(new Request("GET", "/film", Host)).Text;

            Assert.Contains("\"waiting\":\"It has changed, and this is the film from before\"", film);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void OpenUnlessAsked_WhenAPageAsksAndNotAStranger_OpensNoOther()
    {
        _projector.AnswerTo(new Request("GET", "/film", "evil.example"));
        Assert.False(_projector.IsAskedWithin(TimeSpan.Zero));

        Assert.Throws<NotSupportedException>(OpenPage);

        Ask("/film");
        Assert.True(_projector.IsAskedWithin(TimeSpan.Zero));
        OpenPage(); // no other one, or NoBrowser would throw

        void OpenPage() => Screening.OpenUnlessAsked(_projector, $"http://{Host}/", TimeSpan.Zero);
    }

    private Answer Ask(string target) => _projector.AnswerTo(new Request("GET", target, Host));

    private Answer AskForPicture(double time) =>
        Ask(string.Create(CultureInfo.InvariantCulture, $"/picture/{FindId()}/{time}"));

    private string FindId() => FindProperty("id")!;

    private string? FindProperty(string name) =>
        JsonDocument.Parse(Ask("/film").Text).RootElement.GetProperty(name).GetString();
}
