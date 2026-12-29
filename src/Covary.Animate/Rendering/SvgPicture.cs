using System.Globalization;
using Covary.Animate.Drawing;
using Covary.Animate.Geometry;
using Covary.Plots.Rendering;

namespace Covary.Animate.Rendering;

/// <summary>Writes the pieces of a picture as SVG, in the order they are given.</summary>
internal sealed class SvgPicture
{
    // for a line of width 1, so that a thick one is seen to be dashed as well
    private const double DashLength = 3.5;
    private const double DashGap = 2.5;

    private readonly SvgWriter _svg;
    private readonly Picture _picture;

    private SvgPicture(SvgWriter svg, Picture picture)
    {
        _svg = svg;
        _picture = picture;
    }

    public static string Write(Picture picture) => SvgWriter.Write(svg => new SvgPicture(svg, picture).Write());

    private void Write()
    {
        var (width, height) = (Number(_picture.Width), Number(_picture.Height));

        _svg.StartDocument(_picture.Width, _picture.Height);
        _svg.WriteElement(
            "rect", ("width", width), ("height", height), ("fill", _picture.Theme.Background.ToString()));
        foreach (var piece in _picture.Pieces) Write(piece);
        _svg.EndElement();
    }

    private void Write(Piece piece)
    {
        switch (piece)
        {
            case Line { HeadSize: > 0 } line: WriteArrow(line); break;
            case Line line: WriteLine(line); break;
            case Area area: WriteArea(area); break;
            case Disc disc: WriteDisc(disc); break;
            case Silhouette silhouette: WriteSilhouette(silhouette); break;
            default: throw new NotSupportedException($"There is no SVG for a {piece.GetType().Name}");
        }
    }

    private void WriteLine(Line line)
    {
        var (color, opacity) = line.Stroke.Color.In(_picture.Theme);

        // a round end would fill the gap between two dashes
        _svg.WriteElement(
            "path",
            [
                ("d", Path(ToPixels(line.Points))),
                ("fill", "none"),
                ("stroke", color.ToString()),
                ("stroke-width", Number(ToPixels(line.Stroke.Width))),
                ("stroke-linejoin", "round"),
                line.Stroke.Gaps > 0 ? Dashes(line.Stroke) : ("stroke-linecap", "round"),
                .. Opacity("opacity", opacity * line.Opacity),
            ]);
    }

    private void WriteArrow(Line line)
    {
        var width = ToPixels(line.Stroke.Width);
        var arrow = Arrowhead.On(ToPixels(line.Points), width, line.HeadSize);
        var (color, opacity) = line.Stroke.Color.In(_picture.Theme);

        // as a group, so that the line does not shine through its head when both fade. The ends of the line are square,
        // because a round one would stick out into the head
        _svg.StartElement("g", [.. Opacity("opacity", opacity * line.Opacity)]);
        _svg.WriteElement(
            "path",
            [
                ("d", Path(arrow.Shaft)),
                ("fill", "none"),
                ("stroke", color.ToString()),
                ("stroke-width", Number(width)),
                ("stroke-linejoin", "round"),
                .. line.Stroke.Gaps > 0 ? [Dashes(line.Stroke)] : Array.Empty<(string, string)>(),
            ]);
        _svg.WriteElement("path", ("d", Path(arrow.Head) + "Z"), ("fill", color.ToString()));
        _svg.EndElement();
    }

    private void WriteArea(Area area)
    {
        _svg.WriteElement(
            "path",
            [
                ("d", Path(ToPixels(area.Corners)) + "Z"),
                .. Paint("fill", area.Fill),
                .. Paint("stroke", area.Outline?.Color),
                ("stroke-width", Number(ToPixels(area.Outline?.Width ?? 0))),
                ("stroke-linejoin", "round"),
                .. area.Outline is { Gaps: > 0 } outline ? [Dashes(outline)] : Array.Empty<(string, string)>(),
                .. Opacity("opacity", area.Opacity),
            ]);
    }

    private void WriteDisc(Disc disc)
    {
        var center = ToPixels(disc.Center);
        var (color, opacity) = disc.Color.In(_picture.Theme);

        _svg.WriteElement(
            "circle",
            [
                ("cx", Number(center.X)),
                ("cy", Number(center.Y)),
                ("r", Number(disc.Radius * _picture.PixelsPerUnit)),
                ("fill", color.ToString()),
                .. Opacity("opacity", opacity * disc.Opacity),
            ]);
    }

    private void WriteSilhouette(Silhouette silhouette)
    {
        var (color, opacity) = silhouette.Color.In(_picture.Theme);
        var lines = silhouette.Parts
            .Select(part => part.Map(point => ToPixels(silhouette.Place.Map(point))))
            .SelectMany(part => part.Lines);

        // a hole stays empty because its line goes the other way round, which is the rule in SVG if nobody says
        _svg.WriteElement(
            "path",
            [
                ("d", string.Concat(lines.Select(Path))),
                ("fill", color.ToString()),
                .. Opacity("opacity", opacity * silhouette.Opacity),

                // one sees words, but to a screen reader they would be a path like any other
                .. silhouette.Words is { } words ? [("role", "img"), ("aria-label", words)]
                    : Array.Empty<(string, string)>(),
            ]);
    }

    /// <summary>The fill or the stroke of an area, where each has an opacity of its own.</summary>
    private (string, string)[] Paint(string name, SceneColor? paint)
    {
        if (paint is null) return [(name, "none")];
        var (color, opacity) = paint.Value.In(_picture.Theme);

        return [(name, color.ToString()), .. Opacity($"{name}-opacity", opacity)];
    }

    // left out where it is 1, which is nearly always. With two digits, one could see the steps of a slow fade
    private static (string, string)[] Opacity(string name, double opacity) =>
        opacity == 1 ? [] : [(name, opacity.ToString("0.####", CultureInfo.InvariantCulture))];

    private (string, string) Dashes(Stroke stroke)
    {
        var width = ToPixels(stroke.Width);

        return ("stroke-dasharray", $"{Number(DashLength * width)} {Number(stroke.Gaps * DashGap * width)}");
    }

    private static string Path(IReadOnlyList<Point> pixels) =>
        "M" + string.Join("L", pixels.Select(Pair));

    /// <summary>A closed line of curves, whose points are in pixels.</summary>
    private static string Path(IReadOnlyList<Bezier> closedLine) =>
        $"M{Pair(closedLine[0].From)}{string.Concat(closedLine.Select(Step))}Z";

    private static string Step(Bezier curve) => curve.IsStraight
        ? $"L{Pair(curve.To)}"
        : $"C{Pair(curve.Control1)} {Pair(curve.Control2)} {Pair(curve.To)}";

    private static string Pair(Point point) => $"{Number(point.X)} {Number(point.Y)}";

    private Point[] ToPixels(IReadOnlyList<Point> points) => [.. points.Select(ToPixels)];

    // the scene has (0, 0) in the middle and y going up, and SVG has it at the top left and y going down
    private Point ToPixels(Point point) => new(
        _picture.Width / 2.0 + _picture.PixelsPerUnit * point.X,
        _picture.Height / 2.0 - _picture.PixelsPerUnit * point.Y);

    private double ToPixels(double lineWidth) => lineWidth * _picture.Height / 1080;

    private static string Number(double value) => SvgWriter.Number(value);
}
