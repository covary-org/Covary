using System.Globalization;
using Covary.Animate.Shapes;
using Covary.Numerics.LinearAlgebra;

namespace Covary.Animate.Tests.Scripts;

/// <summary>Pictures can be drawn on many threads at once, and are the same as one after another.</summary>
public class SideBySideTests
{
    private const int Pictures = 24;

    [Fact]
    public void PictureAt_OnManyThreads_GivesTheSamePictures()
    {
        // the second one has never been asked before, so its threads come to an unchecked script all at once
        var (scene, other) = (MakeFilm(), MakeFilm());
        var times = Enumerable.Range(0, Pictures).Select(k => k * scene.Time / (Pictures - 1)).ToArray();
        var expected = times.Select(time => scene.PictureAt(time).ToSvg()).ToArray();
        Assert.Equal(Pictures, expected.Distinct().Count());

        foreach (var film in new[] { scene, other })
        {
            var pictures = new string[Pictures];
            Parallel.For(
                0,
                Pictures,
                new ParallelOptions { MaxDegreeOfParallelism = 8 },
                k => pictures[k] = film.PictureAt(times[k]).ToSvg());

            Assert.Equal(expected, pictures);
        }
    }

    /// <summary>A little of everything that a scene can have.</summary>
    private static Scene MakeFilm()
    {
        var scene = new Scene();
        var x = scene.Number(-1);
        var plane = scene.Plane(x: (-3, 3), y: (-2, 2), SceneColor.Blue);
        var grid = scene.Plane(color: SceneColor.Faint);
        var title = scene.Text((0, 3.8), "A little of everything");
        title.Pinned = true;

        var tangent = scene.Live(() => plane.Segment((x - 1, x * x - 2 * x), (x + 1, x * x + 2 * x), SceneColor.Rust));
        var dot = scene.Live(() =>
        {
            var point = plane.Dot((x, x * x));
            point.Label("P", Side.Left);

            return point;
        });
        dot.Label(() => x.ToString("F2", CultureInfo.InvariantCulture), Side.Right);
        var readout = scene.Text((-5, 3), () => $"{(int)(10 * scene.Time)}", SceneColor.Green);

        // a row of groups, with a frame round one of them and an arrow from another to the dot
        var row = Enumerable.Range(0, 5)
            .Select(k => scene.Group<Dot>(scene.Dot((-6 + k, -3)), scene.Dot((-5.7 + k, -3))))
            .ToArray();
        for (var k = 1; k < row.Length; k++) row[k].NextTo(row[k - 1], Side.Right);
        var frame = scene.Rectangle(row[2]);
        var arrow = scene.Arrow(row[4], dot);

        scene.Add(grid, title);
        scene.Play(plane.Draw(), row[0].Grow());
        scene.Add(row[1..]);
        scene.Play(tangent.Draw(), dot.FadeIn(), readout.Draw(), frame.FadeIn());
        scene.Add(arrow);
        scene.Start(x.To(1).Over(3).With(t => t * t));
        scene.Play(plane.Apply(Matrix<double>.From([[1, 0.5], [0, 1]])), row[0].MoveBy((1, 0.5)));
        scene.Play(plane.Apply((a, b) => (a, b + 0.2 * Math.Sin(a))), scene.Camera.ZoomTo(dot, margin: 3));
        scene.Play(tangent.MoveBy((0, 1)), dot.Pulse(), row[0].Rotate(1));

        // these remember something from one picture to the next, which all threads share
        var axes = scene.Axes((-3, 3), (-1, 1), center: (4, 0), width: 6, height: 4);
        var graph = axes.Function(t => Math.Sin(t + x), SceneColor.Green);
        scene.Add(axes, graph, scene.Trail(row[0], SceneColor.Red, seconds: 1, fading: true));
        scene.Play(
            plane.FadeOut(),
            scene.Camera.Reset(),
            row[0].MoveBy((0, 2)),
            title.ChangeTo("Everything, a little"),
            graph.ChangeTo(Math.Cos),
            row[1].Copy().TurnInto(scene.Rectangle((0, 2), 1, 1)));

        return scene;
    }
}
