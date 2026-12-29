# Covary.Animate

Animations written as C#, for .NET 10 and 11: shapes, text and coordinate planes that move, turn and change over time.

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

One thing can turn into another. Shapes bend, words keep the letters that both have, and groups go member by member:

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

After `square.TurnInto(circle)` the circle is on the scene and the square isn't. To keep the square, turn a copy: `square.Copy().TurnInto(circle)`. To turn two things into one, put them in a group first: `scene.Group(a, b).TurnInto(c)`. A `Text`, a `Curve` or a `Polygon` can also go on as the same object with `ChangeTo`, and an arrow to it stays with it. An arrow to something that turns has to turn as well, in the same `Play`: `arrow.TurnInto(scene.Arrow(circle, target))`.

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

To write the name of a shape, as in `List<Rectangle>` or a method that gives a `Group`, add `using Covary.Animate.Shapes`. Making shapes works without it.

A `Mark` gives a moment a name, and shows up on the bar. For something longer, see [half a minute about determinants](https://github.com/covary-org/Covary/blob/main/examples/Determinant/Program.cs).

| To | Use |
| --- | --- |
| Make shapes | `Dot`, `Segment`, `Arrow`, `Circle`, `Rectangle`, `Polygon`, `Curve` |
| Write words | `Text`, `Label` |
| Put things together | `Group`, `NextTo`, `Plane`, and `Rectangle` round one or several things |
| Bring them in, and take them away | `Draw`, `Grow`, `FadeIn`, `FadeOut`, `Erase`, or `Add` and `Remove` at once |
| Move and change them | `MoveTo`, `MoveBy`, `Rotate`, `ScaleBy`, `FadeTo`, `Recolor`, `Pulse`, `Change` |
| Turn one into another | `TurnInto`, and `ChangeTo` for a `Text`, a `Curve` or a `Polygon` |
| Follow a value | `Number`, `Bind`, `Unbind`, `Live` |
| Say when | `Play`, `Start`, `Wait`, `WaitFor`, and `Over(2)`, `After(1)` and `With(Easing.Linear)` on an animation |
| Choose colours | `Blue`, `Red`, `Ink` and the others of `SceneColor`, `WithOpacity`, and `new Scene(Theme.Paper)` for a light page |
| Look closer | `Camera.ZoomTo`, `Camera.Reset` |
| Save it | `Save`, `SaveClips` |
| Get one picture, or one value | `PictureAt(2.5).ToPng()`, `PictureAt(2.5).ToSvg()`, `scene.At(2.5, () => dot.Center)` |
