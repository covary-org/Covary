namespace Covary.Animate.Tests.Saving;

/// <summary>What is refused before anything is drawn or written, with or without ffmpeg.</summary>
public sealed class SaveChecksTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose()
    {
        Assert.Empty(_folder.Names);
        _folder.Dispose();
    }

    [Fact]
    public void Save_WhenAnAnimationWasNeverPlayed_Throws()
    {
        var scene = Second();
        scene.Dot((0, 0)).FadeIn();

        Assert.Throws<InvalidOperationException>(() => scene.Save(_folder["film/"]));
        Assert.Throws<InvalidOperationException>(() => scene.Save(_folder["film.mp4"]));
        scene.Mark("all");
        Assert.Throws<InvalidOperationException>(() => scene.SaveClips(_folder["clips"]));
    }

    [Fact]
    public void Save_WhenAFunctionReadsAVariableThatHasChanged_Throws()
    {
        var scene = new Scene();
        var x = 0.0;
        scene.Add(scene.Live(() => scene.Dot((x, 0))));
        scene.Wait();
        x = 1;

        Assert.Throws<InvalidOperationException>(() => scene.Save(_folder["film/"]));
    }

    [Fact]
    public void Save_WhenNoTimePasses_Throws()
    {
        var scene = new Scene();
        scene.Add(scene.Dot((0, 0)));

        var error = Assert.Throws<InvalidOperationException>(() => scene.Save(_folder["film/"]));

        Assert.Contains("PictureAt", error.Message);
    }

    [Theory]
    [InlineData("film.gif")]
    [InlineData("film")]
    [InlineData("film.mp4.txt")]
    public void Save_WhenTheEndingIsNotKnown_NamesThoseThatAre(string name)
    {
        var error = Assert.Throws<ArgumentException>(() => Second().Save(_folder[name]));

        Assert.Contains(name, error.Message);
        Assert.Contains(".mp4, .webm or .mov", error.Message);
    }

    [Fact]
    public void Save_WhenANumberIsNotPossible_Throws()
    {
        var scene = Second();

        Assert.Throws<ArgumentException>(() => scene.Save(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Save(_folder["film/"], height: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Save(_folder["film/"], framesPerSecond: -1));

        // four pixels of a video share a colour
        Assert.Contains("even", Assert.Throws<ArgumentException>(() => scene.Save(_folder["a.mp4"], 271)).Message);
    }

    [Fact]
    public void Save_WhenThereIsAFolderWithTheNameOfTheVideo_SaysSo()
    {
        Directory.CreateDirectory(_folder["film.mp4"]);

        var error = Assert.Throws<IOException>(() => Second().Save(_folder["film.mp4"]));

        Assert.Contains("film.mp4 is a folder", error.Message);
        Directory.Delete(_folder["film.mp4"]); // throws if anything is in it
    }

    [Fact]
    public void Save_WhenTheFolderOfAVideoIsMissing_NamesIt()
    {
        var error = Assert.Throws<DirectoryNotFoundException>(() => Second().Save(_folder["nowhere/film.mp4"]));

        Assert.Contains("nowhere", error.Message);
    }

    private static Scene Second()
    {
        var scene = new Scene();
        scene.Wait();

        return scene;
    }
}
