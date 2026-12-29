using System.Diagnostics;
using Covary.Animate.Saving;
using static Covary.Animate.SceneColor;

namespace Covary.Animate.Tests.Saving;

/// <summary>Real videos, written by ffmpeg and read back by it. Skipped if it is not installed.</summary>
public sealed class VideoTests : IDisposable
{
    // 10 pixels for each unit
    private const int Width = 160;
    private const int Height = 90;

    private readonly TemporaryFolder _folder = new();
    private readonly string? _ffmpeg = FindFfmpeg();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("film.mp4")]
    [InlineData("film.webm")]
    [InlineData("FILM.MP4")]
    [InlineData("-y it's \"100%03d\" of $HOME.mp4")]
    public void Save_WhenItIsAVideo_HasEveryPictureInItsColors(string name)
    {
        SkipWithoutFfmpeg();
        var scene = Second();

        scene.Save(_folder[name], Height, framesPerSecond: 10);

        // from 0 to 1 second there are 11, with the end
        Assert.Equal([name], _folder.Names);
        var film = Read(name, Width, Height, "rgb24");
        Assert.Equal(11, film.Pictures);
        AssertNear(scene.Theme.Background.ToString(), film.ColorAt(0, 5, 5));
        AssertNear(scene.Theme.Rust.ToString(), film.ColorAt(0, 40, 45));

        // the dot goes from -4 to 4, so it ends on the other side
        AssertNear(scene.Theme.Background.ToString(), film.ColorAt(10, 40, 45));
        AssertNear(scene.Theme.Rust.ToString(), film.ColorAt(10, 120, 45));
    }

    [Fact]
    public void Save_WhenItIsAMov_HasNothingBehindTheShapes()
    {
        SkipWithoutFfmpeg();

        Second().Save(_folder["film.mov"], Height, framesPerSecond: 10);

        var film = Read("film.mov", Width, Height, "rgba");
        Assert.Equal(0, film.OpacityAt(0, 5, 5));
        Assert.Equal(255, film.OpacityAt(0, 40, 45));
        AssertNear(Theme.Night.Rust.ToString(), film.ColorAt(0, 40, 45));
    }

    [Fact]
    public void Save_WhenItIsAVideo_SaysHowItsColorsAreWritten()
    {
        SkipWithoutFfmpeg();
        Second().Save(_folder["film.mp4"], Height, framesPerSecond: 5);

        // told to do nothing with a file, it describes it and complains
        using var process = Process.Start(new ProcessStartInfo(_ffmpeg!, ["-i", _folder["film.mp4"]])
        {
            RedirectStandardError = true,
        })!;
        var description = process.StandardError.ReadToEnd();

        Assert.Contains("h264", description);
        Assert.Contains("yuv420p(tv, bt709", description);
    }

    [Fact]
    public void Save_WhenTheWidthWouldBeOdd_TakesTheNearestEvenOne()
    {
        SkipWithoutFfmpeg();

        // 48 * 16 / 9 is 85.3, which is nearer to 86 than to 84
        Second().Save(_folder["film.mp4"], height: 48, framesPerSecond: 5);

        Assert.Equal(6, Read("film.mp4", 86, 48, "rgb24").Pictures);
    }

    [Fact]
    public void SaveClips_WhenThereAreMarks_WritesAFilmForEachAndTheScript()
    {
        SkipWithoutFfmpeg();
        var scene = new Scene();
        scene.Mark("before", "Nothing yet.");
        scene.Wait(0.5);
        scene.Mark("after");
        scene.Add(scene.Dot((0, 0), Rust, radius: 2));
        scene.Wait(0.4);

        scene.SaveClips(_folder["clips"], Height, framesPerSecond: 10);

        // at the second mark the dot is there, so that moment is not in the first clip
        var before = Read("clips/before.mp4", Width, Height, "rgb24");
        Assert.Equal(5, before.Pictures);
        AssertNear(scene.Theme.Background.ToString(), before.ColorAt(4, 80, 45));
        var after = Read("clips/after.mp4", Width, Height, "rgb24");
        Assert.Equal(5, after.Pictures); // 0.5, 0.6, 0.7, 0.8 and the end
        AssertNear(scene.Theme.Rust.ToString(), after.ColorAt(0, 80, 45));
        Assert.Equal(
            "before.mp4, 0:00.00 to 0:00.50\nNothing yet.\n\nafter.mp4, 0:00.50 to 0:00.90\n",
            File.ReadAllText(_folder["clips/script.txt"]));
    }

    private static Scene Second()
    {
        var scene = new Scene();
        var dot = scene.Dot((-4, 0), Rust, radius: 2);
        scene.Add(dot);
        scene.Play(dot.MoveTo((4, 0)));

        return scene;
    }

    /// <summary>Has ffmpeg take a video apart again, into plain pixels.</summary>
    private Film Read(string name, int width, int height, string pixelFormat)
    {
        var start = new ProcessStartInfo(
            _ffmpeg!,
            ["-loglevel", "error", "-i", $"file:{_folder[name]}", "-f", "rawvideo", "-pix_fmt", pixelFormat, "-"])
        {
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(start)!;
        using var pixels = new MemoryStream();
        process.StandardOutput.BaseStream.CopyTo(pixels);
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);

        return new Film(pixels.ToArray(), width, height, BytesPerPixel: pixelFormat == "rgba" ? 4 : 3);
    }

    // a video keeps colours only nearly
    private static void AssertNear(string expected, (int Red, int Green, int Blue) color)
    {
        var bytes = Convert.FromHexString(expected.AsSpan(1));
        Assert.Equal(bytes[0], color.Red, tolerance: 4);
        Assert.Equal(bytes[1], color.Green, tolerance: 4);
        Assert.Equal(bytes[2], color.Blue, tolerance: 4);
    }

    private void SkipWithoutFfmpeg() => Assert.SkipWhen(_ffmpeg is null, "ffmpeg is not installed on this computer");

    private static string? FindFfmpeg()
    {
        try
        {
            return Ffmpeg.Find(Environment.GetEnvironmentVariable("PATH"));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private sealed record Film(byte[] Pixels, int Width, int Height, int BytesPerPixel)
    {
        public double Pictures => (double)Pixels.Length / (Width * Height * BytesPerPixel);

        public (int Red, int Green, int Blue) ColorAt(int picture, int x, int y)
        {
            var at = PlaceOf(picture, x, y);

            return (Pixels[at], Pixels[at + 1], Pixels[at + 2]);
        }

        public int OpacityAt(int picture, int x, int y) => Pixels[PlaceOf(picture, x, y) + 3];

        private int PlaceOf(int picture, int x, int y) => ((picture * Height + y) * Width + x) * BytesPerPixel;
    }
}
