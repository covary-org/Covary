using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Numerics;
using Covary.Plots.Layout;
using Covary.Plots.Layout.Axes;
using Covary.Plots.Marks;

namespace Covary.Animate.Graphs;

/// <summary>
/// What <see cref="Axes"/> and a <see cref="Plane"/> share: graphs, and what else is made from a function or from
/// numbers. They are canvases, so everything in <see cref="CanvasExtensions"/> can be made on them as well. They work
/// without being shown.
/// </summary>
/// <remarks>
/// A point of theirs is no point of the scene: <c>scene.Dot(graph.At(2))</c> throws on axes. Write
/// <c>axes.Dot(graph.At(2))</c>, or <c>scene.Dot(axes.ToScene(graph.At(2)))</c> for one that does not go with the axes.
/// </remarks>
public abstract class FlatCoordinates : Drawable, ICanvas
{
    // see-through, so that the axes and a graph can still be seen
    private const double AreaOpacity = 0.35;

    // many arrows side by side, as thin as they can be and still have a head
    private const double FieldPerLineWidth = 0.75;

    // of a cell of the grid, so that no arrow touches the next
    private const double LongestPerCell = 0.9;

    // of the longest, as a shorter one would only be a spot
    private const double ShortestPerLongest = 0.02;

    private protected FlatCoordinates(ICanvas canvas, Point center) : base(canvas, center)
    {
    }

    Stage ICanvas.Stage => Stage;

    double ICanvas.Unit => Unit;

    bool ICanvas.IsPinned => Placement.IsPinned;

    Mapping ICanvas.OnScene => Placement.OnScene.After(ToOwn);

    Edges? ICanvas.Edges => FindEdges();

    /// <summary>From the left edge to the right, or null if it goes on for ever.</summary>
    internal abstract (double Min, double Max)? LimitsOfX { get; }

    /// <summary>From the lower edge to the upper, or null.</summary>
    internal abstract (double Min, double Max)? LimitsOfY { get; }

    /// <summary>How long 1 is on the scene along x, before the thing has moved or grown.</summary>
    internal abstract double UnitOfX { get; }

    /// <summary>The same along y.</summary>
    internal abstract double UnitOfY { get; }

    /// <summary>How long a unit of what keeps its shape is, such as a word.</summary>
    private protected abstract double Unit { get; }

    /// <summary>Takes its coordinates to those of a thing, where (0, 0) is the middle and a unit is one of the scene.
    /// </summary>
    private protected abstract Mapping ToOwn { get; }

    /// <summary>Where a point of these coordinates is on the scene now.</summary>
    public Point ToScene(Point point)
    {
        Point.CheckFinite(point, nameof(point));
        point.CheckIsOn(this, nameof(point));

        _ = PlaceToGoBy; // throws if it has turned into something else

        return ((ICanvas)this).OnScene.Map(point);
    }

    /// <summary>
    /// The graph of a function, from one edge to the other unless it has ends of its own. NaN and infinity leave a gap,
    /// and so does a pole. The rules of <see cref="Scene.Live"/> hold for the function, so it can go by a Number.
    /// </summary>
    /// <remarks>
    /// A jump is joined by a line that goes straight up. Two graphs that end there leave that out. Throws on a plane
    /// without limits if an end is missing.
    /// </remarks>
    public Graph Function(
        Func<double, double> f,
        SceneColor? color = null,
        double? from = null,
        double? to = null,
        double? lineWidth = null,
        bool dashed = false)
    {
        ArgumentNullException.ThrowIfNull(f);

        return Graph.Make(
            this,
            f,
            new Domain(this, from, to),
            color ?? SceneColor.Ink,
            lineWidth ?? Stage.Theme.LineWidth,
            dashed);
    }

    /// <summary>
    /// The area between a function and 0, in a see-through Blue if it has no colour. Where the function has no finite
    /// height it throws, here or in the picture.
    /// </summary>
    public FilledArea FillUnder(
        Func<double, double> f, SceneColor? fill = null, double? from = null, double? to = null) =>
        FillBetween(_ => 0, f, fill, from, to);

    /// <summary>The area between two functions, such as a band of uncertainty, with the rules of FillUnder.</summary>
    public FilledArea FillBetween(
        Func<double, double> lower,
        Func<double, double> upper,
        SceneColor? fill = null,
        double? from = null,
        double? to = null)
    {
        ArgumentNullException.ThrowIfNull(lower);
        ArgumentNullException.ThrowIfNull(upper);

        return FilledArea.Make(
            this, lower, upper, new Domain(this, from, to), fill ?? SceneColor.Blue.WithOpacity(AreaOpacity));
    }

