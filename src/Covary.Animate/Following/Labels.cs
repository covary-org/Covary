using Covary.Animate.Lettering;

namespace Covary.Animate.Following;

/// <summary>Puts words beside the thing that they belong to, for both forms of Label.</summary>
internal static class Labels
{
    // between a label and its owner, in units of the scene
    private const double Gap = 0.2;

    // a capital letter is 0.6 of a line
    private const double FreePerLine = 0.4;

    // the least contrast for large words in the rules for web pages, WCAG 2. Faint has 1.9 at night and 1.3 on paper
    private const double LeastContrast = 3;

    /// <summary>
    /// The colour of a label if nobody says. Beside its owner it is that of the owner, but in full, as thin letters
    /// that one can see through are hard to read, and Ink if it can hardly be read even so. Inside it is Ink or, if
    /// that stands out less from the fill, Background.
    /// </summary>
    public static SceneColor ColorOn(Drawable owner, Side? side, string words, double? size)
    {
        var theme = owner.Stage.Theme;
        if (side != Side.Inside)
        {
            var color = owner.ColorOfLabel.WithOpacity(1);

            return SceneColor.Background.ContrastWith(color, theme) < LeastContrast ? SceneColor.Ink : color;
        }

        if (owner.ColorInside is not { } fill) return SceneColor.Ink;

        // around a spot that is smaller than the words, one would not see any that have the colour of the background
        var isReadable = Fits(owner, words, size ?? theme.TextSize)
            && SceneColor.Background.ContrastWith(fill, theme) > SceneColor.Ink.ContrastWith(fill, theme);

        return isReadable ? SceneColor.Background : SceneColor.Ink;
    }

    /// <summary>Makes something that has just been made a label of its owner.</summary>
    public static T Add<T>(Drawable owner, Side? side, T label) where T : Drawable
    {
        if (!owner.IsFromHere) owner.Stage.Clock.RefuseWhileDrawing(nameof(Drawable.Label));

        label.Placement.Free.StartBeside(new Beside(label, owner, side, Gap, isLabel: true));
        owner.Stage.Cast.AddLabel(owner, label);

        return label;
    }

    private static bool Fits(Drawable owner, string words, double size)
    {
        var (room, box) = (owner.Bounds, Wording.Of(words, anchor: null).Box);
        var scale = size * owner.Placement.Scale * owner.Canvas.OnScene.Scale / owner.Canvas.Unit;

        // a line has room above and below its letters, and that may stick out
        return scale * box.Width <= room.Width && scale * (box.Height - FreePerLine) <= room.Height;
    }
}
