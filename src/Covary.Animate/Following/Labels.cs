namespace Covary.Animate.Following;

/// <summary>Puts words beside the thing that they belong to, for both forms of Label.</summary>
internal static class Labels
{
    // between a label and its owner, in units of the scene
    private const double Gap = 0.2;

    /// <summary>
    /// The colour of a label if nobody says. Beside its owner it is that of the owner, which would hide it inside.
    /// There it is Ink or, if that stands out less from the fill, Background.
    /// </summary>
    public static SceneColor ColorOn(Drawable owner, Side? side)
    {
        if (side != Side.Inside) return owner.ColorOfLabel;
        if (owner.ColorInside is not { } fill) return SceneColor.Ink;

        var theme = owner.Stage.Theme;

        return SceneColor.Ink.ContrastWith(fill, theme) >= SceneColor.Background.ContrastWith(fill, theme)
            ? SceneColor.Ink
            : SceneColor.Background;
    }

    /// <summary>Makes something that has just been made a label of its owner.</summary>
    public static T Add<T>(Drawable owner, Side? side, T label) where T : Drawable
    {
        if (!owner.IsFromHere) owner.Stage.Clock.RefuseWhileDrawing(nameof(Drawable.Label));

        label.Placement.Free.StartBeside(new Beside(label, owner, side, Gap, isLabel: true));
        owner.Stage.Cast.AddLabel(owner, label);

        return label;
    }
}
