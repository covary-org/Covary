using Covary.Animate.Following;
using Covary.Animate.Staging;

namespace Covary.Animate;

/// <summary>What can be done with anything drawable and has to know which kind it is.</summary>
public static class DrawableExtensions
{
    /// <summary>
    /// Changes any of its properties over time: <c>arrow.Change(a => a.To = (3, 1))</c>. Play or Start calls the
    /// function once, and it reads values as they are when the change begins. They throw if it sets nothing, or if it
    /// sets something on another drawable.
    /// </summary>
    /// <remarks>
    /// If it starts later, what it has read cannot be told to change before then any more, and throws. Write what
    /// happens first before the rest.
    /// </remarks>
    public static Animation Change<T>(this T drawable, Action<T> set) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);
        ArgumentNullException.ThrowIfNull(set);

        return drawable.Change(() => set(drawable));
    }

    /// <summary>
    /// Lets a function say what some of its properties are, from now on and until Unbind:
    /// <c>dot.Bind(d => d.Center = (x, 0))</c>. It is asked again for each picture, and whatever it does not set stays
    /// free. Throws if one of those that it sets is changing, or is bound already.
    /// </summary>
    /// <remarks>
    /// The rules of <see cref="Scene.Live"/> hold for the function, but it can also set the drawable that it is given,
    /// and has to set the same properties each time. Setting or changing one of those in any other way throws until
    /// Unbind is called. The ends of a line move its Center and count as one, so set both in one function.
    /// </remarks>
    public static T Bind<T>(this T drawable, Action<T> set) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);
        ArgumentNullException.ThrowIfNull(set);

        drawable.Bind(() => set(drawable));

        return drawable;
    }

    /// <summary>
    /// Turns several things into one that is not on the scene yet, as if they were a group:
    /// <c>rows.Select(row => row.Members[0]).TurnInto(tile)</c>. They can be members of groups, whose others stay.
    /// </summary>
    /// <remarks>
    /// The rules of <see cref="Drawable.TurnInto"/> hold for each. Throws if there are none, if one comes twice or is
    /// in or on another, if one is a label, or if they are on different canvases.
    /// </remarks>
    public static Animation TurnInto(this IEnumerable<Drawable> drawables, Drawable other)
    {
        ArgumentNullException.ThrowIfNull(drawables);

        return Transformation.Make(nameof(TurnInto), Transformation.CheckTogether([.. drawables]), other);
    }

    /// <summary>
    /// Puts it beside something and keeps it there, whatever that does, until Unbind lets it go. Unlike a Label it
    /// comes and goes by itself. The gap is in units of the scene, and there is none inside. Throws if the target
    /// follows it already.
    /// </summary>
    /// <remarks>
    /// The gap is from the box around the target, which leaves out the labels of that. It keeps its shape and its size,
    /// and stands upright. Only a group that both are in makes it larger too, and the gap. It can still turn, grow and
    /// move away with MoveBy, but what goes to a fixed point, such as MoveTo, throws.
    /// A second NextTo puts it beside something else at once. To put things side by side only once, use Row.
    /// </remarks>
    public static T NextTo<T>(this T drawable, Drawable target, Side side, double gap = 0.2) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);
        ArgumentNullException.ThrowIfNull(target);

        if (!drawable.IsFromHere) drawable.Stage.Clock.RefuseWhileDrawing(nameof(NextTo));
        var placement = drawable.Placement.Free; // throws if it follows something anyway

        var place = new Beside(drawable, target, side, gap, isLabel: false);
        if (drawable.IsForOnePicture) placement.StartBeside(place);
        else placement.KeepBeside(place);

        return drawable;
    }

    /// <summary>
    /// Sets its Layer in the line that makes it: <c>scene.Rectangle(word, fill: Blue).OnLayer(-1)</c> is behind
    /// whatever is on layer 0, where all things are at first.
    /// </summary>
    public static T OnLayer<T>(this T drawable, int layer) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);

        drawable.Layer = layer;

        return drawable;
    }

    /// <summary>
    /// A copy as it is now, in the same place. If this is on the scene, so is the copy. Throws while this comes or
    /// goes.
    /// </summary>
    /// <remarks>
    /// That of a group has copies of the members, one of something with labels has copies of those, and that of a plane
    /// is only the grid. What the original has been told to do goes on without the copy, and so does a Pulse. A copy of
    /// something that is bound has the values of this moment and is not bound. A copy of one member of a group is in no
    /// group, so it has the size, the opacity and the layer that the member has with its group. A copy is seen as soon
    /// as it or the original changes: right on top of that at first, and in front of everything once it is clear of its
    /// place.
    /// </remarks>
    public static T Copy<T>(this T drawable) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);

        return (T)Copier.Copy(drawable);
    }
}
