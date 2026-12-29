using Covary.Animate.Placing;
using Covary.Animate.Shapes;

namespace Covary.Animate;

/// <summary>
/// Puts things in rows, columns and tables. Each is put in its place at once and only once, and gives them as a group.
/// After that all of them can move freely, and the others do not make room.
/// </summary>
public static class LayoutExtensions
{
    extension(ICanvas canvas)
    {
        /// <summary>
        /// Puts things side by side, from left to right, with the middle of them all at a point. The gap between two is
        /// in units of the scene. They are level at their middles or, if you say so, at their upper or lower edges.
        /// </summary>
        /// <remarks>
        /// It goes by the box around each, which leaves out labels. Throws for something that follows others or is kept
        /// beside something, and if a member is in a group already.
        /// </remarks>
        public Group<T> Row<T>(Point center, IEnumerable<T> members, double gap = 0.2, Side? align = null)
            where T : Drawable
        {
            var all = PlaceRow(canvas, center, members, gap, align);

            return new Group<T>(canvas, all);
        }

        /// <summary>The same for things of different kinds.</summary>
        public Group Row(Point center, IEnumerable<Drawable> members, double gap = 0.2, Side? align = null) =>
            new(canvas, PlaceRow(canvas, center, members, gap, align));

        /// <summary>
        /// Puts things one under the other, from the top, with the middle of them all at a point. They are level at
        /// their middles or, if you say so, at their left or right edges. The rest is as for a Row.
        /// </summary>
        public Group<T> Column<T>(Point center, IEnumerable<T> members, double gap = 0.2, Side? align = null)
            where T : Drawable
        {
            var all = PlaceColumn(canvas, center, members, gap, align);

            return new Group<T>(canvas, all);
        }

        /// <summary>The same for things of different kinds.</summary>
        public Group Column(Point center, IEnumerable<Drawable> members, double gap = 0.2, Side? align = null) =>
            new(canvas, PlaceColumn(canvas, center, members, gap, align));

        /// <summary>
        /// Puts things in rows whose columns line up, with the middle of them all at a point. Each column is as wide as
        /// the widest thing in it, and each row as high as the highest. <c>table[1][2]</c> is the third thing in the
        /// second row.
        /// </summary>
        /// <param name="center">The middle of the whole table.</param>
        /// <param name="rows">From the top. All have to be of one length, so put an empty text where nothing goes.
        /// </param>
        /// <param name="columnGap">The room between two columns, in units of the scene.</param>
        /// <param name="rowGap">The room between two rows, in units of the scene.</param>
        /// <param name="align">For each column Left, Right, or null for the middle, such as
        /// <c>[Side.Left, Side.Right]</c> for names and numbers. Without it all are in the middle.</param>
        public Group<Group<T>> Table<T>(
            Point center,
            IEnumerable<IEnumerable<T>> rows,
            double columnGap = 0.5,
            double rowGap = 0.2,
            IReadOnlyList<Side?>? align = null)
            where T : Drawable
        {
            var all = PlaceTable(canvas, center, rows, columnGap, rowGap, align);

            return new Group<Group<T>>(canvas, [.. all.Select(row => new Group<T>(canvas, row))]);
        }

        /// <summary>The same for things of different kinds.</summary>
        public Group<Group> Table(
            Point center,
            IEnumerable<IEnumerable<Drawable>> rows,
            double columnGap = 0.5,
            double rowGap = 0.2,
            IReadOnlyList<Side?>? align = null)
        {
            var all = PlaceTable(canvas, center, rows, columnGap, rowGap, align);

            return new Group<Group>(canvas, [.. all.Select(row => new Group(canvas, row))]);
        }
    }

    private static T[] PlaceRow<T>(ICanvas canvas, Point center, IEnumerable<T> members, double gap, Side? align)
        where T : Drawable
    {
        CheckSide(align, Side.Above, Side.Below, "things in a row");
        var all = Group.Check(canvas, members);
        new Grid(canvas, [all], gap, rowGap: 0).PlaceAround(center, _ => null, align);

        return all;
    }

    private static T[] PlaceColumn<T>(ICanvas canvas, Point center, IEnumerable<T> members, double gap, Side? align)
        where T : Drawable
    {
        CheckSide(align, Side.Left, Side.Right, "things in a column");
        var all = Group.Check(canvas, members);
        new Grid(canvas, [.. all.Select(member => new[] { member })], columnGap: 0, gap)
            .PlaceAround(center, _ => align, sideOfRow: null);

        return all;
    }

    private static T[][] PlaceTable<T>(
        ICanvas canvas,
        Point center,
        IEnumerable<IEnumerable<T>> rows,
        double columnGap,
        double rowGap,
        IReadOnlyList<Side?>? align)
        where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(rows);
        T[][] all = [.. rows.Select(row => Group.Check(canvas, row))];
        _ = Group.Check(canvas, all.SelectMany(row => row)); // the same thing could be in two rows

        var other = Array.FindIndex(all, row => row.Length != all[0].Length);
        if (other > 0)
        {
            throw new ArgumentException(
                $"rows[{other}] has {all[other].Length} things in it, and rows[0] has {all[0].Length}. Put an empty "
                + "text where nothing goes",
                nameof(rows));
        }

        if (align is not null && all.Length > 0 && align.Count != all[0].Length)
        {
            throw new ArgumentException(
                $"align is for {align.Count} columns, but there are {all[0].Length}. Say null for a column in the "
                + "middle",
                nameof(align));
        }

        foreach (var side in align ?? []) CheckSide(side, Side.Left, Side.Right, "a column");
        new Grid(canvas, all, columnGap, rowGap).PlaceAround(center, k => align?[k], sideOfRow: null);

        return all;
    }

    private static void CheckSide(Side? align, Side one, Side other, string what)
    {
        if (align is { } side && side != one && side != other)
        {
            throw new ArgumentException(
                $"align is {side}, but {what} can only be level at {one} or {other}. Without it they are in the middle",
                nameof(align));
        }
    }
}
