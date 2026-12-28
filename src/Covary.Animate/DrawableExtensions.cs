namespace Covary.Animate;

/// <summary>What can be done with anything drawable and has to know which kind it is.</summary>
public static class DrawableExtensions
{
    /// <summary>
    /// Changes any of its properties over time: <c>arrow.Change(a => a.To = (3, 1))</c>. Play or Start calls the
    /// function once, and it reads values as they are when the change begins. They throw if it sets nothing, or if it
    /// sets something on another drawable.
    /// </summary>
    public static Animation Change<T>(this T drawable, Action<T> set) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);
        ArgumentNullException.ThrowIfNull(set);

        return drawable.Change(() => set(drawable));
    }

    /// <summary>
    /// A copy as it is now, in the same place. If this is on the scene, so is the copy. That of a group has copies of
    /// the members, and that of a plane is only the grid.
    /// </summary>
    public static T Copy<T>(this T drawable) where T : Drawable
    {
        ArgumentNullException.ThrowIfNull(drawable);

        return (T)Copier.Copy(drawable);
    }
}
