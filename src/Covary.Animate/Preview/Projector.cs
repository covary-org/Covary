using System.Globalization;
using System.Runtime.Versioning;

namespace Covary.Animate.Preview;

/// <summary>
/// Has the film that is being shown, and answers what the page in the browser asks: for itself, for a description of
/// the film, and for one picture after another. It knows no socket, and can be asked on many threads at once.
/// </summary>
/// <param name="host">The address of the server, such as 127.0.0.1:20123.</param>
/// <param name="script">The file that the film is written in.</param>
/// <param name="first">The film to begin with.</param>
internal sealed class Projector(string host, SourceFile script, Scene first)
{
    private static readonly string Page = ReadPage();

    private readonly ManualResetEventSlim _hasBeenAsked = new();
    private volatile Film _film = new(first);
    private volatile string? _failure;

    /// <summary>Shows a film from now on, in place of the one before.</summary>
    public void Show(Scene scene)
    {
        _film = new Film(scene);
        _failure = null;
    }

    /// <summary>Goes on with the film from before, and says why there is no new one.</summary>
    public void Report(string failure) => _failure = failure;

    /// <summary>Whether a page asks for anything before the time is up.</summary>
    [UnsupportedOSPlatform("browser")]
    public bool IsAskedWithin(TimeSpan time) => _hasBeenAsked.Wait(time);

    public Answer AnswerTo(Request request)
    {
        // another site can have a name of its own lead to 127.0.0.1 (DNS rebinding), and could then read the film. The
        // browser says here which name it went to
        if (request.Host != host) return Answer.Refuse(403, $"The preview is at http://{host}/");
        if (request.Method != "GET") return Answer.Refuse(405, "There is nothing to change here");

        _hasBeenAsked.Set();

        return request.Target.Split('/') switch
        {
            ["", ""] => new Answer(200, "text/html", Page),
            ["", "film"] => new Answer(200, "application/json", Describe(_film).ToJson()),
            ["", "picture", var id, var time] => Draw(_film, id, time),
            _ => Answer.Refuse(404, $"There is no {request.Target}"),
        };
    }

    private FilmDescription Describe(Film film)
    {
        var (scene, theme) = (film.Scene, film.Scene.Theme);

        return new FilmDescription(
            film.Id,
            AppDomain.CurrentDomain.FriendlyName,
            scene.End.Seconds,
            scene.Width,
            scene.Height,
            [.. scene.Marks.Select(mark => new MarkDescription(mark.Time.Seconds, mark.Name, mark.Narration))],
            new Dictionary<string, string>
            {
                ["background"] = theme.Background.ToString(),
                ["ink"] = theme.Ink.ToString(),
                ["quiet"] = theme.Quiet.ToString(),
                ["faint"] = theme.Faint.ToString(),
                ["blue"] = theme.Blue.ToString(),
                ["red"] = theme.Red.ToString(),
            },
            _failure ?? (script.HasChanged ? "It has changed, and this is the film from before" : null));
    }

    private static Answer Draw(Film film, string id, string time)
    {
        // the page finds out about the new film soon, and does not take one of its pictures for one of the old film
        if (id != film.Id) return Answer.Refuse(410, "There is a new film");
        if (!double.TryParse(time, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
            return Answer.Refuse(400, $"{time} is not a time");

        try
        {
            var scene = film.Scene;

            return new Answer(200, "image/svg+xml", scene.PictureAt(seconds).ToSvg())
            {
                Camera = scene.At(seconds, () => (scene.Camera.Center, scene.Camera.Width)),
            };
        }
        catch (Exception error)
        {
            // a function of the script can throw anything
            return Answer.Refuse(500, error.Message);
        }
    }

    private static string ReadPage()
    {
        using var file = typeof(Projector).Assembly.GetManifestResourceStream("preview.html")!;
        using var text = new StreamReader(file);

        return text.ReadToEnd();
    }

    private sealed class Film(Scene scene)
    {
        public Scene Scene => scene;

        public string Id { get; } = Guid.NewGuid().ToString("N");
    }
}
