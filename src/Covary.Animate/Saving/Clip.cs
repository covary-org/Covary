using System.Globalization;
using Covary.Animate.Timeline;

namespace Covary.Animate.Saving;

/// <summary>The part of a film from one mark up to the next, or to the end of the film.</summary>
internal sealed record Clip(Mark Mark, Moment End)
{
    // not allowed on Windows, and not on any other computer either, so that a script runs on all of them
    private const string NotInFileNames = "<>:\"/\\|?*";

    public string FileName => $"{Mark.Name}.mp4";

    /// <summary>
    /// Cuts a film at its marks. Throws if a part of it would be in no clip, if one would take no time, or if a file
    /// cannot have the name of a mark.
    /// </summary>
    public static IReadOnlyList<Clip> CutAll(IReadOnlyList<Mark> marks, Moment end)
    {
        if (marks.Count == 0)
            throw new InvalidOperationException("The film has no mark to cut at. Use Mark, or Save for all of it");
        if (marks[0].Time > default(Moment))
        {
            throw new InvalidOperationException(
                $"The film goes on for {marks[0].Time} before the first mark, {marks[0].Name}, and that would be in no "
                + "clip. Set a mark at the start");
        }

        Clip[] clips = [.. marks.Select((mark, k) => new Clip(mark, k + 1 < marks.Count ? marks[k + 1].Time : end))];
        foreach (var clip in clips) clip.Check();

        // these would be one file on Windows and on a Mac
        if (clips.GroupBy(clip => clip.FileName, StringComparer.OrdinalIgnoreCase).FirstOrDefault(it => it.Count() > 1)
            is { } same)
        {
            throw new InvalidOperationException(
                $"The marks {string.Join(" and ", same.Select(clip => clip.Mark.Name))} differ only in capitals, and "
                + "would have the same file");
        }

        return clips;
    }

    /// <summary>What to say and when, as text: the file of each clip, its times in the film, and the narration.</summary>
    public static string WriteScript(IEnumerable<Clip> clips) => string.Join('\n', clips.Select(clip =>
        $"{clip.FileName}, {Format(clip.Mark.Time)} to {Format(clip.End)}\n"
        + (clip.Mark.Narration is { } narration ? $"{narration}\n" : "")));

    private void Check()
    {
        if (End == Mark.Time)
            throw new InvalidOperationException($"No time passes after the mark {Mark.Name}, so it has no clip");
        if (Mark.Name.Any(letter => char.IsControl(letter) || NotInFileNames.Contains(letter)))
        {
            throw new InvalidOperationException(
                $"The mark {Mark.Name} gives its clip a name, so it can't have a line break or any of {NotInFileNames}");
        }
    }

    /// <summary>Minutes and seconds, such as 1:05.50.</summary>
    private static string Format(Moment time)
    {
        var hundredths = (long)Math.Round(100 * time.Seconds);

        return string.Create(
            CultureInfo.InvariantCulture, $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}");
    }
}
