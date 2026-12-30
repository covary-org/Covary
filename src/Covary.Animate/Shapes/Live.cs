using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Functions;
using Covary.Animate.Placing;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Shapes;

/// <summary>
/// Something that a function draws again for each picture, from <see cref="Scene.Live"/>. It can come, go, move and
/// have a label like anything else.
/// </summary>
/// <remarks>
/// Its Center is that of whatever the function gives, and is on the same canvas. What moves, turns or grows the Live
/// does so on top of what the function does. So MoveBy always works, and MoveTo throws if the function takes it
/// somewhere else meanwhile. Longer words that are held at a side do that too.
/// </remarks>
public sealed class Live : Drawable, IScriptFunction
{
    private readonly Func<Drawable> _draw;
    private readonly string _firstKind;
    private readonly string _firstPlace;

    private Live(ICanvas canvas, Func<Drawable> draw, string firstKind, string firstPlace) : base(canvas, (0, 0))
    {
        _draw = draw;
        _firstKind = firstKind;
        _firstPlace = firstPlace;
        Placement.Free.HoldAt(
            () => OwnPlaceOf(Given)?.Own.Center ?? Given.Placement.Center,
            () => OwnPlaceOf(Given)?.Arm ?? (0, 0),
            () => Description,
            mover: "its function");
        if (!IsForOnePicture) Stage.Functions.Add(this);
    }

    /// <summary>
    /// Says what the function gave when it was made. Asking it again could fail, and that is what a message may be
    /// about.
    /// </summary>
    internal override string Description => Placement.Free.Attachment.Beside is { } place
        ? $"Live {place.Description} that first gave the {_firstKind}"
        : $"Live that first gave the {_firstKind} {_firstPlace}";

    internal override SceneColor ColorOfLabel => Given.ColorOfLabel;

    internal override SceneColor? ColorInside => Given.ColorInside;

    internal override bool HasLimits => Given.HasLimits;

    internal override Point GrowsFrom => Given.GrowsFrom;

    string IScriptFunction.Description => Description;

    /// <summary>What the function gives now. For one picture that is always the same thing.</summary>
    internal Drawable Given => Stage.Memory.Once(this, nameof(Given), () => Stage.Clock.Ask(this, Draw, _draw));

    /// <summary>
    /// Asks the function once to see which canvas it draws on. So a function that cannot draw also fails here, and not
    /// somewhere in the film.
    /// </summary>
    internal static Live Make(Stage stage, Func<Drawable> draw)
    {
        ArgumentNullException.ThrowIfNull(draw);

        var first = stage.Clock.At(stage.Clock.Now, () => Check(draw(), stage, () => "function given to Live"));
        if (first.Canvas is Drawable { IsForOnePicture: true } canvas)
        {
            throw new InvalidOperationException(
                $"The function given to Live gives the {first.Description}, which is on a {canvas.Kind} that it "
                + "makes as well. Give a group with both");
        }

        return new Live(first.Canvas, draw, first.Kind, first.Placement.Description);
    }

    /// <summary>Words from a function.</summary>
    internal static Live Write(
        ICanvas canvas,
        Point at,
        Func<string> text,
        SceneColor color,
        double? size,
        Side? anchor = null,
        Font font = Font.Regular)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Make(canvas.Stage, () => new Text(
            canvas,
            at,
            text() ?? throw new InvalidOperationException("The function of a text gives null. Give \"\" for no words"),
            color,
            size,
            anchor,
            font));
    }

    /// <summary>None, as one only sees what the function gives.</summary>
    internal override IReadOnlyList<Piece> OwnPieces() => [];

    internal override Drawable CopyShape(Copier copier) => copier.CopyOrSame(Canvas) == Canvas
        ? new Live(Canvas, _draw, _firstKind, _firstPlace)
        : throw new InvalidOperationException(
            $"The {Description} draws on something that is copied too, and would go on drawing on the old one. Copy "
            + "them without it");

    bool IScriptFunction.IsNeededAt(Moment time) => Followers.Any || Presence.IsThereAt(time);

    /// <summary>That of what the function gives, and not of where the Live has gone with it.</summary>
    int IScriptFunction.FindFingerprint() => Stage.Clock.Ask(this, draw =>
    {
        var fingerprint = new Fingerprint();
        foreach (var part in DrawAlone(draw).Contents.WithLabels.SelectMany(it => it.Contents.Parts))
        {
            fingerprint.Add(part.Surroundings.OpacityOnCanvas);
            fingerprint.Add(part.Surroundings.LayerOnCanvas);
            foreach (var piece in part.PiecesOnScene()) fingerprint.Add(piece, Stage.Theme);
        }

        return fingerprint.Value;
    }, _draw);

    private Drawable Draw(Func<Drawable> draw)
    {
        var given = DrawAlone(draw);
        Stage.Memory.Forget(); // the function may have asked where it is, and from here on it goes along with this
        given.Surroundings.Join(this, new Carrier(Placement.Free, OwnPlaceOf(given)?.Own.Center ?? (0, 0)));

        return given;
    }

    /// <summary>What the function gives before the Live takes it along. Throws if it cannot be shown.</summary>
    private Drawable DrawAlone(Func<Drawable> draw)
    {
        var given = Check(draw(), Stage, () => Description);
        if (given.Canvas != Canvas)
        {
            throw new InvalidOperationException(
                $"The {Description} gives the {given.Description} at {Stage.Clock.Now}, which is on another canvas. "
                + "Make a Live for each canvas");
        }

        CheckCanGoAlong(given);

        return given;
    }

    /// <summary>Throws if the Live has been moved, but what the function gives stays where other things are.</summary>
    private void CheckCanGoAlong(Drawable given)
    {
        if (!Placement.Free.HasChanged || FollowingOrder.FindOneThatStays(given) is not { } stays) return;

        // in a group that moves, an arrow to something outside stays there with one end, as it does in any group
        if (stays == given || Placement.Free.Attachment.Beside is not null)
        {
            throw new InvalidOperationException(
                $"The {Description} cannot move, turn, grow or be put anywhere, because the {stays.Description} "
                + "follows other things. Move those");
        }
    }

    /// <summary>How a thing was put on its canvas, or null if that follows from other things.</summary>
    private static FreePlacement? OwnPlaceOf(Drawable given) =>
        given.Placement is FreePlacement { Attachment.Beside: null } placement ? placement : null;

    /// <summary>Throws unless it was made just now, and can be shown as it is.</summary>
    private static Drawable Check(Drawable? given, Stage stage, Func<string> who)
    {
        if (given is null) throw new InvalidOperationException($"The {who()} gives null, and not something to draw");

        if (!given.IsFromHere || given.Stage != stage)
        {
            throw new InvalidOperationException(
                $"The {who()} gives the {given.Description}, which it did not make. It has to make a new one each "
                + "time, on this scene. What is there already can be moved without a Live");
        }

        if (given.Surroundings.Container is { } group)
        {
            throw new InvalidOperationException(
                $"The {who()} gives the {given.Description}, which is in the {group.Description}. Give the group");
        }

        if (given.Surroundings.Owner is { } owner)
        {
            throw new InvalidOperationException(
                $"The {who()} gives a label, which would show without the {owner.Description}. Give that, and its "
                + "label comes with it");
        }

        return given;
    }
}
