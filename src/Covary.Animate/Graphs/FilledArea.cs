using Covary.Animate.Drawing;
using Covary.Animate.Functions;
using Covary.Animate.Shapes;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Graphs;

/// <summary>
/// The area between two functions, or between one and 0. Like a <see cref="Graph"/> it is worked out again for each
/// picture, and its Center stays where it was made. Draw fills it from left to right.
/// </summary>
public sealed class FilledArea : FilledShape
{
    // each is 4 pixels wide in a 1080p film, as on a graph, so that the two meet
    private const int Steps = 480;

    private readonly FlatCoordinates _canvas;
    private readonly Domain _domain;
    private readonly Point _origin;
    private readonly Track<Func<double, double>> _lower;
    private readonly Track<Func<double, double>> _upper;

    private FilledArea(
        FlatCoordinates canvas,
        Func<double, double> lower,
        Func<double, double> upper,
        Domain domain,
        Point origin,
        SceneColor? fill,
        SceneColor? outline)
        : base(canvas, origin, fill, outline)
    {
        _canvas = canvas;
        _domain = domain;
        _origin = origin;
        _lower = Add(lower, "ChangeTo, lower");
        _upper = Add(upper, "ChangeTo, upper");

        Track<Func<double, double>> Add(Func<double, double> f, string name)
        {
            var function = new HeightFunction(f, this, canvas, nameof(FlatCoordinates.FillBetween), domain);
            var track = Properties.Add<Func<double, double>>(name, function.At, Graph.Mix);
            function.StartAt(Stage.Clock.Now);

            return track;
        }
    }

    /// <summary>Goes to the area between a function and 0. Above each x, both edges go straight to the new ones.
    /// </summary>
    public Animation ChangeTo(Func<double, double> f) => ChangeTo(_ => 0, f);

    /// <summary>Goes to the area between two other functions.</summary>
    public Animation ChangeTo(Func<double, double> lower, Func<double, double> upper)
    {
        ArgumentNullException.ThrowIfNull(lower);
        ArgumentNullException.ThrowIfNull(upper);
        var (low, high) = (Next(lower), Next(upper));

        return MakeChange(nameof(ChangeTo), timing =>
        {
            _lower.ChangeTo(low.At, timing);
            _upper.ChangeTo(high.At, timing);
            Stage.Animator.AfterPlay(() =>
            {
                low.StartAt(timing.Start);
                high.StartAt(timing.Start);
            });
        });

        HeightFunction Next(Func<double, double> f) => new(f, this, _canvas, nameof(ChangeTo), _domain);
    }

    /// <summary>The area, with the middle of what one sees of it as its center.</summary>
    internal static FilledArea Make(
        FlatCoordinates canvas,
        Func<double, double> lower,
        Func<double, double> upper,
        Domain domain,
        SceneColor fill)
    {
        var clock = canvas.Stage.Clock;
        var corners = clock.At(clock.Now, () =>
        {
            // here it is the argument that is wrong, and later on it is a function that has changed
            try
            {
                return Between(lower, upper, domain.Ends);
            }
            catch (InvalidOperationException error)
            {
                throw new ArgumentException(error.Message, nameof(upper), error);
            }
        });

        return new FilledArea(canvas, lower, upper, domain, canvas.MiddleOf([corners]), fill, outline: null);
    }

    internal override IReadOnlyList<Piece> OwnPieces() => PiecesUpTo(1);

    /// <summary>From left to right, with the outline around what is there.</summary>
    internal override IEnumerable<Piece> PiecesDrawn(double zoom, double fraction) =>
        fraction > 0 ? FindPieces(_ => PiecesUpTo(fraction)) : [];

    private protected override IReadOnlyList<Point> OwnCorners() => CornersUpTo(1);

    private protected override FilledShape CopyOutline(Copier copier)
    {
        var canvas = copier.CopyOrSame(_canvas);

        return new FilledArea(canvas, _lower.Now, _upper.Now, _domain.On(canvas), _origin, Fill, Outline);
    }

    private IReadOnlyList<Piece> PiecesUpTo(double fraction) =>
        [.. PiecesAround(CornersUpTo(fraction)).SelectMany(piece => _canvas.CutAtLimits(piece, _origin))];

    /// <summary>The points around the first part of it, from the left.</summary>
    private Point[] CornersUpTo(double fraction) => Stage.Memory.Once(this, $"The first {fraction}", () =>
    {
        var (from, to) = _domain.FindVisible(Placement.Free, _origin);
        var corners = Between(_lower.Now, _upper.Now, (from, double.Lerp(from, to, fraction)));

        return (Point[])[.. corners.Select(point => point - _origin)];
    });

    /// <summary>Along the upper function to the right, and back along the lower one. Throws if a height is missing.
    /// </summary>
    private static List<Point> Between(
        Func<double, double> lower, Func<double, double> upper, (double From, double To) ends)
    {
        var corners = new List<Point>(2 * Steps + 2);
        for (var i = 0; i <= Steps; i++) corners.Add(PointAt(upper, i));
        for (var i = Steps; i >= 0; i--) corners.Add(PointAt(lower, i));

        return corners;

        Point PointAt(Func<double, double> f, int i)
        {
            var x = double.Lerp(ends.From, ends.To, (double)i / Steps);
            var y = f(x);

            return double.IsFinite(y) ? (x, y) : throw new InvalidOperationException(
                $"An area needs a height everywhere, but a function gives {y} at x = {x}. Give it ends that leave this "
                + "out, with from: and to:");
        }
    }
}
