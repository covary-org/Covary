namespace Covary.Animate.Following;

/// <summary>Puts words beside the thing that they belong to, from <see cref="Drawable.Label(string, Side?, SceneColor?, double?)"/>.</summary>
internal static class Labels
{
    // between a label and its owner, in units of the scene
    private const double Gap = 0.2;

    /// <summary>The colour of a label if nobody says. That of its owner would hide it on the owner itself.</summary>
    public static SceneColor ColorOn(Drawable owner, Side? side) =>
        side == Side.Inside ? SceneColor.Ink : owner.ColorOfLabel;

    /// <summary>Makes something that has just been made a label of its owner.</summary>
    public static T Add<T>(Drawable owner, Side? side, T label) where T : Drawable
    {
        if (!owner.IsFromHere) owner.Stage.Clock.RefuseWhileDrawing(nameof(Drawable.Label));

        label.Placement.Free.StartBeside(new Beside(label, owner, side, Gap, isLabel: true));
        owner.Stage.AddLabel(owner, label);

        return label;
    }
}
