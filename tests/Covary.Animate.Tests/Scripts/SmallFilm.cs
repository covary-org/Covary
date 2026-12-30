using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Covary.Animate.Graphs;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;
using static System.FormattableString;
using Group = Covary.Animate.Shapes.Group;

namespace Covary.Animate.Tests.Scripts;

/// <summary>
/// A film with something of every kind, in each other, on each other and beside each other, for scripts at random. It
/// can also write down how it is made, so that a script that fails can be run on its own.
/// </summary>
/// <param name="Things">What any change can be made to.</param>
internal sealed partial record SmallFilm(
    Scene Scene,
    Number X,
    Plane Plane,
    Arrow Line,
    Rectangle Box,
    Circle Hidden,
    Text Note,
    Text Saying,
    Segment Ray,
    Drawable Spare,
    Group Rows,
    Drawable Twin,
    Curve Bend,
    Axes Axes,
    Graph Graph,
    Bars Bars,
    Drawable Chart,
    Drawable[] Things)
{
    private static readonly Quoted<Func<SmallFilm>> Beginning = new(() =>
    {
        var scene = new Scene();
        var x = scene.Number(1);
        var dot = scene.Dot((0, 0));
        var spot = scene.Dot((2, 1), radius: 0.3);
        var label = spot.Label("a");
        var circle = scene.Circle((-3, 0), 1);
        var word = scene.Text((0, 0), "word").NextTo(circle, Side.Right);
        var box = scene.Rectangle((-3, 2), 1, 1);
        var inner = scene.Group(circle, word);
        var outer = scene.Group(inner, box);
        var plane = scene.Plane((-1, 1), (-1, 1), center: (4, -2));
        var onPlane = plane.Dot((1, 0));
        var live = scene.Live(() => scene.Rectangle((x, 3), 1, 1));
        var below = scene.Rectangle((0, 0), 0.5, 0.5).NextTo(live, Side.Below);
        var line = scene.Arrow((0, -3), (1, -2));
        var hidden = scene.Circle((6, 3), 1);
        var note = scene.Text((-7, -2), "note", anchor: Side.Left);
        var count = scene.Text((-7, 3), () => new string('0', (int)Math.Abs(x)), anchor: Side.Left);
        var saying = plane.Text((0, 1), "two words", anchor: Side.Right);
        var part = saying["two"];
        var trail = scene.Trail(dot);
        var tied = scene.Rectangle((0, 0), 0.6, 0.3).Bind(it => it.Center = (x, spot.Center.Y));
        var pair = scene.Group(tied, scene.Dot((3, 3)));
        var ray = scene.Segment((5, 0), (6, 0)).Bind(it => it.To = tied.Center);
        var spare = scene.Group(scene.Text((5, 2), "words"), scene.Rectangle((5, 0), 2, 1), scene.Dot((6, 1)));
        var rows = scene.Group(Enumerable.Range(0, 3).Select(k => scene.Group(
            scene.Rectangle((-6, k), 1, 0.5), scene.Text((-6, k), new[] { "word", "two words", "a" }[k]))));
        var bend = scene.Curve([(2, 3), (3, 4), (4, 3)]);
        var axes = scene.Axes((0, 2), (0, 4), center: (-4, -2), width: 3, height: 2);
        var graph = axes.Function(t => t * x);
        var bars = axes.Bars([0.5, 1.5], [1, 3]);
        var slider = axes.Dot((1, 1), radius: 0.2).Bind(it => it.Center = graph.At(1));
        var name = graph.Label("graph");
        var others = axes.Bars([0.4, 1.2, 1.6], [2, 5, 1]);
        others.Members[1].Label("word");
        others.Members[1].Outline = SceneColor.Ink;
        var chart = axes.Group(
            others, axes.Function(t => 1 / (t - 1)), axes.FillUnder(t => t), axes.Text((1, 2), "two"));
        scene.Add(axes, bars, graph, slider);
        scene.Add(plane, onPlane, saying, dot, spot, outer, live, below, line, note, count, pair, ray, bend, trail);
        scene.Add(scene.Arrow(dot, spot), scene.Rectangle([word, spot], margin: 0.1));
        scene.Add(scene.Arrow(tied, live));
        var twin = box.Copy();

        return new SmallFilm(
            scene, x, plane, line, box, hidden, note, saying, ray, spare, rows, twin, bend, axes, graph, bars, chart,
            [
                dot, spot, label, circle, word, box, twin, inner, outer, plane, onPlane, axes, graph, bars, name,
                live, below, line, note, saying, part, trail, count, tied, pair, bend, ray,
            ]);
    });

    // the first ones are the simplest, as QuickCheck tries those when it makes a script shorter
    private static readonly Quoted<Func<SmallFilm, Drawable, Drawable, Point, double, Animation>>[] Changes =
    [
        new((film, it, other, to, by) => it.MoveBy(to)),
        new((film, it, other, to, by) => it.MoveTo(to)),
        new((film, it, other, to, by) => it.Rotate(by)),
        new((film, it, other, to, by) => it.Rotate(by, about: to)),
        new((film, it, other, to, by) => it.ScaleBy(by)),
        new((film, it, other, to, by) => it.ScaleBy(by, about: to)),
        new((film, it, other, to, by) => it.Pulse()),
        new((film, it, other, to, by) => it.FadeTo(by / 4)),
        new((film, it, other, to, by) => it.FadeOut()),
        new((film, it, other, to, by) => it.Erase()),
        new((film, it, other, to, by) => film.Hidden.FadeIn()),
        new((film, it, other, to, by) => it.TurnInto(film.Hidden)),
        new((film, it, other, to, by) => it.TurnInto(film.Spare)),
        new((film, it, other, to, by) => film.Hidden.TurnInto(film.Spare)),
        new((film, it, other, to, by) => it.TurnInto(film.Rows)),
        new((film, it, other, to, by) => film.Rows.TurnInto(film.Spare)),
        new((film, it, other, to, by) => new[] { it, other }.TurnInto(film.Rows)),
        new((film, it, other, to, by) => it.TurnInto(film.Chart)),
        new((film, it, other, to, by) => film.Rows.TurnInto(film.Chart)),
        new((film, it, other, to, by) => film.Rows.Members.TurnInto(film.Hidden)),
        new((film, it, other, to, by) =>
            Animation.Staggered(by, film.Twin.MoveBy(to), film.Twin.TurnInto(film.Hidden))),
        new((film, it, other, to, by) => film.Note.ChangeTo(by > 1 ? "not" : "a tone")),
        new((film, it, other, to, by) => film.Bend.ChangeTo(new[] { to, (by, 1), (0, by), (1, 1) })),
        new((film, it, other, to, by) => film.X.To(by)),
        new((film, it, other, to, by) => film.Scene.Camera.ZoomTo(other)),
        new((film, it, other, to, by) => film.Scene.Camera.Reset()),
        new((film, it, other, to, by) => film.Plane.Apply(Matrix<double>.From([[1, by], [-1, 1]]))),
        new((film, it, other, to, by) => film.Plane.Apply((u, v) => (u * by, v * v))),
        new((film, it, other, to, by) => film.Axes.ZoomTo((-1, 2 * by), (0, 3))),
        new((film, it, other, to, by) => film.Graph.ChangeTo(t => t * t)),
        new((film, it, other, to, by) => film.Bars.ChangeTo(new[] { by, 2 })),
        new((film, it, other, to, by) => film.Line.MoveTo(to, (by, 0))),
        new((film, it, other, to, by) => film.Line.Change(line => line.From = other.Center)),
        new((film, it, other, to, by) => film.Box.Change(box => box.Width = Math.Abs(film.Line.To.X))),
        new((film, it, other, to, by) => film.Note.Change(note => note.Size = by)),
        new((film, it, other, to, by) => film.Note.Change(note => note.Size *= by).After(by)),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Center += to)),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Center = other.Center + (0, 1))),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Center = other.Bounds.Center)),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Center = film.Scene.Camera.Center)),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Center = film.Plane.ToScene((1, 1)))),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Scale *= by)),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Angle = other.Angle + by)),
        new((film, it, other, to, by) => it.Change(drawable => drawable.Layer = 1)),
        new((film, it, other, to, by) => Animation.InTurn(
            it.MoveTo(to), it.MoveAlong(t => to + (t, by * t)))),
        new((film, it, other, to, by) => Animation.InTurn(
            it.Change(drawable => drawable.Center = other.Center), it.MoveAlong(t => other.Center + (t, by * t)))),
        new((film, it, other, to, by) => film.Saying.Change(saying => saying.Size = by)),
    ];

    private static readonly string[] Names = NamesOfThings().Match(Beginning.Code).Groups[1].Value
        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public static int CountOfThings => Names.Length;

    public static int CountOfChanges => Changes.Length;

    /// <summary>How the film is made, as code.</summary>
    public static string BeginningAsCode
    {
        get
        {
            // what is between the first bracket and the return, without the indentation that it has here
            var lines = Beginning.Code.Split('\n').Skip(2).Select(line => line.Trim());

            return string.Join('\n', lines.TakeWhile(line => !line.StartsWith("return"))).TrimEnd();
        }
    }

    public static SmallFilm Make() => Beginning.Value();

    public Animation Make(Step step) => Changes[step.Change]
        .Value(this, Things[step.Thing], Things[step.Other], step.To, step.By)
        .Over(step.Length);

    /// <summary>The same as code, such as dot.MoveBy((1, 2)).Over(0.5).</summary>
    public static string AsCode(Step step)
    {
        var code = NamesInChanges().Replace(Changes[step.Change].Code, name => name.Value switch
        {
            "it" => Names[step.Thing],
            "other" => Names[step.Other],
            "to" => Invariant($"({step.To.X}, {step.To.Y})"),
            "by" => Invariant($"{step.By}"),
            var property => property["film.".Length..].ToLowerInvariant(),
        });

        return Invariant($"{code.Split(" => ", 2)[1]}.Over({step.Length})");
    }

    /// <summary>What there is to see at a time, and where everything says that it is.</summary>
    public IEnumerable<Reading> ReadAt(double time)
    {
        foreach (var piece in Scene.PictureAt(time).Pieces)
        {
            var what = piece.GetType().Name;
            yield return new Reading(time, $"{what}.Opacity", piece.Opacity);

            // a circle has hundreds of points, and a few of them are enough
            foreach (var point in piece.Extent.Where((_, k) => k % 17 == 0))
            {
                yield return new Reading(time, $"{what}.X", point.X);
                yield return new Reading(time, $"{what}.Y", point.Y);
            }
        }

        var places = Scene.At(time, () => Things.Select(it => (it.Center, it.Angle, it.Scale)).ToArray());
        foreach (var (name, (center, angle, scale)) in Names.Zip(places))
        {
            yield return new Reading(time, $"{name}.Center.X", center.X);
            yield return new Reading(time, $"{name}.Center.Y", center.Y);
            yield return new Reading(time, $"{name}.Angle", angle);
            yield return new Reading(time, $"{name}.Scale", scale);
        }
    }

    /// <summary>
    /// How far off something is from where its function puts it. The tied one goes by a Number and by the spot, and the
    /// ray to the tied one.
    /// </summary>
    public double FindMissAt(double time) => Scene.At(time, () =>
    {
        var (spot, tied) = (Things[1], Things[^4]);

        return (tied.Center - (X, spot.Center.Y)).Length + (Ray.To - tied.Center).Length + (Ray.From - (5, 0)).Length;
    });

    // the last list in the code, as a curve has one too
    [GeneratedRegex(@"\[([^\[\]]*)\]\);", RegexOptions.RightToLeft)]
    private static partial Regex NamesOfThings();

    [GeneratedRegex(@"\b(it|other|to|by|film\.\w+)\b(?!:)")]
    private static partial Regex NamesInChanges();

    /// <summary>Something together with the code that it is written in.</summary>
    private readonly record struct Quoted<T>(T Value, [CallerArgumentExpression(nameof(Value))] string Code = "");
}
