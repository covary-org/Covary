using Covary.Animate.Saving;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Saving;

public sealed class PictureFolderTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Save_WhenThePathEndsInASlash_WritesAPictureForEachFrameAndTheEnd()
    {
        var scene = MovingDot();

        scene.Save(_folder["film/"], height: 18, framesPerSecond: 4);

        // at 0, 0.25, 0.5, 0.75 and 1
        Assert.Equal(
            [.. Enumerable.Range(0, 5).Select(k => $"picture-0000{k}.png")],
            Directory.GetFiles(_folder["film"]).Select(Path.GetFileName).Order());
        for (var k = 0; k < 5; k++)
        {
            Assert.Equal(
                scene.PictureAt(k / 4.0, 18).ToPng(), File.ReadAllBytes(_folder[$"film/picture-0000{k}.png"]));
        }
    }

    [Fact]
    public void Save_WhenTheEndIsBetweenTwoFrames_StillHasThePictureOfTheEnd()
    {
        var scene = MovingDot(seconds: 0.6);

        scene.Save(_folder["film/"], height: 18, framesPerSecond: 4);

        // at 0, 0.25, 0.5 and 0.6
        Assert.Equal(4, Directory.GetFiles(_folder["film"]).Length);
        Assert.Equal(scene.PictureAt(0.6, 18).ToPng(), File.ReadAllBytes(_folder["film/picture-00003.png"]));
    }

    [Fact]
    public void Save_WhenItIsSavedTwiceOnOneCoreAndOnMany_WritesTheSameBytes()
    {
        Write("one", MovingDot(), atOnce: 1);
        Write("many", MovingDot(), atOnce: 8);
        Write("again", MovingDot(), atOnce: 8);

        Assert.Equal(13, Directory.GetFiles(_folder["one"]).Length);
        foreach (var file in Directory.GetFiles(_folder["one"]).Select(Path.GetFileName))
        {
            var bytes = File.ReadAllBytes(_folder[$"one/{file}"]);
            Assert.Equal(bytes, File.ReadAllBytes(_folder[$"many/{file}"]));
            Assert.Equal(bytes, File.ReadAllBytes(_folder[$"again/{file}"]));
        }

        void Write(string name, Scene scene, int atOnce)
        {
            var writer = new FilmWriter(scene, height: 18, framesPerSecond: 12) { AtOnce = atOnce };
            writer.WritePictures(_folder[name], [.. writer.TimesUntilEnd(default)]);
        }
    }

    [Fact]
    public void Save_WhenAFilmIsThereAlready_ReplacesItsPicturesAndNothingElse()
    {
        File.WriteAllText(_folder["picture-00099.png"], "from a longer film");
        File.WriteAllText(_folder["picture-of-me.png"], "not from a film");

        MovingDot().Save(_folder.Path + "/", height: 18, framesPerSecond: 1);

        Assert.Equal(["picture-00000.png", "picture-00001.png", "picture-of-me.png"], _folder.Names);
    }

    [Fact]
    public void Save_WhenAPictureFails_LeavesTheFolderAsItWas()
    {
        File.WriteAllText(_folder["picture-00099.png"], "from another film");
        var scene = new Scene();

        // in the middle of the only step there is no fault, so it is found by the picture at 0.75
        scene.Add(scene.Live(() => scene.Time is > 0.7 and < 0.8
            ? throw new FormatException("no such dot")
            : scene.Dot((0, 0))));
        scene.Wait();

        var error = Assert.Throws<FormatException>(
            () => scene.Save(_folder.Path + "/", height: 18, framesPerSecond: 4));

        Assert.Equal("no such dot", error.Message);
        Assert.Equal(["picture-00099.png"], _folder.Names);
        Assert.Throws<FormatException>(() => scene.Save(_folder["new/"], height: 18, framesPerSecond: 4));
        Assert.Equal(["picture-00099.png"], _folder.Names);
    }

    [Fact]
    public void Save_WhenAnotherFilmGoesIntoTheSameNewFolderMeanwhile_LeavesThatAlone()
    {
        // it is asked once before there is a folder, and after that while the pictures are drawn side by side
        var isWritten = 0;
        var scene = new Scene();
        scene.Add(scene.Live(() =>
        {
            if (!Directory.Exists(_folder["film"])) return scene.Dot((0, 0));

            if (Interlocked.Exchange(ref isWritten, 1) == 0)
                File.WriteAllText(_folder["film/picture-of-me.png"], "not from a film");
            throw new FormatException("no such dot");
        }));
        scene.Wait();

        Assert.Throws<FormatException>(() => scene.Save(_folder["film/"], height: 18, framesPerSecond: 4));

        Assert.Equal(
            ["picture-of-me.png"], Directory.GetFileSystemEntries(_folder["film"]).Select(Path.GetFileName));
    }

    private static Scene MovingDot(double seconds = 1)
    {
        var scene = new Scene();
        var x = scene.Number(-4);
        var dot = scene.Dot((0, 0), Rust, radius: 1).Bind(it => it.Center = (x, 0));
        scene.Add(dot, scene.Text((0, 2), () => $"{x:F2}"));
        scene.Play(x.To(4).Over(seconds));

        return scene;
    }
}
