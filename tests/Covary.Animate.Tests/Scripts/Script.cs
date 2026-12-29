using System.Globalization;

namespace Covary.Animate.Tests.Scripts;

/// <summary>One change in a random script.</summary>
/// <param name="Change">Which of those that <see cref="SmallFilm"/> knows.</param>
/// <param name="Thing">What is changed, as its number in the film.</param>
/// <param name="Other">What it goes by, if it goes by anything.</param>
/// <param name="To">A place or an offset.</param>
/// <param name="By">A factor, an angle or a value.</param>
/// <param name="Start">In seconds.</param>
/// <param name="Length">In seconds.</param>
internal sealed record Step(int Change, int Thing, int Other, Point To, double By, double Start, double Length);

/// <summary>How the steps of a script are written.</summary>
internal enum Way
{
    /// <summary>With a Start for each, once the script has got to its time.</summary>
    InTime,

    /// <summary>With a Start for each at the very beginning, which waits with After.</summary>
    Beforehand,

    /// <summary>All in one Play.</summary>
    SideBySide,
}

/// <summary>A random script. Written as text, it is a program that can be pasted into a file and run.</summary>
internal sealed record Script(IReadOnlyList<Step> Steps, Way Way)
{
    // later than anything ends
    private const double End = 6;

    /// <summary>
    /// What there is to see, and where everything says that it is, twice a second. Null if the script is refused.
    /// </summary>
    public IReadOnlyList<Reading>? Watch() =>
        Watch((film, time) => film.ReadAt(time).ToArray())?.SelectMany(readings => readings).ToArray();

    /// <summary>What is read from the film twice a second, or null if the script is refused.</summary>
    public IReadOnlyList<T>? Watch<T>(Func<SmallFilm, double, T> read)
    {
        var film = SmallFilm.Make();
        try
        {
            Play(film);
            film.Scene.Wait(End - film.Scene.Time);

            return [.. Enumerable.Range(0, 1 + (int)(2 * End)).Select(k => read(film, k / 2.0))];
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    public override string ToString() => string.Join('\n',
    [
        "using Covary.Animate;",
        "using Covary.Numerics.LinearAlgebra;",
        "",
        SmallFilm.BeginningAsCode,
        "",
        .. PlayAsCode(),
        "",
        $"scene.Wait({End} - scene.Time);",
        "Console.WriteLine(scene.PictureAt(0).ToSvg());",
    ]);

    private void Play(SmallFilm film)
    {
        var scene = film.Scene;
        if (Way == Way.SideBySide) scene.Play(Steps.Select(step => film.Make(step).After(step.Start)).ToArray());
        if (Way == Way.Beforehand)
        {
            foreach (var step in Steps) scene.Start(film.Make(step).After(step.Start));
        }

        if (Way == Way.InTime)
        {
            foreach (var step in Steps)
            {
                scene.Wait(step.Start - scene.Time);
                scene.Start(film.Make(step));
            }
        }
    }

    /// <summary>The same as Play does.</summary>
    private IEnumerable<string> PlayAsCode()
    {
        string Later(Step step) => $"{SmallFilm.AsCode(step)}.After({Invariant(step.Start)})";

        return Way switch
        {
            Way.SideBySide => [$"scene.Play(\n    {string.Join(",\n    ", Steps.Select(Later))});"],
            Way.Beforehand => Steps.Select(step => $"scene.Start({Later(step)});"),
            _ => Steps.Select(step =>
                $"scene.Wait({Invariant(step.Start)} - scene.Time);\nscene.Start({SmallFilm.AsCode(step)});"),
        };
    }

    private static string Invariant(double value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>One number of a film at a time, and what it is of.</summary>
internal readonly record struct Reading(double Time, string What, double Value);