    /// <summary>
    /// A bar from 0 to each height, in Blue if it has no colour. Each stands around its x, and there is some room
    /// between the two that are closest. Throws if the lengths differ, or if x does not go upwards.
    /// </summary>
    public Bars Bars(ReadOnlySpan<double> x, ReadOnlySpan<double> heights, SceneColor? fill = null)
    {
        CheckPoints(x, heights, nameof(heights));
        if (x.IsEmpty) throw new ArgumentException("At least one bar is required", nameof(x));
        for (var i = 1; i < x.Length; i++)
        {
            if (x[i] <= x[i - 1])
                throw new ArgumentException($"x[{i}] is {x[i]}, but must be more than {x[i - 1]}", nameof(x));
        }

        // a gap shows that nothing lies between two bars
        var width = 0.8 * BarLayout.SmallestGap(x);
        var bars = new Bar[x.Length];
        for (var i = 0; i < x.Length; i++) bars[i] = new Bar(this, x[i], width, heights[i], fill ?? SceneColor.Blue);

        return new Bars(this, bars);
    }

    /// <summary>A dot at each point. The members are the dots, in the order of the points.</summary>
    public Group<Dot> Scatter(
        ReadOnlySpan<double> x, ReadOnlySpan<double> y, SceneColor? color = null, double radius = 0.08)
    {
        CheckPoints(x, y, nameof(y));

        var dots = new Dot[x.Length];
        for (var i = 0; i < x.Length; i++) dots[i] = this.Dot((x[i], y[i]), color, radius);

        return this.Group<Dot>(dots);
    }

    /// <summary>
    /// The lines on which a function of x and y has these heights, as on a map of hills. The members go from the lowest
    /// height to the highest, and each is a group, as one height can have several lines or none.
    /// </summary>
    /// <remarks>
    /// The function is asked once now, at 101 by 101 points from edge to edge, and has to be finite at each. For one
    /// that changes, put this in a Live. Without a colour they are Blue, and the lower ones are fainter.
    /// </remarks>
    public Group<Group> Contours(
        Func<double, double, double> f, IEnumerable<double> heights, SceneColor? color = null)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(heights);
        double[] sorted = [.. heights.Order()];
        for (var i = 0; i < sorted.Length; i++) ValueChecks.CheckFinite(sorted[i], $"{nameof(heights)}[{i}]");

        var (x, y) = FindLimits();
        var grid = Ask(() => new HeightGrid(
            f, new AxisRange(x.Min, x.Max), new AxisRange(y.Min, y.Max), double.Lerp, double.Lerp));

        return this.Group<Group>(sorted.Select((height, i) => this.Group(
            ContourLines.Join(MarchingSquares.Line(new Tick(height, ""), grid).Pieces)
                .Select(line => this.Curve(line, color ?? ColorOf(i))))));

