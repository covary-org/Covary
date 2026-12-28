using Covary.Animate.Geometry;
using Covary.Numerics;

namespace Covary.Animate;

/// <summary>
/// Makes shapes on any canvas, in its coordinates. Nothing shows until it is added or comes in. A colour that is left
/// out is Ink.
/// </summary>
public static class Shapes
{
    // an arrow as thin as a line looks weak beside its head
    private const double ArrowPerLineWidth = 1.5;

    extension(ICanvas canvas)
    {
        /// <summary>A round spot on a point.</summary>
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

        /// <summary>An arrow from (0, 0), as a vector is usually drawn.</summary>
        public Arrow Arrow(Point to, SceneColor? color = null, double? lineWidth = null) =>
            canvas.Arrow((0, 0), to, color, lineWidth);

        /// <summary>An arrow from one point to another.</summary>
        public Arrow Arrow(Point from, Point to, SceneColor? color = null, double? lineWidth = null) => new(
            canvas,
            from,
            to,
            color ?? SceneColor.Ink,
            lineWidth ?? ArrowPerLineWidth * canvas.Stage.Theme.LineWidth);

        /// <summary>A circle. With no fill and no outline it is outlined in Ink, and so are the shapes below.</summary>
        public Circle Circle(Point center, double radius, SceneColor? fill = null, SceneColor? outline = null) =>
            new(canvas, center, radius, fill, outline);

        /// <summary>A rectangle around its middle.</summary>
        public Rectangle Rectangle(
            Point center,
            double width,
            double height,
            SceneColor? fill = null,
            SceneColor? outline = null) =>
            new(canvas, center, width, height, fill, outline);

        /// <summary>A rectangle between two opposite corners.</summary>
        public Rectangle Rectangle(
            Point corner,
            Point opposite,
            SceneColor? fill = null,
            SceneColor? outline = null)
        {
            var box = Box.Around(Polyline.Check([corner, opposite], atLeast: 2, "corners"));

            return new Rectangle(canvas, box.Center, box.Width, box.Height, fill, outline);
        }

        /// <summary>A shape with these corners. Throws if there are fewer than three.</summary>
        public Polygon Polygon(IEnumerable<Point> corners, SceneColor? fill = null, SceneColor? outline = null) =>
            new(canvas, Polyline.Check(corners, atLeast: 3, nameof(corners)), fill, outline);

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
    }
}
