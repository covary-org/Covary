namespace Covary.Animate.Saving;

/// <summary>A kind of video file, and what ffmpeg has to be told to write one.</summary>
/// <param name="Ending">The end of the path, such as .mp4.</param>
/// <param name="HasBackground">Whether the background of the theme is drawn, or one can see through there.</param>
/// <param name="Encoder">The arguments that say how the pictures are packed.</param>
internal sealed record VideoFormat(string Ending, bool HasBackground, IReadOnlyList<string> Encoder)
{
    // the colours are turned into brightness and two differences by the rule for HD video (BT.709), and the file says
    // so. If it did not, a player would have to guess, and many show an orange that is too yellow
    private const string Colors =
        "scale=out_color_matrix=bt709:out_range=tv:flags=accurate_rnd+full_chroma_int,"
        + "setparams=range=tv:colorspace=bt709:color_primaries=bt709:color_trc=bt709";

    public static IReadOnlyList<VideoFormat> All { get; } =
    [
        // crf is the quality, where less is better. The colours have half of the detail in each direction, as most
        // players show nothing else. faststart puts the table of contents first, for a video on a web page
        new(".mp4", HasBackground: true,
            ["-c:v", "libx264", "-crf", "16", "-pix_fmt", "yuv420p", "-movflags", "+faststart"]),

        // without a limit on the size (b:v 0) only the quality counts. cpu-used trades a little of the size for time
        new(".webm", HasBackground: true,
            ["-c:v", "libvpx-vp9", "-crf", "20", "-b:v", "0", "-row-mt", "1", "-cpu-used", "4", "-pix_fmt", "yuv420p"]),

        // ProRes 4444, the one with an opacity for each pixel that video editors read
        new(".mov", HasBackground: false,
            ["-c:v", "prores_ks", "-profile:v", "4444", "-pix_fmt", "yuva444p10le"]),
    ];

    /// <summary>The one that belongs to a path. Throws if there is none.</summary>
    public static VideoFormat Of(string path)
    {
        var ending = Path.GetExtension(path);

        return All.FirstOrDefault(format => format.Ending.Equals(ending, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(
                $"{path} has to end in .mp4, .webm or .mov, or in / for a folder of pictures", nameof(path));
    }

    /// <summary>All arguments for ffmpeg. The pictures come in through its standard input, as plain pixels.</summary>
    public IReadOnlyList<string> ArgumentsFor(string path, int width, int height, int framesPerSecond) =>
    [
        "-loglevel", "error",
        "-f", "rawvideo",
        "-pixel_format", HasBackground ? "rgb0" : "rgba",
        "-video_size", $"{width}x{height}",
        "-framerate", $"{framesPerSecond}",
        "-i", "pipe:0",
        "-vf", Colors,
        .. Encoder,

        // with file: in front, nothing in the path can be taken for an option or for the name of a protocol
        $"file:{path}",
    ];
}
