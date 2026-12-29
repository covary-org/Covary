using Covary.Plots.Layout.Axes;

namespace Covary.Animate.Graphs;

/// <summary>
/// The two ends of an axis, and which numbers are marked between them. On the way to others it has the marks of both,
/// so that none comes or goes at once.
/// </summary>
internal sealed class Limits
{
    // seen from further off, numbers are closer to each other than they should be. Below the first part of their usual
    // distance they are not shown, and from the second on they are there in full
    private const double Crowded = 0.3;
    private const double Roomy = 0.7;

    // of the width. On the way to others, a mark that is no further outside than this has not quite gone yet
    private const double RoomOutside = 0.03;

    private readonly (Limits From, Limits To, double Fraction)? _way;

    /// <summary>Throws unless both are finite, and the second is clearly above the first.</summary>
    public Limits((double Min, double Max) ends, string name)
    {
        Check(ends, name);
        (Min, Max) = ends;
    }

    private Limits(double min, double max, (Limits From, Limits To, double Fraction) way) =>
        (Min, Max, _way) = (min, max, way);

    public double Min { get; }

    public double Max { get; }

    public double Width => Max - Min;

    public double Middle => (Min + Max) / 2;

    public static void Check((double Min, double Max) ends, string name)
    {
        var (min, max) = ends;
        if (!AxisRange.CanHold(min) || !AxisRange.CanHold(max))
            throw new ArgumentException($"{name} goes from {min} to {max}, but both must be {AxisRange.Allowed}", name);
        if (new AxisRange(min, max).IsConstant)
            throw new ArgumentException($"{name} goes from {min} to {max}, but has to go upwards", name);
    }

    /// <summary>
    /// Part of the way to others. The width changes by the same factor in each second, so coming a thousand times
    /// closer looks as steady as coming twice as close, and one point stays where it is.
    /// </summary>
    public static Limits Lerp(Limits from, Limits to, double t)
    {
        if (t == 0) return from;
        if (t == 1) return to;

        // with widths w and v the width is w (v / w)^t, and the left end has gone as large a part of its way as that
        var width = from.Width * Math.Pow(to.Width / from.Width, t);
        var isSameWidth = Math.Abs(to.Width / from.Width - 1) < 1e-6;
        var part = isSameWidth ? t : (width - from.Width) / (to.Width - from.Width);
        var min = double.Lerp(from.Min, to.Min, part);

        return new Limits(min, min + width, (from, to, Math.Clamp(t, 0, 1)));
    }

    /// <summary>How far along the axis a value is: 0 at its start and 1 at its end.</summary>
    public double FractionOf(double value) => (value - Min) / Width;

    /// <summary>The value on the axis that is closest to one.</summary>
    public double Nearest(double value) => Math.Clamp(value, Min, Max);

    /// <summary>
    /// How much one sees of what is only there for some limits, from 0 to 1. On the way between those that have it and
    /// those that do not, it fades.
    /// </summary>
    public double PartOf(Func<Limits, bool> isThere) => _way is var (from, to, fraction)
        ? double.Lerp(from.PartOf(isThere), to.PartOf(isThere), fraction)
        : isThere(this) ? 1 : 0;

    /// <summary>The marks between the ends, and how much one sees of each, from 0 to 1.</summary>
    /// <param name="every">
    /// Gives the step between those marks that are shown, from the marks of some limits. With 2, every other one is.
    /// </param>
    public IEnumerable<(Tick Tick, double Opacity)> FindMarks(Func<Limits, Tick[], int> every)
    {
        if (_way is not var (from, to, fraction)) return Choose(this).Select(tick => (tick, 1.0));

        var (before, after) = (Choose(from), Choose(to));

        string[] old = [.. before.Select(tick => tick.Label)];
        string[] next = [.. after.Select(tick => tick.Label)];

        // what both have stays, the other old ones go, and the other new ones come. One at an end is outside nearly all
        // of the way
        return before
            .Select(tick => (Tick: tick, Opacity: next.Contains(tick.Label) ? 1 : (1 - fraction) * RoomFor(from)))
            .Concat(after
                .Where(tick => !old.Contains(tick.Label))
                .Select(tick => (Tick: tick, Opacity: fraction * RoomFor(to))))
            .Select(it => (it.Tick, Opacity: it.Opacity * PartInside(FractionOf(it.Tick.Value))))
            .Where(it => it.Opacity > 0);

        double RoomFor(Limits home) =>
            Math.Clamp((home.Width / Width - Crowded) / (Roomy - Crowded), 0, 1);

        static double PartInside(double fraction) =>
            Math.Clamp(1 - Math.Max(-fraction, fraction - 1) / RoomOutside, 0, 1);

        Tick[] Choose(Limits home)
        {
            var all = TickGenerator.Between(new AxisRange(home.Min, home.Max));
            var step = every(home, all);

            // counted from 0, so that this one is there whichever others are not
            if (all.Length < 2 || step == 1) return all;
            var distance = all[1].Value - all[0].Value;

            return [.. all.Where(tick => (long)Math.Round(tick.Value / distance) % step == 0)];
        }
    }
}
