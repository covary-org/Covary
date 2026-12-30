namespace Covary.Animate.Tests;

internal static class SceneExtensions
{
    /// <summary>What there is to draw now, with the members of groups one by one.</summary>
    public static IReadOnlyList<Drawable> Everyone(this Scene scene) => ((ICanvas)scene).Stage.Cast.Everyone;
}
