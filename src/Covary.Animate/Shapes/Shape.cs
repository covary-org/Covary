using Covary.Animate.Following;
using Covary.Animate.Timeline;

namespace Covary.Animate.Shapes;

/// <summary>A drawable with one colour.</summary>
public abstract class Shape : Drawable
{
    private readonly Track<SceneColor> _color;

    private protected Shape(ICanvas canvas, Point center, SceneColor color, IFollowedPlace? follows = null)
        : base(canvas, center, follows) =>
        _color = Properties.Add(nameof(Color), color, SceneColor.Lerp);

    public SceneColor Color { get => _color.Now; set => _color.Now = value; }

    internal override SceneColor ColorOfLabel => Color;

    /// <summary>
    /// Goes to another colour. An easing that goes past 1 has no meaning for a colour, which stays at the new one then.
    /// </summary>
    public Animation Recolor(SceneColor color) =>
        MakeChange(nameof(Recolor), timing => _color.ChangeTo(color, timing));
}
