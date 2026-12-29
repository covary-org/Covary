using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Graphs;

/// <summary>
/// Two numbered axes, on which a unit of x and one of y can differ in length. What is made on them is measured in their
/// coordinates, moves, fades and leaves with them, and is cut off at their edges.
/// </summary>
/// <remarks>
/// A dot is whole as long as its middle is inside. Words are never cut, so they can stand beside the edges. A label
/// goes when what it belongs to is no longer seen.
/// </remarks>
public sealed class Axes : FlatCoordinates
{
    private readonly Track<Limits> _x;
    private readonly Track<Limits> _y;
    private readonly Track<double> _width;
    private readonly Track<double> _height;
    private readonly string? _xLabel;
    private readonly string? _yLabel;
    private readonly bool _isNumbered;
    private readonly string[]? _xNames;

    internal Axes(
        ICanvas canvas,
        (double Min, double Max) x,
        (double Min, double Max) y,
        Point center,
        double width,
        double height,
        string? xLabel,
        string? yLabel,
        bool numbered,
        IReadOnlyList<string>? xNames)
        : this(canvas, new Limits(x, nameof(x)), new Limits(y, nameof(y)), center, width, height)
    {
        _xLabel = CheckLetters(xLabel, nameof(xLabel));
        _yLabel = CheckLetters(yLabel, nameof(yLabel));
        _isNumbered = numbered;
        _xNames = xNames?.Select((name, i) => CheckLetters(name, $"{nameof(xNames)}[{i}]")
            ?? throw new ArgumentException($"{nameof(xNames)}[{i}] is null", nameof(xNames))).ToArray();
    }

    private Axes(ICanvas canvas, Limits x, Limits y, Point center, double width, double height) : base(canvas, center)
    {
        _x = Properties.Add(nameof(X), x, Limits.Lerp);
        _y = Properties.Add(nameof(Y), y, Limits.Lerp);
        _width = Properties.Add(nameof(Width), width, double.Lerp, ValueChecks.CheckPositive);
        _height = Properties.Add(nameof(Height), height, double.Lerp, ValueChecks.CheckPositive);
    }

    /// <summary>
    /// From the left edge to the right, in units of the scene and before Scale. Throws unless it is above 0.
    /// </summary>
    public double Width { get => _width.Now; set => _width.Now = value; }

    /// <summary>From the lower edge to the upper, in the same way.</summary>
    public double Height { get => _height.Now; set => _height.Now = value; }

    /// <summary>
    /// The values of x at the left and the right edge. Throws unless the first is below the second. Bind can let them
    /// go along with something: <c>axes.Bind(a => a.X = (t - 5, t))</c>.
    /// </summary>
    public (double Min, double Max) X
    {
        get => (_x.Now.Min, _x.Now.Max);
        set => _x.Now = new Limits(value, nameof(X));
    }

    /// <summary>The values of y at the lower and the upper edge, with the rules of X.</summary>
    public (double Min, double Max) Y
    {
        get => (_y.Now.Min, _y.Now.Max);
        set => _y.Now = new Limits(value, nameof(Y));
    }

    internal override (double Min, double Max)? LimitsOfX => X;

    internal override (double Min, double Max)? LimitsOfY => Y;

    internal override double UnitOfX => Width / _x.Now.Width;

    internal override double UnitOfY => Height / _y.Now.Width;

    // a word on them is as large as one on the scene
    private protected override double Unit => 1;

    private protected override Mapping ToOwn
    {
        get
        {
            var (middle, x, y) = (Middle, UnitOfX, UnitOfY);

            return new Mapping(point => (x * (point.X - middle.X), y * (point.Y - middle.Y)), scale: 1);
        }
    }

    private Point Middle => (_x.Now.Middle, _y.Now.Middle);

    /// <summary>
    /// Goes to other limits, with everything on the axes. Graphs are worked out again, so they stay sharp, and lines,
    /// dots and words keep their size. Throws unless each minimum is below its maximum.
    /// </summary>
    public Animation ZoomTo((double Min, double Max) x, (double Min, double Max) y)
    {
        var (nextX, nextY) = (new Limits(x, nameof(x)), new Limits(y, nameof(y)));

        return MakeChange(nameof(ZoomTo), timing =>
        {
            _x.ChangeTo(nextX, timing);
            _y.ChangeTo(nextY, timing);
        });
    }

    internal override IReadOnlyList<Piece> OwnPieces()
    {
        // each axis goes through the 0 of the other. If that is not there, it lies at the edge
        var (width, height) = (Width, Height);
        // names stand below the middle of a bar, and an axis there would go right through it
        var (crossingX, crossingY) = (_xNames is null ? _x.Now.Nearest(0) : _x.Now.Min, _y.Now.Nearest(0));
        var level = (_y.Now.FractionOf(crossingY) - 0.5) * height;
        var x = new Ruler(
            _x.Now, width, level, IsVertical: false, PartCrossed: _y.Now.PartOf(IsZeroAboveMin), Stage.Theme);
        var y = new Ruler(
            _y.Now,
            height,
            (_x.Now.FractionOf(crossingX) - 0.5) * width,
            IsVertical: true,
            PartCrossed: _xNames is null ? _x.Now.PartOf(IsZeroAboveMin) : 0,
            Stage.Theme);

        List<Piece> pieces = [x.Line, y.Line];
        if (_isNumbered)
        {
            if (_xNames is null) pieces.AddRange([.. x.Marks(), .. x.Numbers(crossingX)]);
            pieces.AddRange([.. y.Marks(), .. y.Numbers(crossingY)]);
        }

        if (_xNames is not null) pieces.AddRange(x.Names(_xNames, level: -height / 2));
        if (_xLabel is not null) pieces.AddRange(x.Label(_xLabel));
        if (_yLabel is not null) pieces.AddRange(y.Label(_yLabel));

        return pieces;

        static bool IsZeroAboveMin(Limits limits) => limits.Nearest(0) > limits.Min;
    }

    internal override Drawable CopyShape(Copier copier) =>
        new Axes(Canvas, X, Y, (0, 0), Width, Height, _xLabel, _yLabel, _isNumbered, _xNames);

    // everything on them asks for this in each picture
    private protected override Edges FindEdges() => Stage.Memory.Once(
        this, nameof(FindEdges), () => new Edges(Width, Height, toScene: Placement.OnScene.ToSimilarity()));

    private protected override Point FromScene(Point point)
    {
        var own = Placement.Free.FromScene(point);

        return Middle + (own.X / UnitOfX, own.Y / UnitOfY);
    }

    private protected override Point MapBackArrow(Point arrow) => (arrow.X / UnitOfX, arrow.Y / UnitOfY);

    private static string? CheckLetters(string? words, string name)
    {
        var letters = Lettering.Letters.Of(Font.Regular);
        foreach (var line in Lettering.Typesetting.Clean(words ?? "").Split('\n')) letters.Check(line, name);

        return words;
    }
}
