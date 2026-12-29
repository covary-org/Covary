using Covary.Animate.Drawing;
using Covary.Animate.Functions;
using Covary.Animate.Geometry;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;
using Covary.Numerics.LinearAlgebra;
using Complex = System.Numerics.Complex;

namespace Covary.Animate.Shapes;

/// <summary>
/// The coordinate plane, as a grid with a line at each whole number. It is a canvas: what is made on it is measured in
/// its coordinates, and moves, fades and leaves with it. It works without being shown.
/// </summary>
public sealed class Plane : Drawable, ICanvas
{
    // the lines through (0, 0) are as wide as any other line, and the rest stay in the background
    private const double GridPerLineWidth = 0.4;

    // how far a plane without limits goes. This covers the picture unless the plane becomes ten times smaller, and a
    // plane that is pressed flat still ends up as one line, where an endless one would fill the picture until the last
    // moment
    private const double Endless = 100;

    // how many points of the grid are enough to see whether a function still gives the same
    private const int MostSamples = 500;

    // for functions that bend the grid. A line all the way across that turns once around has corners of 4 degrees
    private const double StepsAcross = 100;

    private readonly (double Min, double Max)? _x;
    private readonly (double Min, double Max)? _y;
    private readonly SceneColor _color;
    private readonly double _unit;
    private readonly Point _middle;
    private readonly Track<PlaneMap> _map;

    internal Plane(
        ICanvas canvas,
        (double Min, double Max)? x,
        (double Min, double Max)? y,
        SceneColor color,
        Point center,
        double unit)
        : base(canvas, center)
    {
        CheckLimits(x, nameof(x));
        CheckLimits(y, nameof(y));
        ValueChecks.CheckPositive(unit, nameof(unit));

        _x = x;
        _y = y;
        _color = color;
        _unit = unit;
        _middle = (MiddleOf(x), MiddleOf(y));
        _map = Properties.AddSwitch("Apply", PlaneMap.Identity);
    }

    /// <summary>
    /// The matrix the plane has been through so far, also halfway. Throws once another function has been applied.
    /// </summary>
    public Matrix<double> Matrix => _map.Now.Linear?.ToMatrix() ?? throw new InvalidOperationException(
        $"A function has been applied to the {Description}, so there is no matrix for what it has been through");

    Stage ICanvas.Stage => Stage;

    double ICanvas.Unit => _unit;

    bool ICanvas.IsPinned => Placement.IsPinned;

    Mapping ICanvas.OnScene => Placement.OnScene.After(ToOwn);

    internal override bool HasLimits => _x is not null && _y is not null;

    /// <summary>
    /// Takes its coordinates to those of a thing, where (0, 0) is the middle and a unit is one of the scene.
    /// </summary>
    private Mapping ToOwn
    {
        get
        {
            var map = _map.Now;
            var longestStep = map.Linear is null ? LongestSide / StepsAcross : double.PositiveInfinity;

            return new Mapping(point => _unit * (map.Map(point) - _middle), _unit, longestStep: longestStep);
        }
    }

    private double LongestSide => new[] { _x, _y }.Max(limits => limits is var (min, max) ? max - min : 0);

    /// <summary>Where a point of these coordinates is on the scene now.</summary>
    public Point ToScene(Point point)
    {
        Point.CheckFlat(point, nameof(point));

        _ = PlaceToGoBy; // throws if it has turned into something else

        return ((ICanvas)this).OnScene.Map(point);
    }

    /// <summary>
    /// Takes every point p to Ap in a straight line, with whatever is on the plane. Arrows, dots and words keep their
    /// shape. A second matrix works on the result of the first. Throws if it is not 2 by 2.
    /// </summary>
    public Animation Apply(Matrix<double> matrix)
    {
        var next = LinearMap.From(matrix, nameof(matrix));

        return MakeChange(
            nameof(Apply), timing => _map.Change((from, fraction) => from.Then(next, fraction), timing));
    }

    /// <summary>
    /// Takes every point (x, y) to f(x, y) in a straight line. This can bend the lines, so the plane needs limits, and
    /// f has to give a finite point everywhere on the grid. The rules of <see cref="Scene.Live"/> hold for f.
    /// </summary>
    public Animation Apply(Func<double, double, (double X, double Y)> f)
    {
        ArgumentNullException.ThrowIfNull(f);

        return Bend(point => f(point.X, point.Y));
    }

    /// <summary>
    /// Takes every point z = x + iy to f(z) in a straight line, such as z => z * z for complex numbers. The plane needs
    /// limits, and f has to give a finite point everywhere on the grid.
    /// </summary>
    public Animation Apply(Func<Complex, Complex> f)
    {
        ArgumentNullException.ThrowIfNull(f);

        return Bend(point => f(new Complex(point.X, point.Y)));
    }

