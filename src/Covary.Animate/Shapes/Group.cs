using Covary.Animate.Drawing;
using Covary.Animate.Placing;
using Covary.Animate.Staging;

namespace Covary.Animate.Shapes;

/// <summary>
/// Several things of one canvas that move, turn, grow, come and go as one. It is on the scene if one of them is, and
/// each can still change and go by itself. One with nothing in it can do the same, and draws nothing.
/// </summary>
/// <remarks>
/// Its Center is the middle of the box around its members as it was made, or (0, 0) if there was nothing in it, and it
/// turns and grows about that. If a member changes at the same time as the group, both happen: it goes along, and does
/// its own on top of that. Only what takes a member to a fixed place on the canvas, such as MoveTo, throws then.
/// </remarks>
public class Group : Drawable
{
    private readonly Drawable[] _members;
    private readonly Carrier _carrier;

    internal Group(ICanvas canvas, IReadOnlyList<Drawable> members) : this(canvas, members, FindMiddle(canvas, members))
    {
    }

    /// <summary>With another middle, for a copy of a group whose members have moved since.</summary>
    private protected Group(ICanvas canvas, IReadOnlyList<Drawable> members, Point middle) : base(canvas, middle)
    {
        _members = [.. members];
        _carrier = new Carrier(Placement.Free, middle);
        foreach (var member in _members)
        {
            // what is on a plane in the group goes along with that already
            if (member.Canvas == canvas) member.Surroundings.Join(this, _carrier);
        }
    }

    public IReadOnlyList<Drawable> Members => _members.AsReadOnly();

    /// <summary>One of the members, counted from 0.</summary>
    public Drawable this[int index] => Members[index];

    internal override bool HasLimits => _members.All(member => member.HasLimits);

    /// <summary>Where the middle was when it was made.</summary>
    private protected Point Origin => _carrier.Origin;

    /// <summary>None, as one only sees the members.</summary>
    internal override IReadOnlyList<Piece> OwnPieces() => [];

    /// <summary>The members as an array. Throws if they cannot be one group on this canvas.</summary>
    internal static T[] Check<T>(ICanvas canvas, IEnumerable<T> members) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(members);
        T[] all = [.. members];
        var canvases = all.OfType<ICanvas>().Append(canvas).ToHashSet();
        var before = new HashSet<Drawable>();

        for (var i = 0; i < all.Length; i++)
        {
            var member = all[i] ?? throw new ArgumentException($"members[{i}] is null", nameof(members));
            if (!before.Add(member))
                throw new ArgumentException($"The {member.Description} is in the group twice", nameof(members));
            if (!canvases.Contains(member.Canvas))
            {
                throw new ArgumentException(
                    $"The {member.Description} is on another canvas. Make the group on the one that made its members",
                    nameof(members));
            }

            if (member.Surroundings.Container is Text text)
            {
                throw new ArgumentException(
                    $"The {member.Description} belongs to the {text.Description}, and goes where that goes. Put the "
                    + "text in the group, or a copy of these words",
                    nameof(members));
            }

            if (member.Surroundings.Container is not null)
            {
                throw new ArgumentException(
                    $"The {member.Description} is in a group already, and stays in that. Put the whole group in this "
                    + "one instead",
                    nameof(members));
            }

            if (member.Surroundings.Owner is { } owner)
            {
                throw new ArgumentException(
                    $"The {member.Description} is a label, and goes where its owner goes. Put the {owner.Description} "
                    + "in the group",
                    nameof(members));
            }

            // a member would stay in it after the picture
            if (!member.IsFromHere)
                canvas.Stage.Clock.RefuseWhileDrawing("Grouping something that was made outside of this function");
        }

        return all;
    }

    internal override Drawable CopyShape(Copier copier) =>
        new Group(copier.CopyOrSame(Canvas), [.. _members.Select(copier.CopyOrSame)], Origin);

    // a plane without limits is larger than the rest, however far off that is
    private static Point FindMiddle(ICanvas canvas, IReadOnlyList<Drawable> members)
    {
        Drawable[] own = [.. members.Where(member => member.Canvas == canvas)];
        if (own.FirstOrDefault(member => !member.HasLimits) is { } endless) return endless.Center;

        return canvas.Stage.Memory.Answer(() =>
        {
            Point[] all = [.. own.SelectMany(member => member.PiecesOnCanvas()).SelectMany(piece => piece.Extent)];

            return all.Length > 0 ? Box.Around(all).Center : (0, 0);
        });
    }
}

/// <summary>A group whose members are all of one kind, so that each still has everything of that kind.</summary>
public sealed class Group<T> : Group where T : Drawable
{
    private readonly T[] _members;

    internal Group(ICanvas canvas, T[] members) : base(canvas, members) => _members = members;

    private Group(ICanvas canvas, T[] members, Point middle) : base(canvas, members, middle) => _members = members;

    public new IReadOnlyList<T> Members => _members.AsReadOnly();

    /// <summary>One of the members, counted from 0.</summary>
    public new T this[int index] => Members[index];

    internal override Drawable CopyShape(Copier copier) =>
        new Group<T>(copier.CopyOrSame(Canvas), [.. _members.Select(copier.CopyOrSame)], Origin);
}
