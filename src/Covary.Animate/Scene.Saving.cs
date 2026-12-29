using System.Runtime.Versioning;
using Covary.Animate.Saving;
using Covary.Numerics;

namespace Covary.Animate;

/// <content>What writes the film to files.</content>
public sealed partial class Scene
{
    /// <summary>
    /// Writes the film to a file that ends in .mp4 or .webm, in .mov with nothing behind it, or in / for a folder with
    /// a PNG file for each picture. All but the folder need the program ffmpeg, which you install yourself. Replaces a
    /// film that is there already, and in a folder all files such as picture-00000.png.
    /// </summary>
    /// <param name="path">Where to. The folder of a video has to be there already.</param>
    /// <param name="height">In pixels. For a video it has to be even, and the width is rounded to an even number.</param>
    /// <param name="framesPerSecond">How many pictures there are for each second. The last one is the end.</param>
    /// <remarks>
    /// Throws where PictureAt does, and if no time passes. Throws an IOException if ffmpeg is missing or fails, or if
    /// a file cannot be written. Whatever was at the path then stays as it was.
    /// </remarks>
    [UnsupportedOSPlatform("browser")]
    public void Save(string path, int height = 1080, int framesPerSecond = 60)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(Save));
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var writer = PrepareWriter(height, framesPerSecond);

        // on Windows, \ does the same
        if (Path.EndsInDirectorySeparator(path)) writer.WritePictures(path, [.. writer.TimesUntilEnd(default)]);
        else writer.WriteVideo(path, writer.TimesUntilEnd(default));
    }

    /// <summary>
    /// Writes an .mp4 for each Mark, with its name, from there to the next one. Beside them, script.txt has the times
    /// and the narration. Makes the folder if it is not there. Needs ffmpeg and throws, as Save does.
    /// </summary>
    /// <param name="folder">Where to. Files with other names in it stay.</param>
    /// <param name="height">In pixels. It has to be even.</param>
    /// <param name="framesPerSecond">How many pictures there are for each second.</param>
    /// <remarks>
    /// Throws as well if the first mark is not at the start, if no time passes after a mark, or if a file cannot have
    /// the name of one. If ffmpeg fails, the clips before that are there already.
    /// </remarks>
    [UnsupportedOSPlatform("browser")]
    public void SaveClips(string folder, int height = 1080, int framesPerSecond = 60)
    {
        _stage.Clock.RefuseWhileDrawing(nameof(SaveClips));
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var writer = PrepareWriter(height, framesPerSecond);
        var clips = Clip.CutAll(_marks, _end);
        writer.CheckForVideo();

        Directory.CreateDirectory(folder);
        foreach (var clip in clips)
        {
            // what is there at the next mark belongs to the next clip
            var times = clip == clips[^1]
                ? writer.TimesUntilEnd(clip.Mark.Time)
                : writer.TimesBetween(clip.Mark.Time, clip.End);
            writer.WriteVideo(Path.Combine(folder, clip.FileName), times);
        }

        File.WriteAllText(Path.Combine(folder, "script.txt"), Clip.WriteScript(clips));
    }

    /// <summary>Finds what is wrong with the film before anything is written.</summary>
    [UnsupportedOSPlatform("browser")]
    private FilmWriter PrepareWriter(int height, int framesPerSecond)
    {
        ValueChecks.CheckPositive(height, nameof(height));
        ValueChecks.CheckPositive(framesPerSecond, nameof(framesPerSecond));
        PictureAt(0);
        if (_end == default)
            throw new InvalidOperationException("The film takes no time. Use Play or Wait, or PictureAt for one picture");

        return new FilmWriter(this, height, framesPerSecond);
    }
}
