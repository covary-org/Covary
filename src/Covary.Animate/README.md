# Covary.Animate

Animations written as C#, for .NET 10 and 11: shapes, text, graphs and coordinate planes that move, turn and change over time.

```csharp
using Covary.Animate;

var scene = new Scene();
var circle = scene.Circle((0, 0), radius: 2, SceneColor.Blue);

scene.Play(circle.Draw());
scene.Play(circle.MoveTo((4, 0)).Over(2));
scene.Wait();

scene.Preview();
```

`Preview` opens the film in your browser, with a bar to drag. The space bar plays it, and the arrow keys go one picture on or back. The picture is 16 units wide and 9 high, with (0, 0) in the middle, and times are in seconds.

A film can be a single file, `film.cs`. The package isn't on NuGet yet, so for now its first line has to lead to a clone of this repository:

```
#:project ../Covary/src/Covary.Animate
```

Start it with `dotnet watch film.cs`. Each time you save, the page shows the new film at the second where you were. `dotnet watch` may warn that a change to top-level code has no effect until you restart (ENC0118), but `Preview` runs the script again, so it does.

When the film is done, put `scene.Save("film.mp4")` before the preview, or in its place. The ending says what is written:

| Path | What you get |
| --- | --- |
| `film.mp4` | A video that plays nearly everywhere |
| `film.webm` | A video for a web page |
| `film.mov` | ProRes 4444 with nothing behind the shapes, to lay over something else in a video editor. These files are large |
| `film/` | A folder with a PNG file for each picture |

