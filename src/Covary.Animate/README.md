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

`Preview` opens the film in your browser. The space bar plays it, the arrow keys go one picture on or back, and there is a bar to drag. The picture is 16 units wide and 9 high, with (0, 0) in the middle. Times are in seconds. Angles are in radians, so a quarter turn is `Math.PI / 2`.

The package isn't on NuGet yet. For now, clone this repository and make a folder for your films beside it. There, put the program above in a file such as `film.cs`, with the way to the library as its first line:

```
#:project ../Covary/src/Covary.Animate
```

Start it with `dotnet watch film.cs`, which can take a minute the first time. After that, each time you save the file, the page shows the new film at the second where you were. `dotnet watch` may warn that a change has no effect until you restart (ENC0118). You can ignore that, because `Preview` runs the script again.

## Boxes and arrows

Things can follow others. An arrow between two boxes stays with them, and so does a label:

```csharp
using Covary.Animate;
using Covary.Animate.Shapes;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var boxes = scene.Row((0, 0), [Box("browser"), Box("server"), Box("database")], gap: 2);
var there = scene.Arrow(boxes[0], boxes[1]);
var further = scene.Arrow(boxes[1], boxes[2]);

scene.Play(Animation.Staggered(0.3, boxes.Members.Select(box => box.FadeIn())));
scene.Play(there.Grow(), further.Grow().After(0.5));
scene.Play(boxes[1].MoveBy((0, 2)), boxes[1].Recolor(Rust));
scene.Play(scene.Camera.ZoomTo(boxes[1], margin: 1));

scene.Preview();

Rectangle Box(string name)
{
    var box = scene.Rectangle((0, 0), width: 3, height: 1.2, Blue);
    box.Label(name, Side.Inside);

    return box;
}
```

Making a shape needs only `using Covary.Animate`. To write the name of its type, as in the last method, add `Covary.Animate.Shapes`, or `Covary.Animate.Graphs` for `Axes`, `Graph` and `Bars`.

`Row`, `Column` and `Table` put things in their places once, and each of them can move freely after that. `NextTo` keeps a thing beside another until you call `Unbind`. An arrow between two things, or a rectangle round one, belongs to them for good. To take it elsewhere, turn it into another one: `there.TurnInto(scene.Arrow(boxes[0], boxes[2]))`.

## Numbers that change

A `Number` changes over time, and other things can be worked out from it:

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

`dot.Center = (x, 0)` reads `x` once. `Bind` goes on reading it until `dot.Unbind()`, and works for the camera too: `scene.Camera.Bind(c => c.Center = dot.Center)`. If a shape has to be made again for each picture, such as a polygon whose number of corners changes, use `scene.Live(() => ...)`.

## One thing into another

`TurnInto` bends one shape into another. Between two texts, the letters that both have go to their new places:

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

After `square.TurnInto(circle)` the circle is on the scene and the square isn't. To keep the square, turn a copy: `square.Copy().TurnInto(circle)`. Several things turn into one with `new Drawable[] { a, b }.TurnInto(c)`. With `ChangeTo`, a text, a curve or a polygon stays the same object, so an arrow to it stays too.

Between two groups, words go to words and shapes to shapes. Whatever finds no partner fades.

## Text

Words can be taken out of a text, to be coloured, moved or turned into something, while the rest stays:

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

If a word is there several times, `text["the", 1]` is the second. A line break in the text, `\n`, starts a new line.

## Paths

A thing can go along any path, and leave a trail:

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

The path is a function of t from 0 to 1, and the thing has to be at its start already. For a curve or an `Arc` it is `dot.MoveAlong(curve.At)`.

## Graphs and charts

A graph on numbered axes, and its tangent, which follows a number:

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

Whatever you make on axes is in their coordinates, goes along with them, and is cut off at their edges. So a point on axes is another place on the scene, and `scene.Dot(graph.At(2))` throws. Write `axes.Dot(graph.At(2))`, or `axes.ToScene(graph.At(2))` for the point of the scene.

Each bar of a chart is a thing of its own, with its own height, colour and label:

```csharp
using Covary.Animate;
using static Covary.Animate.SceneColor;

var scene = new Scene();
var axes = scene.Axes(x: (-0.6, 3.6), y: (0, 100), width: 10, height: 6, yLabel: "% of the air",
    xNames: ["nitrogen", "oxygen", "argon", "carbon dioxide"]);
var title = scene.Text((0, 4), "Earth", font: Font.Bold);
var bars = axes.Bars([0, 1, 2, 3], [78.1, 20.9, 0.9, 0.04]);
foreach (var bar in bars.Members) bar.Label(() => $"{bar.Height:F1}");

scene.Play(axes.Draw(), title.FadeIn(), Animation.Staggered(0.3, bars.Members.Select(bar => bar.Draw())));
scene.Wait();
scene.Play(bars.ChangeTo([2.6, 0.2, 1.9, 95.1]).Over(2), title.ChangeTo("Mars"));
scene.Play(bars.Members[3].Recolor(Rust));

scene.Preview();
```

