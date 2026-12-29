using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Covary.Animate.Rendering;
using Covary.Animate.Timeline;

namespace Covary.Animate.Saving;

/// <summary>
/// Draws the pictures of a film, several at once, and writes them in order: to ffmpeg for a video, or to a folder.
/// Until the last one is written they are in a place of their own beside it, so nobody finds half of a film.
/// </summary>
[UnsupportedOSPlatform("browser")]
internal sealed partial class FilmWriter(Scene scene, int height, int framesPerSecond)
{
    // so that the names of a film of up to a day are in the order of its pictures
    private const int FewestDigits = 5;

    /// <summary>How many pictures are drawn at once, and how many are in memory.</summary>
    public int AtOnce { get; init; } = Environment.ProcessorCount;

    /// <summary>The folders in which ffmpeg is looked for, as in the PATH of the computer.</summary>
    public string? ProgramFolders { get; init; } = Environment.GetEnvironmentVariable("PATH");

    /// <summary>The times of the pictures from one moment up to another, without the second.</summary>
    public IEnumerable<Moment> TimesBetween(Moment from, Moment to)
    {
        // each from its number, as adding up a 60th would drift away from the time on the clock
        for (var number = 0L; ; number++)
        {
            var time = Moment.FromSeconds(from.Seconds + (double)number / framesPerSecond);
            if (time >= to) yield break;

            yield return time;
        }
    }

    /// <summary>
    /// The times from a moment to the end of the film, which is one of them. A player stays on the last picture, and a
    /// 60th of a second before the end, something that fades out is still there.
    /// </summary>
    public IEnumerable<Moment> TimesUntilEnd(Moment from) => TimesBetween(from, scene.End).Append(scene.End);

    /// <summary>Throws if no video can be written, wherever it goes. Gives the path of ffmpeg.</summary>
    public string CheckForVideo()
    {
        if (height % 2 != 0)
            throw new ArgumentException($"height is {height}, but it has to be even for a video", nameof(height));

        return Ffmpeg.Find(ProgramFolders);
    }

    /// <summary>
    /// Writes the whole film: a folder of pictures if the path ends in / (on Windows also in \), and a video otherwise.
    /// </summary>
    public void WriteAll(string path)
    {
        if (Path.EndsInDirectorySeparator(path)) WritePictures(path, [.. TimesUntilEnd(default)]);
        else WriteVideo(path, TimesUntilEnd(default));
    }

    /// <summary>Writes a video for each clip and a text with what to say in them, and makes the folder.</summary>
    public void WriteClips(string folder, IReadOnlyList<Clip> clips)
    {
        CheckForVideo();

        Directory.CreateDirectory(folder);
        foreach (var clip in clips)
        {
            // what is there at the next mark belongs to the next clip
            var times = clip == clips[^1] ? TimesUntilEnd(clip.Mark.Time) : TimesBetween(clip.Mark.Time, clip.End);
            WriteVideo(Path.Combine(folder, clip.FileName), times);
        }

        File.WriteAllText(Path.Combine(folder, "script.txt"), Clip.WriteScript(clips));
    }

    /// <summary>Writes one video, in the place of a file that is there already.</summary>
    public void WriteVideo(string path, IEnumerable<Moment> times)
    {
        var format = VideoFormat.Of(path);
        var full = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(full);
        if (Directory.Exists(full)) throw new IOException($"{path} is a folder, so no video can have that name");
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException($"There is no folder {folder}");

        var unfinished = NameUnfinished(Path.ChangeExtension(full, null)) + format.Ending;
        try
        {
            SendToFfmpeg(format, unfinished, times);
            File.Move(unfinished, full, overwrite: true);
        }
        finally
        {
            if (File.Exists(unfinished)) File.Delete(unfinished);
        }
    }

    /// <summary>
    /// Writes a PNG file for each picture, and makes the folder if it has to. The numbered pictures of another film are
    /// removed from it.
    /// </summary>
    public void WritePictures(string folder, IReadOnlyList<Moment> times)
    {
        var digits = Math.Max(FewestDigits, $"{times.Count - 1}".Length);
        var isNew = !Directory.Exists(folder);
        Directory.CreateDirectory(folder);
        var unfinished = Directory.CreateDirectory(NameUnfinished(Path.Combine(folder, "pictures"))).FullName;
        try
        {
            var number = 0;
            InOrder.ForEach(times, AtOnce, time => scene.PictureAt(time.Seconds, height).ToPng(), png =>
            {
                var name = $"picture-{number++.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0')}.png";
                File.WriteAllBytes(Path.Combine(unfinished, name), png);
            });

            foreach (var file in Directory.GetFiles(folder).Where(IsNumberedPicture)) File.Delete(file);
            foreach (var file in Directory.GetFiles(unfinished))
                File.Move(file, Path.Combine(folder, Path.GetFileName(file)));
        }
        finally
        {
            Directory.Delete(unfinished, recursive: true);

            // another film may have been saved here meanwhile
            if (isNew && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        }
    }

    private void SendToFfmpeg(VideoFormat format, string path, IEnumerable<Moment> times)
    {
        var width = Picture.FindWidth(scene, height, isForVideo: true);
        using var ffmpeg = Ffmpeg.Start(
            CheckForVideo(), format.ArgumentsFor(path, width, height, framesPerSecond));

        // each has 8 MB in full HD, so they are used again
        var free = new ConcurrentBag<Raster>();
        InOrder.ForEach(times, AtOnce, Draw, pixels =>
        {
            ffmpeg.Write(pixels.Pixels);
            free.Add(pixels);
        });

        ffmpeg.Finish();

        // one that stops at once without an error may not have looked at the pictures at all
        if (!File.Exists(path)) throw new IOException("ffmpeg ended without an error, but wrote no video");

        Raster Draw(Moment time)
        {
            var picture = scene.PictureAt(time.Seconds, height, isForVideo: true);
            var pixels = free.TryTake(out var used) ? used : new Raster(width, height);
            PixelPicture.Draw(picture, pixels, format.HasBackground);

            return pixels;
        }
    }

    /// <summary>A name that nothing else has, and that says what it is if the program is stopped halfway.</summary>
    private static string NameUnfinished(string path) => $"{path}.unfinished-{Guid.NewGuid():N}";

    private static bool IsNumberedPicture(string path) => NumberedPicture.IsMatch(Path.GetFileName(path));

    [GeneratedRegex(@"^picture-[0-9]{5,}\.png\z")]
    private static partial Regex NumberedPicture { get; }
}
