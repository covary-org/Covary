using Covary.Animate.Following;
using Covary.Animate.Geometry;
using Covary.Animate.Shapes;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// Makes shapes on any canvas, in its coordinates. Nothing shows until it is added or comes in. A colour that is left
/// out is Ink.
/// </summary>
public static class CanvasExtensions
{
    // an arrow as thin as a line looks weak beside its head
    private const double ArrowPerLineWidth = 1.5;

    // for an arc. A circle as large as the picture has corners then that nobody sees
    private const int StepsPerTurn = 256;

    private const double Rounding = 1e-6;

    extension(ICanvas canvas)
    {
        /// <summary>A round spot on a point. The radius is in units of the scene.</summary>
        public Dot Dot(Point center, SceneColor? color = null, double radius = 0.09) =>
            new(canvas, center, color ?? SceneColor.Ink, radius);

        /// <summary>
        /// A straight line between two points. Without a line width it takes Theme.LineWidth, as all shapes do. Arrows
        /// take one and a half times that.
        /// </summary>
        public Segment Segment(
            Point from,
            Point to,
            SceneColor? color = null,
            double? lineWidth = null,
            bool dashed = false) =>
            new(canvas, from, to, color ?? SceneColor.Ink, lineWidth ?? canvas.Stage.Theme.LineWidth, dashed);

        /// <summary>
        /// A straight line from the edge of one thing to the edge of another, along the line between their middles. It
        /// follows them, so its ends cannot be set. The gap at each end is in units of the scene.
        /// </summary>
        public Segment Segment(
            Drawable from,
            Drawable to,
            SceneColor? color = null,
            double? lineWidth = null,
            bool dashed = false,
            double gap = 0) => new(
            canvas,
            (0, 0),
            (0, 0),
            color ?? SceneColor.Ink,
            lineWidth ?? canvas.Stage.Theme.LineWidth,
            dashed,
            new Joint(canvas, from, to, gap));

        /// <summary>An arrow from (0, 0), as a vector is usually drawn.</summary>
        public Arrow Arrow(Point to, SceneColor? color = null, double? lineWidth = null, bool dashed = false) =>
            canvas.Arrow((0, 0), to, color, lineWidth, dashed);

        /// <summary>An arrow from one point to another.</summary>
        public Arrow Arrow(
            Point from,
            Point to,
            SceneColor? color = null,
            double? lineWidth = null,
            bool dashed = false) => new(
            canvas,
            from,
            to,
            color ?? SceneColor.Ink,
            lineWidth ?? ArrowPerLineWidth * canvas.Stage.Theme.LineWidth,
            dashed);

        /// <summary>
        /// An arrow from the edge of one thing to the edge of another. It follows them, as a segment between them does.
        /// </summary>
        public Arrow Arrow(
            Drawable from,
            Drawable to,
            SceneColor? color = null,
            double? lineWidth = null,
            bool dashed = false,
            double gap = 0.05) => new(
            canvas,
            (0, 0),
            (0, 0),
            color ?? SceneColor.Ink,
            lineWidth ?? ArrowPerLineWidth * canvas.Stage.Theme.LineWidth,
            dashed,
            new Joint(canvas, from, to, gap));

        /// <summary>
        /// A circle. With no fill and no outline it is outlined in Ink, and so are the shapes below. The line width and
        /// the dashes are those of the outline, and throw if there is only a fill.
        /// </summary>
        public Circle Circle(
            Point center,
            double radius,
            SceneColor? fill = null,
            SceneColor? outline = null,
            double? lineWidth = null,
            bool dashed = false) =>
            new(canvas, center, radius, fill, outline, lineWidth, dashed);

        /// <summary>A rectangle around its middle.</summary>
        public Rectangle Rectangle(
            Point center,
            double width,
            double height,
            SceneColor? fill = null,
            SceneColor? outline = null,
            double? lineWidth = null,
            bool dashed = false) =>
            new(canvas, center, width, height, fill, outline, lineWidth, dashed);

        /// <summary>A rectangle between two opposite corners.</summary>
        public Rectangle Rectangle(
            Point corner,
            Point opposite,
            SceneColor? fill = null,
            SceneColor? outline = null,
            double? lineWidth = null,
            bool dashed = false)
        {
            var box = Box.Around(Polyline.Check([corner, opposite], atLeast: 2, "corners"));

            return canvas.Rectangle(box.Center, box.Width, box.Height, fill, outline, lineWidth, dashed);
        }

        /// <summary>
        /// A rectangle round something without its labels. It follows that, so its place and its size cannot be set. To
        /// take it to something else, let it turn into another: <c>frame.TurnInto(scene.Rectangle(other))</c>. The
        /// margin on each side is in units of the scene.
        /// </summary>
        public Rectangle Rectangle(
            Drawable around,
            double margin = 0.15,
            SceneColor? fill = null,
            SceneColor? outline = null,
            double? lineWidth = null,
            bool dashed = false)
        {
            ArgumentNullException.ThrowIfNull(around);

            return canvas.Rectangle([around], margin, fill, outline, lineWidth, dashed);
        }

