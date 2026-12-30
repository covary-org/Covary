using System.Collections.Concurrent;
using Covary.Animate.Drawing;
using Covary.Animate.Functions;
using Covary.Animate.Morphing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;
using Covary.Numerics;

namespace Covary.Animate.Shapes;

/// <summary>
/// The line that a moving point leaves behind, from when the trail came in. Nothing is kept between two pictures: each
/// asks where the point was before.
/// </summary>
/// <remarks>
/// Its Center is the middle of the line as it is now, so MoveBy works at any time, and MoveTo throws while the line
/// gets longer. A copy has the same line, and goes on behind the same point.
/// </remarks>
public sealed class Trail : Shape, IScriptFunction
{
    // something that goes round twice a second still has corners of 6 degrees, which look round
    private const int PointsPerSecond = 120;

    // as many steps of the opacity as one cannot tell apart
    private const int StepsOfFading = 24;

    private readonly Func<Point> _point;
    private readonly double _seconds;
    private readonly bool _isFading;
    private readonly Track<double> _lineWidth;

    // where the point was, by the number of the step, for as long as the script changes nothing
    private readonly LastResult<int, ConcurrentDictionary<long, Point>> _known = new(_ => []);

    // when it began if it is a copy, and otherwise null
    private readonly Moment? _start;

    internal Trail(
        ICanvas canvas,
        Func<Point> point,
        SceneColor color,
        double lineWidth,
        double seconds,
        bool fading,
        Moment? start = null)
        : base(canvas, (0, 0), color)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (!double.IsPositiveInfinity(seconds)) ValueChecks.CheckPositive(seconds, nameof(seconds));
        Stage.Clock.RefuseWhileDrawing("Making a trail, which needs more than one picture,");

        (_point, _seconds, _isFading, _start) = (point, seconds, fading, start);
        _lineWidth = Properties.Add(nameof(LineWidth), lineWidth, double.Lerp, ValueChecks.CheckPositive);
        Placement.Free.HoldAt(() => Middle, () => (0, 0), () => Description, mover: "its point");
        Stage.Functions.Add(this);
    }

    /// <summary>In 1080ths of the picture's height. Throws unless it is above 0.</summary>
    public double LineWidth { get => _lineWidth.Now; set => _lineWidth.Now = value; }

    // where it is follows from the function, and that may be what a message is about
    internal override string Description => "Trail";

    string IScriptFunction.Description => "function given to Trail";

    /// <summary>The line so far with the times, from the oldest point to where it is now.</summary>
    private (Moment Time, Point Point)[] Line => Stage.Memory.Once(this, nameof(Line), FindLine);

    private Point Middle => Box.Around([.. Line.Select(it => it.Point)]).Center;

    internal override IReadOnlyList<Piece> OwnPieces()
    {
        var (line, middle) = (Line, Middle);
        var stroke = new Stroke(Color, LineWidth);
        if (!_isFading) return [new Line([.. line.Select(it => it.Point - middle)], stroke)];

        // lines on top of each other, of which each begins a little later. Lines one behind the other would show a dot
        // wherever two of them meet
        var now = Stage.Clock.Now;
        var length = double.IsPositiveInfinity(_seconds) ? now.Since(line[0].Time) : _seconds;
        var full = Color.In(Stage.Theme).Opacity * Surroundings.OpacityOnScene * Presence.Now.Opacity;

        return
        [
            .. Enumerable.Range(0, StepsOfFading).Select(k =>
            {
                var part = (double)k / StepsOfFading;
                var rest = line.SkipWhile(it => now.Since(it.Time) > (1 - part) * length);

                // what is seen through a and b is a + (1 - a) b, so this takes part of full to the next part of it
                return new Line([.. rest.Select(it => it.Point - middle)], stroke)
                {
                    Opacity = 1 / (StepsOfFading * (1 - full * part)),
                };
            }),
        ];
    }

    internal override Drawable CopyShape(Copier copier) => new Trail(
        copier.CopyOrSame(Canvas), _point, Color, LineWidth, _seconds, _isFading, StartNow);

    bool IScriptFunction.IsNeededAt(Moment time) => Followers.Any || Presence.IsThereAt(time);

    int IScriptFunction.FindFingerprint()
    {
        var fingerprint = new Fingerprint();
        fingerprint.Add(FindPoint());

        return fingerprint.Value;
    }

    private Moment StartNow => _start ?? (Presence.Now is { IsThere: true } now ? now.Arrival.Time : Stage.Clock.Now);

    private (Moment, Point)[] FindLine()
    {
        var clock = Stage.Clock;
        var (now, start) = (clock.Now, StartNow);
        if (now.Since(start) > _seconds) start = Moment.FromSeconds(now.Seconds - _seconds);

        // always at the same times, so that the corners of the line stand still from one picture to the next
        var known = _known.For(clock.Changes);
        var steps = new List<(Moment, Point)> { (start, clock.At(start, FindPoint)) };
        for (var k = (long)(start.Seconds * PointsPerSecond) + 1; k < now.Seconds * PointsPerSecond; k++)
        {
            var time = Moment.FromSeconds((double)k / PointsPerSecond);
            if (time > start && time < now)
                steps.Add((time, known.GetOrAdd(k, _ => clock.At(time, FindPoint))));
        }

        steps.Add((now, FindPoint()));

        return [.. steps];
    }

    private Point FindPoint()
    {
        var point = Stage.Clock.Ask(this, static f => f(), _point);
        if (!point.IsFinite)
        {
            throw new InvalidOperationException(
                $"The function given to Trail gives {point} at {Stage.Clock.Now}, which is no point of a flat canvas");
        }

        return point;
    }
}