        // half is still seen well on both themes
        SceneColor ColorOf(int i) =>
            SceneColor.Blue.WithOpacity(sorted.Length < 2 ? 1 : double.Lerp(0.4, 1, i / (sorted.Length - 1.0)));
    }

    /// <summary>
    /// The arrow that a function gives at each point, such as a gradient or a velocity, one for each cell of a grid.
    /// The longest just fits its cell, and the others are in proportion. Return NaN to leave one out.
    /// </summary>
    /// <remarks>
    /// The function is asked once now. For a field that changes, put this in a Live. An arrow under a fiftieth of the
    /// longest is not there, as it would be a spot, so the group can have fewer members than there are cells.
    /// </remarks>
    public Group<Arrow> VectorField(
        Func<double, double, (double X, double Y)> f, SceneColor? color = null, int columns = 17, int rows = 11)
    {
        ArgumentNullException.ThrowIfNull(f);

        return MakeField(f, color, columns, rows, isEqual: false);
    }

    /// <summary>
    /// The direction field of the differential equation $y' = f(x, y)$: arrows of one length that point the way that x
    /// increases. A solution through the middle of an arrow runs along it. A slope that is not finite has none.
    /// </summary>
    /// <remarks>Asked once, in the same way as a vector field.</remarks>
    public Group<Arrow> SlopeField(
        Func<double, double, double> f, SceneColor? color = null, int columns = 17, int rows = 11)
    {
        ArgumentNullException.ThrowIfNull(f);

        return MakeField((x, y) => (1, f(x, y)), color, columns, rows, isEqual: true);
    }

    /// <summary>
    /// The middle of the box around some points, as far as it is inside of the edges. For the center of a graph, which
    /// can go up for ever.
    /// </summary>
    internal Point MiddleOf(IEnumerable<IReadOnlyList<Point>> lines)
    {
        Point[] all = [.. lines.SelectMany(line => line)];
        var (x, y) = (LimitsOfX, LimitsOfY);
        if (all.Length == 0) return (x is var (left, right) ? (left + right) / 2 : 0, 0);
        var box = Box.Around(all);

        return new Box(Clamp(box.Left, x), Clamp(box.Bottom, y), Clamp(box.Right, x), Clamp(box.Top, y)).Center;

        static double Clamp(double value, (double Min, double Max)? limits) =>
            limits is var (min, max) ? Math.Clamp(value, min, max) : value;
    }

    /// <summary>
    /// What is left of a graph on a plane with limits. It ends with the grid, though nothing else on a plane is cut.
    /// On axes everything is, once it is in its place.
    /// </summary>
    /// <param name="piece">Around the origin.</param>
    /// <param name="origin">The point of the plane that is (0, 0) to the piece.</param>
    internal IReadOnlyList<Piece> CutAtLimits(Piece piece, Point origin)
    {
        if (this is Axes || LimitsOfX is not var (left, right) || LimitsOfY is not var (bottom, top)) return [piece];
        var middle = new Point((left + right) / 2, (bottom + top) / 2) - origin;

        return new Edges(right - left, top - bottom, Similarity.MoveBy(middle)).Cut(piece);
    }

    Point ICanvas.FromScene(Point point) => FromScene(point);

    Point ICanvas.MapBackArrow(Point arrow) => MapBackArrow(arrow);

    private protected abstract Point FromScene(Point point);

    /// <summary>See <see cref="ICanvas.MapBackArrow"/>.</summary>
    private protected abstract Point MapBackArrow(Point arrow);

    /// <summary>Where everything on it is cut off. Null if it is not.</summary>
    private protected virtual Edges? FindEdges() => null;

    private Group<Arrow> MakeField(
        Func<double, double, (double X, double Y)> f, SceneColor? color, int columns, int rows, bool isEqual)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        var (x, y) = FindLimits();
        var cell = new Point((x.Max - x.Min) / columns, (y.Max - y.Min) / rows);

        var middles = Enumerable.Range(0, columns).SelectMany(column => Enumerable.Range(0, rows)
            .Select(row => new Point(x.Min + (column + 0.5) * cell.X, y.Min + (row + 0.5) * cell.Y)));
        (Point Middle, Point Arrow)[] all = Ask(() => middles
            .Select(middle => (middle, (Point)f(middle.X, middle.Y)))
            .Where(it => it.Item2.IsFinite)
            .ToArray());

        // compared on the scene, as a unit of x and one of y can differ there
        var room = LongestPerCell * Math.Min(UnitOfX * cell.X, UnitOfY * cell.Y);
        var longest = all.Select(it => LengthOf(it.Arrow)).DefaultIfEmpty().Max();
        var lineWidth = FieldPerLineWidth * Stage.Theme.LineWidth;

        return this.Group<Arrow>(all
            .Where(it => LengthOf(it.Arrow) > (isEqual ? 0 : ShortestPerLongest * longest))
            .Select(it =>
            {
                var half = room / 2 / (isEqual ? LengthOf(it.Arrow) : longest) * it.Arrow;

                return this.Arrow(it.Middle - half, it.Middle + half, color, lineWidth);
            }));

        double LengthOf(Point arrow) => double.Hypot(UnitOfX * arrow.X, UnitOfY * arrow.Y);
    }

    private ((double Min, double Max) X, (double Min, double Max) Y) FindLimits() =>
        LimitsOfX is { } x && LimitsOfY is { } y ? (x, y) : throw new InvalidOperationException(
            $"The {Description} goes on for ever, and this goes from edge to edge. Give it limits, such as x: (-5, 5), "
            + "y: (-3, 3)");

    /// <summary>What a function of the script gives, which cannot change the scene on the way.</summary>
    private T Ask<T>(Func<T> read) => Stage.Clock.At(Stage.Clock.Now, read);

    private static void CheckPoints(ReadOnlySpan<double> x, ReadOnlySpan<double> y, string nameOfY)
    {
        if (y.Length != x.Length)
            throw new ArgumentException($"There are {x.Length} values of x, but {y.Length} of {nameOfY}", nameOfY);
        for (var i = 0; i < x.Length; i++)
        {
            ValueChecks.CheckFinite(x[i], $"{nameof(x)}[{i}]");
            ValueChecks.CheckFinite(y[i], $"{nameOfY}[{i}]");
        }
    }
}
