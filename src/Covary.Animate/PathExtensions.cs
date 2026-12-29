using Covary.Animate.Shapes;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>Makes parts of circles, and lines that a moving point leaves behind.</summary>
public static class PathExtensions
{
    // enough that a circle as large as the picture has corners that nobody sees
    private const int StepsPerTurn = 256;

    private const double Rounding = 1e-6;

    extension(ICanvas canvas)
    {
        /// <summary>
        /// Part of a circle, from one angle to another in radians. It goes anticlockwise if the second is larger, and
        /// clockwise if it is smaller. At 0 it is on the right of the center.
        /// </summary>
        /// <remarks>
        /// To take something along it, with its middle at the start: <c>dot.MoveAlong(arc.At)</c>. The arc need not be
        /// on the scene for that.
        /// </remarks>
        public Curve Arc(
            Point center,
            double radius,
            double from,
            double to,
            SceneColor? color = null,
            double? lineWidth = null,
            bool dashed = false,
            bool arrow = false)
        {
            Point.CheckFinite(center, nameof(center));
            ValueChecks.CheckNotNegative(radius, nameof(radius));
            ValueChecks.CheckFinite(from, nameof(from));
            ValueChecks.CheckFinite(to, nameof(to));

            // rounding is not to add a step, so that a half turn has a corner at its highest point
            var steps = Math.Abs(to - from) / Math.Tau * StepsPerTurn;
            var samples = 1 + Math.Max(1, (int)Math.Ceiling(steps - Rounding));

            return canvas.Curve(
                angle => center + Point.Polar(radius, angle), from, to, color, lineWidth, samples, dashed, arrow);
        }

        /// <summary>
        /// The line that something leaves behind with its middle, from when the trail comes in on. With a number of
        /// seconds it is only where that was during the last of them, and if it is fading, its end can no longer be
        /// seen.
        /// </summary>
        /// <remarks>
        /// It belongs to this canvas: on a plane that moves, the whole trail goes with that. It can move, fade and be
        /// recoloured like any line. In a function that draws, making one throws.
        /// </remarks>
        public Trail Trail(
            Drawable behind,
            SceneColor? color = null,
            double? lineWidth = null,
            double seconds = double.PositiveInfinity,
            bool fading = false)
        {
            ArgumentNullException.ThrowIfNull(behind);
            behind.Followers.Add(canvas.Stage);

            return canvas.Trail(
                () => canvas.FromScene(behind.PlaceToGoBy.CenterOnScene), color, lineWidth, seconds, fading);
        }

        /// <summary>
        /// The same for a point from a function, such as the tip of an arrow: <c>scene.Trail(() => arrow.To)</c>. The
        /// rules of <see cref="Scene.Live"/> hold for the function.
        /// </summary>
        public Trail Trail(
            Func<Point> point,
            SceneColor? color = null,
            double? lineWidth = null,
            double seconds = double.PositiveInfinity,
            bool fading = false) => new(
            canvas,
            point,
            color ?? SceneColor.Ink,
            lineWidth ?? canvas.Stage.Theme.LineWidth,
            seconds,
            fading);
    }
}
