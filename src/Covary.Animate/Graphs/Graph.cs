using Covary.Animate.Drawing;
using Covary.Animate.Functions;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Graphs;

/// <summary>
/// The graph of a function on <see cref="Axes"/> or a <see cref="Plane"/>. It is worked out again for each picture, so
/// it stays sharp when the axes or the camera come closer, and follows the Numbers that the function goes by.
/// </summary>
/// <remarks>
/// Its Center is the middle of what one saw as it was made. It stays there when the function changes, so a graph can
/// move and change at the same time.
/// </remarks>
public sealed class Graph : Shape
{
    // on axes across the whole picture, each is 4 pixels wide in a 1080p film
    private const int Steps = 480;

    // closer than this, the straight pieces grow longer than that
    private const double ClosestZoom = 8;

    private readonly FlatCoordinates _canvas;
    private readonly Domain _domain;
    private readonly Point _origin;
    private readonly bool _isDashed;
    private readonly Track<Func<double, double>> _heights;
    private readonly Track<double> _lineWidth;

    private Graph(
        FlatCoordinates canvas,
        Func<double, double> f,
        Domain domain,
        Point origin,
        SceneColor color,
        double lineWidth,
        bool dashed)
        : base(canvas, origin, color)
    {
        _canvas = canvas;
        _domain = domain;
        _origin = origin;
        _isDashed = dashed;

        var function = new HeightFunction(f, this, canvas, nameof(FlatCoordinates.Function), domain);
        _heights = Properties.Add<Func<double, double>>(nameof(ChangeTo), function.At, Mix);
        _lineWidth = Properties.Add(nameof(LineWidth), lineWidth, double.Lerp, ValueChecks.CheckPositive);
        function.StartAt(Stage.Clock.Now);
    }

    /// <summary>In 1080ths of the picture's height. Throws unless it is above 0.</summary>
    public double LineWidth { get => _lineWidth.Now; set => _lineWidth.Now = value; }

    /// <summary>
    /// The point (x, f(x)) now, in the coordinates of the axes: <c>dot.Bind(d => d.Center = graph.At(x))</c>. It goes
    /// along with a graph that has moved or is changing. Throws where the function has no finite height.
    /// </summary>
    public Point At(double x)
    {
        ValueChecks.CheckFinite(x, nameof(x));
        var y = _heights.Now(x);
        if (!double.IsFinite(y))
        {
            throw new InvalidOperationException(
                $"The {Description} has a height of {y} at x = {x} and {Stage.Clock.Now}, so there is no point");
        }

        return PlaceToGoBy.OnCanvas.Map((x, y) - _origin).ReadOn(_canvas);
    }

    /// <summary>
    /// Goes to the graph of another function: above each x, the height goes straight to the new one. Meanwhile there is
    /// a gap wherever either has one.
    /// </summary>
    public Animation ChangeTo(Func<double, double> f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var next = new HeightFunction(f, this, _canvas, nameof(ChangeTo), _domain);

        return MakeChange(nameof(ChangeTo), timing =>
        {
            _heights.ChangeTo(next.At, timing);
            Stage.Animator.AfterPlay(() => next.StartAt(timing.Start));
        });
    }

    /// <summary>
    /// The graph, with the middle of what one sees of it as its center. It asks the function once, so one that cannot
    /// be drawn also fails here.
    /// </summary>
    internal static Graph Make(
        FlatCoordinates canvas, Func<double, double> f, Domain domain, SceneColor color, double lineWidth, bool dashed)
    {
        var clock = canvas.Stage.Clock;
        var lines = clock.At(clock.Now, () => FunctionLine.Through(f, domain.Ends, canvas.LimitsOfY, Steps));

        return new Graph(canvas, f, domain, canvas.MiddleOf(lines), color, lineWidth, dashed);
    }

    internal override IReadOnlyList<Piece> OwnPieces() => PiecesUpClose(zoom: 1);

    internal override IReadOnlyList<Piece> PiecesUpClose(double zoom)
    {
        var steps = Steps * (int)Math.Ceiling(Math.Clamp(zoom, 1, ClosestZoom));
        var stroke = new Stroke(Color, LineWidth, _isDashed ? 1 : 0);

        // a label, an arrow to it and the picture all need the same points
        return
        [
            .. Stage.Memory.Once(this, $"{steps} steps", () => FunctionLine.Through(
                    _heights.Now, _domain.FindVisible(Placement.Free, _origin), _canvas.LimitsOfY, steps))
                .SelectMany(line => _canvas.CutAtLimits(
                    new Line([.. line.Select(point => point - _origin)], stroke), _origin)),
        ];
    }

    /// <summary>From left to right, also over a gap.</summary>
    internal override IEnumerable<Piece> PiecesDrawn(double zoom, double fraction) =>
        Pen.FirstPartInTurn([.. PiecesOnPicture(zoom)], fraction);

    internal override Drawable CopyShape(Copier copier)
    {
        var canvas = copier.CopyOrSame(_canvas);

        return new Graph(canvas, _heights.Now, _domain.On(canvas), _origin, Color, LineWidth, _isDashed);
    }

    /// <summary>Part of the way from one function to another.</summary>
    internal static Func<double, double> Mix(
        Func<double, double> from, Func<double, double> to, double fraction) => fraction switch
        {
            0 => from,
            1 => to,
            _ => x => double.Lerp(from(x), to(x), fraction),
        };
}