It has 1080 rows of pixels and 60 pictures a second, unless you say otherwise: `scene.Save("film.mp4", height: 720, framesPerSecond: 30)`. The videos need [ffmpeg](https://ffmpeg.org), which isn't part of the package. On a Mac you get it with `brew install ffmpeg`, on Windows with `winget install ffmpeg`, and on Linux from your package manager.

If you speak over the film, name each part with its line: `scene.Mark("shear", "Everything slides to the right.")`. Then `scene.SaveClips("clips")` writes `shear.mp4` and one like it for every other mark, and `script.txt` with the times and the lines.

A number that changes, and what follows from it:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var plane = scene.Plane(color: Faint);
var x = scene.Number(-2);

// both are worked out again for each picture
var dot = plane.Dot((0, 0), Rust).Bind(d => d.Center = (x, x * x / 2));
var words = scene.Text((-6, 3.5), () => $"x = {x:F1}", Rust);

scene.Add(plane, plane.Curve(t => (t, t * t / 2), -3, 3, Blue), dot, words);
scene.Play(x.To(2).Over(4));

scene.Preview();
```

`dot.Center = (x, 0)` reads `x` once, and `Bind` goes on reading it until `dot.Unbind()`. It works for the camera too: `scene.Camera.Bind(c => c.Center = dot.Center)`. A height grows from the middle, so a bar that stands on a line needs both: `bar.Bind(b => { b.Height = h; b.Center = (0, h / 2); })`.

For a shape that has to be drawn again each time, such as the area under a curve up to `x`, there is `scene.Live(() => ...)`. Words from a function are one too, so they follow their numbers and have no `ChangeTo`.

One thing can turn into another. Shapes bend, and words keep the letters that both have:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var square = scene.Rectangle((-4, 0), 3, 3, Blue);
var circle = scene.Circle((0, 0), radius: 2, Rust);
var dots = scene.Group(Enumerable.Range(0, 5).Select(k => scene.Dot((2 * k - 4, 0), Green, radius: 0.4)));
var words = scene.Text((0, 3), "one square");

scene.Add(square, words);
scene.Play(square.TurnInto(circle), words.ChangeTo("one circle"));
scene.Play(circle.TurnInto(dots).Over(2), words.ChangeTo("five dots").Over(2));

scene.Preview();
```

After `square.TurnInto(circle)` the circle is on the scene and the square isn't. To keep the square, turn a copy: `square.Copy().TurnInto(circle)`. Several things turn into one with `new Drawable[] { a, b }.TurnInto(c)`, also if they are members of groups: `rows.Select(row => row.Members[0]).TurnInto(tile)`.

Groups whose members are alike, such as two rows of cards, go member by member in order. If one has more, several go to one, and members that say the same go to each other. Otherwise words go to words, closed shapes to closed shapes, and lines and arrows to lines and arrows, and several can go into one or come out of it. What has no partner of its own kind goes to something that has none either, as a word goes to a circle, or fades where it is.

A `Text`, a `Curve` or a `Polygon` can also go on as the same object with `ChangeTo`, and an arrow to it stays with it. An arrow to something that turns has to turn as well, in the same `Play`: `arrow.TurnInto(scene.Arrow(circle, target))`.

`Row`, `Column` and `Table` put things in their places once, and give a group whose members can move freely after that. Words can be taken out of a text, to be coloured, moved, framed or turned into something, while the rest stays:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var text = scene.Text((0, 2), "red, green and blue", size: 0.8);
var table = scene.Table(
    (0, -1),
    [
        [scene.Text((0, 0), "name", font: Font.Bold), scene.Text((0, 0), "code", font: Font.Bold)],
        [scene.Text((0, 0), "red", Red), scene.Text((0, 0), "#FF0000", font: Font.Code)],
        [scene.Text((0, 0), "blue", Blue), scene.Text((0, 0), "#0000FF", font: Font.Code)],
    ],
    align: [Side.Left, Side.Right]);

scene.Play(text.FadeIn(), table[0].FadeIn());
foreach (var (row, word) in new[] { (1, "red"), (2, "blue") })
{
    var marker = scene.Rectangle(text[word], margin: 0.05, fill: Faint).OnLayer(-1);
    scene.Play(marker.FadeIn(), text[word].Recolor(table[row][0].Color));
    scene.Play(text[word].Copy().TurnInto(table[row][0]), table[row][1].FadeIn());
}

scene.Preview();
```

If a word is there several times, `text["the", 1]` is the second. `NextTo` keeps a thing beside another, whatever that does, until `Unbind` lets it go.

A thing can go along a curve or any other path, and leave a trail:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var sun = scene.Dot((-3, 0), Apricot, radius: 0.5);
var planet = scene.Dot((0, 0), Blue, radius: 0.2);

scene.Add(sun, planet, scene.Trail(planet, Blue, seconds: 2, fading: true));
scene.Play(
    sun.MoveBy((6, 0)).Over(5),
    planet.MoveAlong(t => sun.Center + Point.Polar(3, 2 * Math.Tau * t)).Over(5).With(Easing.Linear));

scene.Preview();
```

For a curve it is `dot.MoveAlong(curve.At)`, and `scene.Arc(center, radius, from, to)` is a part of a circle. The dot has to be at the start of it already.

Axes with numbers, a graph, and its tangent, which follows a number:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var axes = scene.Axes(x: (-3, 3), y: (-2, 2), xLabel: "x");
var x = scene.Number(-2.5);

var graph = axes.Function(Math.Sin, Blue);
var tangent = axes.Function(t => Math.Sin(x) + Math.Cos(x) * (t - x), Rust);
var dot = axes.Dot((0, 0), Rust).Bind(d => d.Center = graph.At(x));

scene.Play(axes.Draw(), graph.Draw());
scene.Play(tangent.Draw(), dot.Grow());
scene.Play(x.To(2.5).Over(5));
scene.Play(tangent.FadeOut(), dot.FadeOut());
scene.Play(graph.ChangeTo(Math.Cos), graph.Recolor(Green));

scene.Preview();
```

What is made on axes is in their coordinates, goes along with them, and is cut off at their edges. `axes.ZoomTo` goes to other limits. A point on axes is another place on the scene, so `scene.Dot(graph.At(2))` throws: write `axes.Dot(graph.At(2))`, or `axes.ToScene(graph.At(2))` for the point of the scene. After a sum, as in `graph.At(2) + (0, 1)`, nothing can notice that any more.

Bars go to other heights in the same way, and each is a thing of its own:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var axes = scene.Axes(x: (-0.6, 3.6), y: (0, 50), width: 9, height: 6, yLabel: "percent",
    xNames: ["bus", "train", "bicycle", "on foot"]);
var bars = axes.Bars([0, 1, 2, 3], [32, 41, 9, 18]);

scene.Play(axes.Draw(), Animation.Staggered(0.3, bars.Members.Select(bar => bar.Draw())));
scene.Play(bars.ChangeTo([20, 24, 35, 21]).Over(2));
scene.Play(bars.Members[2].Change(bar => bar.Fill = Rust));
bars.Members[2].Label("35");
scene.Wait();

scene.Preview();
```

A matrix applied to a plane, which takes along everything on it:

```csharp
using Covary.Animate;
using Covary.Numerics.LinearAlgebra;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var plane = scene.Plane(color: Blue);
var i = plane.Arrow((1, 0), Green);
var j = plane.Arrow((0, 1), Rust);

scene.Play(plane.Draw());
scene.Play(i.Grow(), j.Grow().After(0.5));
scene.Mark("shear");
scene.Play(plane.Apply(Matrix<double>.From([[1, 1], [0, 1]])).Over(3));

scene.Preview();
```

To write the name of a shape, as in `List<Rectangle>` or a method that gives a `Group`, add `using Covary.Animate.Shapes`, and `using Covary.Animate.Graphs` for `Axes`, `Graph` and `Bars`. Making shapes works without it.

A `Mark` gives a moment a name, and shows up on the bar. For something longer, see [half a minute about determinants](https://github.com/covary-org/Covary/blob/main/examples/Determinant/Program.cs).

| To | Use |
| --- | --- |
| Make shapes | `Dot`, `Segment`, `Arrow`, `Circle`, `Rectangle`, `Polygon`, `Curve`, `Arc`, `Trail` |
| Draw on axes or a plane | `Axes`, `Function`, `FillUnder`, `FillBetween`, `Bars`, `Scatter`, `Contours`, `VectorField`, `SlopeField` |
| Write words | `Text`, `Label`, `text["word"]` for a part of them, and `font: Font.Bold` or `Font.Code` |
| Put things together | `Group`, `Row`, `Column`, `Table`, `NextTo`, `Plane`, and `Rectangle` round one or several things |
| Put one behind another | `OnLayer(-1)` in the line that makes it |
| Bring them in, and take them away | `Draw`, `Grow`, `FadeIn`, `FadeOut`, `Erase`, or `Add` and `Remove` at once |
| Move and change them | `MoveTo`, `MoveBy`, `MoveAlong`, `Rotate`, `ScaleBy`, `FadeTo`, `Recolor`, `Pulse`, `Change` |
| Turn one into another | `TurnInto`, and `ChangeTo` for a `Text`, a `Curve`, a `Polygon`, a graph, an area or bars |
| Follow a value | `Number`, `Bind`, `Unbind`, `Live` |
| Say when | `Play`, `Start`, `Wait`, `WaitFor`, and `Over(2)`, `After(1)` and `With(Easing.Linear)` on an animation |
| Choose colours | `Blue`, `Red`, `Ink` and the others of `SceneColor`, `WithOpacity`, and `new Scene(Theme.Paper)` for a light page |
| Look closer | `Camera.ZoomTo`, `Camera.Reset`, and `ZoomTo` of axes |
| Save it | `Save`, `SaveClips` |
| Get one picture, or one value | `PictureAt(2.5).ToPng()`, `PictureAt(2.5).ToSvg()`, `scene.At(2.5, () => dot.Center)` |
