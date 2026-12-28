// Half a minute about what a matrix does to area. In this folder, dotnet watch opens it in the browser, and shows each
// change as soon as you save this file

using Covary.Animate;
using Covary.Numerics.LinearAlgebra;
using static Covary.Animate.SceneColor;

// one meaning for each colour, all the way through
var (region, edge, basis) = (Apricot, Rust, Green);

var scene = new Scene();
var before = scene.Plane(color: Faint);
var plane = scene.Plane(color: Blue.WithOpacity(0.6));
var square = plane.Rectangle((0, 0), (1, 1), region, edge);
var i = plane.Arrow((1, 0), basis);
var j = plane.Arrow((0, 1), basis);
var blob = plane.Curve(t => Point.Polar(0.8 + 0.2 * Math.Sin(3 * t), t) + (-2, 1), 0, 2 * Math.PI, edge);

double Determinant() => Lu<double>.Factorize(plane.Matrix).Determinant;
var readout = scene.Text((-5.5, 3.6), () => $"area \u00d7 {Determinant():F2}", edge);

scene.Mark("the-square", "Here's a square, one unit each way. Its area is one.");
scene.Add(before);
scene.Play(plane.Draw().Over(1.5));
scene.Play(square.Draw(), i.Grow(), j.Grow());
scene.Play(scene.Camera.ZoomTo((0.5, 0.5), width: 8));
scene.Wait();

scene.Mark("the-question", "If I push these two arrows somewhere else, what happens to the area?");
scene.Play(i.Pulse(), j.Pulse().After(0.3));
scene.Wait(3);

scene.Mark("the-push", "It grows. But by how much?");
scene.Play(scene.Camera.Reset());
scene.Play(
    plane.Apply(Matrix<double>.From([[2, 1], [0.5, 1.5]])).Over(3),
    readout.FadeIn().After(1));
scene.Wait(2);

scene.Mark("any-shape", "And it's the same for any shape you like, because you can fill it with tiny squares.");
scene.Play(blob.Draw().Over(1.5));
scene.Wait(2);

scene.Mark("flat", "So what would it mean for that number to be zero?");
scene.Wait(3);

// back to the start in one go, and then onto a single line
scene.Play(plane.Apply(Lu<double>.Factorize(plane.Matrix).Solve(Matrix<double>.Identity(2))).Over(1.5));
scene.Play(plane.Apply(Matrix<double>.From([[1, 2], [0.5, 1]])).Over(3));
scene.Play(i.Pulse(), j.Pulse());
scene.Wait(3);

scene.Preview();