## Matrices

A matrix applied to a plane takes along everything on it:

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
scene.Mark("shear", "Everything slides to the right.");
scene.Play(plane.Apply(Matrix<double>.From([[1, 1], [0, 1]])).Over(3));

scene.Preview();
```

`Mark` gives a moment a name, which the preview shows on its bar with the line to be spoken there. The line can be left out. For something longer, see [half a minute about determinants](https://github.com/covary-org/Covary/blob/main/examples/Determinant/Program.cs).

## Save a film

Put `scene.Save("film.mp4")` before the preview, or in its place. The ending says what is written:

| Path | What you get |
| --- | --- |
| `film.mp4` | A video that plays nearly everywhere |
| `film.webm` | A video for a web page |
| `film.mov` | ProRes 4444 with nothing behind the shapes, to lay over something else in a video editor. These files are large |
| `film/` | A folder with a PNG file for each picture |

It has 1080 rows of pixels and 60 pictures a second, unless you say otherwise: `scene.Save("film.mp4", height: 720, framesPerSecond: 30)`. The videos need [ffmpeg](https://ffmpeg.org), which isn't part of the package. On a Mac you get it with `brew install ffmpeg`, on Windows with `winget install ffmpeg`, and on Linux from your package manager.

`scene.SaveClips("clips")` writes one video from each mark to the next, such as `shear.mp4`, and `script.txt` with the times and the lines to speak.

## If something doesn't show

- A shape that was only made isn't in the film yet. `scene.Add(shape)` shows it at once, and `Draw`, `Grow` or `FadeIn` in `scene.Play` bring it in.
- `double y = x * x` and `$"x = {x}"` keep the value of that moment. Give a function, as in `scene.Text((0, 0), () => $"x = {x:F1}")`.
- The numbers and labels of axes are outside of their `width` and `height`, and need about one unit of room.
- Text that is wider than the picture is cut. Make it smaller with `size`, or break the line.

## What there is

| To | Use |
| --- | --- |
| Make shapes | `Dot`, `Segment` for a straight line, `Arrow`, `Circle`, `Rectangle`, `Polygon`, `Curve`, `Arc`, `Trail` |
| Draw on axes or a plane | `Axes`, `Plane`, `Function`, `FillUnder`, `FillBetween`, `Bars`, `Scatter`, `Contours`, `VectorField`, `SlopeField` |
| Write words | `Text`, `Label`, `text["word"]`, and `font: Font.Bold` or `Font.Code` |
| Put things together | `Group`, `Row`, `Column`, `Table`, `NextTo`, and `Rectangle` round one or several things |
| Draw thicker or dashed lines | `lineWidth: 8`, where 4 is usual, and `dashed: true` |
| Put one behind another | `OnLayer(-1)` in the line that makes it |
| Bring them in, and take them away | `Draw`, `Grow`, `FadeIn`, `FadeOut`, `Erase`, or `Add` and `Remove` at once |
| Clear the scene | `scene.Play(scene.Shown.Select(it => it.FadeOut()))` |
| Move and change them | `MoveTo`, `MoveBy`, `MoveAlong`, `Rotate`, `ScaleBy`, `FadeTo`, `Recolor`, `Pulse`, and `Change(c => c.Radius = 3)` for any property |
| Turn one into another | `TurnInto`, and `ChangeTo` for a text, a curve, a polygon, a graph, an area or bars |
| Follow a value | `Number`, `Bind`, `Unbind`, `Live` |
| Say when | `Play`, `Start`, `Wait`, `WaitFor`, and `Over(2)` and `After(1)` on an animation |
| Play several | `Animation.Together`, `InTurn`, `Staggered` |
| Change the speed on the way | `With(Easing.Linear)`, or `SpeedUp`, `SlowDown`, `ThereAndBack`, and `Smooth`, which it is if you say nothing |
| Choose colours | `Blue`, `Apricot`, `Green`, `Rust`, `Red`, `Ink`, `Quiet`, `Faint` and `Background` of `SceneColor`, `FromHex("#3366cc")`, `WithOpacity(0.5)` |
| Choose a theme | `new Scene(Theme.Paper)` is dark on a light page. `Theme.Night` is the other way round, and the default |
| Look closer | `Camera.ZoomTo`, `Camera.Reset`, and `ZoomTo` of axes |
| Get one picture, or one value | `PictureAt(2.5).ToPng()`, `PictureAt(2.5).ToSvg()`, `scene.At(2.5, () => dot.Center)` |

It can't show image files, play sound or draw in 3D.

The letters are those of the fonts Inter and JetBrains Mono, which are under the SIL Open Font License. The rest is under the MIT license.