        /// <summary>
        /// A rectangle round several things, which goes along with them. They stay as they are and need not be in a
        /// group. Throws if there are none.
        /// </summary>
        public Rectangle Rectangle(
            IEnumerable<Drawable> around,
            double margin = 0.15,
            SceneColor? fill = null,
            SceneColor? outline = null,
            double? lineWidth = null,
            bool dashed = false)
        {
            ArgumentNullException.ThrowIfNull(around);
            var frame = new Frame(canvas, [.. around], margin);

            return new Rectangle(canvas, (0, 0), 0, 0, fill, outline, lineWidth, dashed, frame);
        }

        /// <summary>A shape with these corners. Throws if there are fewer than three.</summary>
        public Polygon Polygon(
            IEnumerable<Point> corners,
            SceneColor? fill = null,
            SceneColor? outline = null,
            double? lineWidth = null,
            bool dashed = false) =>
            new(canvas, Polyline.Check(corners, atLeast: 3, nameof(corners)), fill, outline, lineWidth, dashed);

        /// <summary>
        /// Joins points in order, perhaps with an arrowhead at the last. Throws if there are fewer than two.
        /// </summary>
        public Curve Curve(
            IEnumerable<Point> points,
            SceneColor? color = null,
            double? lineWidth = null,
            bool dashed = false,
            bool arrow = false) => new(
            canvas,
            Polyline.Check(points, atLeast: 2, nameof(points)),
            color ?? SceneColor.Ink,
            lineWidth ?? canvas.Stage.Theme.LineWidth,
            dashed,
            arrow);

        /// <summary>
        /// The curve through f(t), for t from one number to another. It joins as many points as there are samples, at
        /// least two. Throws if f gives a point that is not finite.
        /// </summary>
        public Curve Curve(
            Func<double, Point> f,
            double from,
            double to,
            SceneColor? color = null,
            double? lineWidth = null,
            int samples = 257,
            bool dashed = false,
            bool arrow = false)
        {
            ArgumentNullException.ThrowIfNull(f);
            ValueChecks.CheckFinite(from, nameof(from));
            ValueChecks.CheckFinite(to, nameof(to));
            ArgumentOutOfRangeException.ThrowIfLessThan(samples, 2);

            var points = Enumerable.Range(0, samples).Select(i => f(double.Lerp(from, to, i / (samples - 1.0))));

            return canvas.Curve(Polyline.Check(points, atLeast: 2, nameof(f)), color, lineWidth, dashed, arrow);
        }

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
        /// The line that something leaves behind with its middle, from the moment that the trail comes in. With a
        /// number of seconds it is only where that was during the last of them, and if it is fading, its end can no
        /// longer be seen.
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

        /// <summary>
        /// Words with their middle at a point or, with an anchor, the middle of that side of them. So with Side.Left
        /// they begin at the point. A new line starts at each line break. The size is the height of a line in units of
        /// the scene, and Theme.TextSize if nobody says. Throws if a letter has no outline, such as an emoji. For a
        /// program, take <c>font: Font.Code</c>.
        /// </summary>
        public Text Text(
            Point at,
            string text,
            SceneColor? color = null,
            double? size = null,
            Side? anchor = null,
            Font font = Font.Regular)
        {
            ArgumentNullException.ThrowIfNull(text);

            return new Text(canvas, at, text, color ?? SceneColor.Ink, size, anchor, font);
        }

        /// <summary>
        /// Words that are worked out again for each picture, such as a number that counts. The rules of
        /// <see cref="Scene.Live"/> hold for the function.
        /// </summary>
        public Live Text(
            Point at,
            Func<string> text,
            SceneColor? color = null,
            double? size = null,
            Side? anchor = null,
            Font font = Font.Regular) =>
            Animate.Shapes.Live.Write(canvas, at, text, color ?? SceneColor.Ink, size, anchor, font);

        /// <summary>
        /// Several things of this canvas that move, turn, grow, come and go as one. They may be on the scene already,
        /// and stay as they are. There may be none. Throws if one is in a group already, as it never leaves that.
        /// </summary>
        public Group Group(params IEnumerable<Drawable> members) =>
            new(canvas, Animate.Shapes.Group.Check(canvas, members));

        /// <summary>A group of things of one kind, so that its Members still have everything of that kind.</summary>
        public Group<T> Group<T>(params IEnumerable<T> members) where T : Drawable =>
            new(canvas, Animate.Shapes.Group.Check(canvas, members));
    }
}