    /// <summary>The grid, with the two lines through (0, 0) on top.</summary>
    internal override IReadOnlyList<Piece> OwnPieces()
    {
        var toOwn = ToOwn;

        return
        [
            .. GridLines().Select(line => new Line(line.Points, StrokeOf(line.IsAxis))
            {
                Family = line.Points[0].X == line.Points[1].X ? 1 : 2,
            }.Map(toOwn)),
        ];
    }

    private IEnumerable<(bool IsAxis, Point[] Points)> GridLines()
    {
        var reach = FindReach();

        var vertical = WholeNumbers(reach.Left, reach.Right)
            .Select(x => (IsAxis: x == 0, Points: new Point[] { (x, reach.Bottom), (x, reach.Top) }));
        var horizontal = WholeNumbers(reach.Bottom, reach.Top)
            .Select(y => (IsAxis: y == 0, Points: new Point[] { (reach.Left, y), (reach.Right, y) }));

        return vertical.Concat(horizontal).OrderBy(line => line.IsAxis);
    }

    internal override Drawable CopyShape(Copier copier)
    {
        var copy = new Plane(Canvas, _x, _y, _color, (0, 0), _unit);
        copy._map.StartAt(_map.Now);

        return copy;
    }

    Point ICanvas.FromScene(Point point) => FromScene(FindInvertible(), point);

    Point ICanvas.MapBackArrow(Point arrow) => FindInvertible().MapBack(arrow);

    private Point FromScene(LinearMap matrix, Point point) =>
        matrix.MapBack(Placement.Free.FromScene(point) / _unit + _middle);

    /// <summary>The matrix that it has been through. Throws if there is no way back.</summary>
    private LinearMap FindInvertible()
    {
        if (_map.Now.Linear is not { } matrix)
        {
            throw new InvalidOperationException(
                $"A function has been applied to the {Description}, so it is not known which of its points one sees "
                + "at a point of the scene");
        }

        if (matrix.Determinant == 0)
        {
            throw new InvalidOperationException(
                $"The {Description} has been pressed flat, so there is not one point of it at a point of the scene");
        }

        return matrix;
    }

    private Animation Bend(Func<Point, Point> f)
    {
        if (!HasLimits)
        {
            throw new InvalidOperationException(
                "Only a plane with limits can go through a function that is not a matrix. Give it some, such as "
                + "x: (-5, 5), y: (-3, 3)");
        }

        var function = new PlaneFunction(f, this);

        return MakeChange(nameof(Apply), timing =>
        {
            var before = _map.At(timing.Start);
            _map.Change((from, fraction) => from.Then(function.Map, fraction), timing);

            Stage.Animator.AfterPlay(() =>
            {
                // goes through the whole grid once, so that a point without an image is found here and not in a picture
                Stage.Clock.At(timing.End, OwnPieces);

                function.StartAt(timing.Start, Stage.Clock.At(timing.Start, () => TakeSamples(before)));
                Stage.Functions.Add(function);
            });
        });
    }

    /// <summary>Some points all over the grid, where a map takes them.</summary>
    private Point[] TakeSamples(PlaneMap map)
    {
        Point[] all = [.. GridLines().SelectMany(line => Polyline.Refine(line.Points, LongestSide / StepsAcross))];
        var every = 1 + all.Length / MostSamples;

        return [.. all.Where((_, k) => k % every == 0).Select(map.Map)];
    }

    /// <summary>
    /// The part of the grid to draw, in its coordinates: up to the limits or, where there are none, up to the edges of
    /// what the camera sees.
    /// </summary>
    private Box FindReach()
    {
        var all = new Box(-Endless, -Endless, Endless, Endless);
        var seen = !HasLimits && _map.Now.Linear is { Determinant: not 0 } matrix
            ? Box.Around([.. Stage.Camera.View.Corners.Select(corner => FromScene(matrix, corner))])
            : all;
        var (x, y) = (_x ?? Clamp(seen.Left, seen.Right), _y ?? Clamp(seen.Bottom, seen.Top));

        return new Box(x.Min, y.Min, x.Max, y.Max);

        static (double Min, double Max) Clamp(double min, double max) =>
            (Math.Clamp(min, -Endless, Endless), Math.Clamp(max, -Endless, Endless));
    }

    private Stroke StrokeOf(bool isAxis) => new(_color, (isAxis ? 1 : GridPerLineWidth) * Stage.Theme.LineWidth);

    private static IEnumerable<double> WholeNumbers(double min, double max)
    {
        for (var k = Math.Ceiling(min); k <= max; k++) yield return k;
    }

    private static double MiddleOf((double Min, double Max)? limits) =>
        limits is var (min, max) ? (min + max) / 2 : 0;

    private static void CheckLimits((double Min, double Max)? limits, string name)
    {
        if (limits is not var (min, max)) return;
        ValueChecks.CheckFinite(min, name);
        ValueChecks.CheckFinite(max, name);
        if (min >= max) throw new ArgumentException($"{name} goes from {min} to {max}, but has to go upwards", name);
    }
}
