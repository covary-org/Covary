using Covary.Animate.Following;
using Covary.Animate.Timeline;

namespace Covary.Animate.Shapes;

/// <summary>A drawable with one colour.</summary>
public abstract class Shape : Drawable
{
    // null only for words of a text that have none of their own yet
    private readonly Track<SceneColor?> _color;

    private protected Shape(ICanvas canvas, Point center, SceneColor? color, IFollowedPlace? follows = null)
        : base(canvas, center, follows) =>
        _color = Properties.Add(nameof(Color), color, Mix);

    public SceneColor Color { get => _color.Now ?? ColorOfText; set => _color.Now = value; }

    internal override SceneColor ColorOfLabel => Color;

    /// <summary>What it has as long as it has no colour of its own.</summary>
    private protected virtual SceneColor ColorOfText => throw new NotSupportedException();

    /// <summary>
    /// Goes to another colour. An easing that goes past 1 has no meaning for a colour, which stays at the new one then.
    /// </summary>
    public Animation Recolor(SceneColor color) =>
        MakeChange(nameof(Recolor), timing => _color.ChangeTo(color, timing));

    /// <summary>For a copy that has just been made of words that may have no colour of their own.</summary>
    private protected void StartWithColorOf(Shape original) => _color.StartAt(original._color.Now);

    private SceneColor? Mix(SceneColor? from, SceneColor? to, double t) =>
        t == 0 ? from : SceneColor.Lerp(from ?? ColorOfText, to ?? ColorOfText, t);
}
