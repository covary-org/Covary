using System.Diagnostics;
using Covary.Animate.Saving;

namespace Covary.Animate.Tests.Saving;

/// <summary>What happens if ffmpeg goes wrong, with small shell scripts in its place.</summary>
public sealed class FfmpegTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/no/such/folder")]
    [InlineData(".")]
    public void Find_WhenItIsNotInstalled_SaysHowToInstallIt(string? folders)
    {
        var error = Assert.Throws<FileNotFoundException>(() => Ffmpeg.Find(folders));

        Assert.Contains("nstall", error.Message);
        Assert.Contains("a path that ends in /", error.Message);
    }

    [Fact]
    public void Find_WhenAFolderIsNotAFullPath_LeavesItOut()
    {
        // a project that somebody has downloaded could bring its own ffmpeg along
        Directory.CreateDirectory(_folder["bin"]);
        foreach (var name in new[] { "ffmpeg", "ffmpeg.exe" }) File.WriteAllText(_folder[$"bin/{name}"], "");
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, _folder["bin"]);
        Assert.SkipWhen(Path.IsPathFullyQualified(relative), "There is no way from one drive of Windows to another");

        Assert.Throws<FileNotFoundException>(() => Ffmpeg.Find(relative));
        Assert.StartsWith(_folder["bin"], Ffmpeg.Find($"{relative}{Path.PathSeparator}{_folder["bin"]}"));
    }

    [Fact]
    public void WriteVideo_WhenFfmpegIsMissing_WritesNothing()
    {
        Assert.Throws<FileNotFoundException>(() => WriteVideo(programFolder: _folder.Path));

        Assert.Empty(_folder.Names);
    }

    [Fact]
    public void WriteVideo_WhenFfmpegCannotBeStarted_SaysSo()
    {
        SkipWithoutShell();
        Directory.CreateDirectory(_folder["bin"]);
        File.WriteAllText(_folder["bin/ffmpeg"], "without the right to run it");

        var error = Assert.Throws<IOException>(() => WriteVideo(_folder["bin"]));

        Assert.Contains("could not be started", error.Message);
        Assert.Equal(["bin"], _folder.Names);
    }

    [Theory]
    [InlineData("echo 'Unknown encoder' >&2; exit 8", "(exit code 8). It said: Unknown encoder")] // at once
    [InlineData("head -c 100000 > /dev/null; echo 'disk full' >&2; exit 1", "(exit code 1). It said: disk full")]
    [InlineData("cat > /dev/null; echo 'too late' >&2; exit 2", "(exit code 2). It said: too late")] // after the last
    [InlineData("head -c 100000 > /dev/null; kill -9 $$", "(exit code 137). It said: nothing")]
    [InlineData("exit 0", "(exit code 0). It said: nothing")] // and nobody has read the pictures
    [InlineData("cat > /dev/null", "wrote no video")]
    [InlineData("for k in 1 2 3 4 5 6 7 8 9; do echo $k >&2; done; exit 1", "It said: 5\n6\n7\n8\n9")]
    public void WriteVideo_WhenFfmpegFails_SaysWhatItSaidAndLeavesTheOldFilm(string script, string message)
    {
        SkipWithoutShell();
        File.WriteAllText(_folder["film.mp4"], "the film from before");

        var error = Assert.Throws<IOException>(() => WriteVideo(MakeProgram(script)));

        Assert.Contains(message, error.Message);
        Assert.Equal(["bin", "film.mp4"], _folder.Names);
        Assert.Equal("the film from before", File.ReadAllText(_folder["film.mp4"]));
    }

    [Fact]
    public void WriteVideo_WhenItStopsHalfwayThroughAFile_RemovesThatFile()
    {
        SkipWithoutShell();

        // the path is the last argument
        var program = MakeProgram("for path; do :; done; head -c 100000 > \"${path#file:}\"; exit 1");

        Assert.Throws<IOException>(() => WriteVideo(program));

        Assert.Equal(["bin"], _folder.Names);
    }

    [Fact]
    public void WriteVideo_WhenFfmpegSucceeds_HasHandedItEveryPictureOnce()
    {
        SkipWithoutShell();
        var program = MakeProgram("for path; do :; done; cat > \"${path#file:}\"");

        WriteVideo(program);

        // 11 pictures of 320 by 180, with four bytes for each pixel
        Assert.Equal(["bin", "film.mp4"], _folder.Names);
        Assert.Equal(11 * 320 * 180 * 4, new FileInfo(_folder["film.mp4"]).Length);
    }

    [Fact]
    public void WriteVideo_WhenAPictureFails_StopsFfmpegAndRemovesTheFile()
    {
        SkipWithoutShell();
        var program = MakeProgram("for path; do :; done; cat > \"${path#file:}\"");
        var scene = new Scene();
        scene.Add(scene.Live(() => scene.Time is > 0.65 and < 0.75
            ? throw new FormatException("no such dot")
            : scene.Dot((0, 0))));
        scene.Wait();

        Assert.Throws<FormatException>(() => WriteVideo(program, scene));

        Assert.Equal(["bin"], _folder.Names);
    }

    [Fact]
    public void WriteVideo_WhenAPictureFails_AlsoStopsWhatFfmpegHasStarted()
    {
        SkipWithoutShell();
        var program = MakeProgram($"sleep 60 & echo $! > '{_folder["number"]}'; cat > /dev/null; wait");
        var scene = new Scene();
        scene.Add(scene.Live(() =>
        {
            if (scene.Time < 0.65) return scene.Dot((0, 0));

            SpinWait.SpinUntil(() => new FileInfo(_folder["number"]) is { Exists: true, Length: > 0 }, 5000);
            throw new FormatException("no such dot");
        }));
        scene.Wait();

        Assert.Throws<FormatException>(() => WriteVideo(program, scene));

        var child = int.Parse(File.ReadAllText(_folder["number"]));
        Assert.True(SpinWait.SpinUntil(() => !IsRunning(child), 5000));

        static bool IsRunning(int id)
        {
            try
            {
                using var process = Process.GetProcessById(id);

                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }

    private void WriteVideo(string programFolder, Scene? scene = null)
    {
        if (scene is null)
        {
            scene = new Scene();
            scene.Wait();
        }

        var writer = new FilmWriter(scene, height: 180, framesPerSecond: 10) { ProgramFolders = programFolder };
        writer.WriteVideo(_folder["film.mp4"], writer.TimesUntilEnd(default));
    }

    /// <summary>Makes a program with the name ffmpeg, and gives the folder that it is in.</summary>
    private string MakeProgram(string script)
    {
        Directory.CreateDirectory(_folder["bin"]);
        File.WriteAllText(_folder["bin/ffmpeg"], $"#!/bin/sh\n{script}\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(_folder["bin/ffmpeg"], UnixFileMode.UserRead | UnixFileMode.UserExecute);

        return _folder["bin"];
    }

    private static void SkipWithoutShell() =>
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A shell script can't stand in for ffmpeg on Windows");
}
