using Covary.Animate.Geometry;

namespace Covary.Animate.Staging;

/// <summary>
/// What a thing is in and on: its groups, its canvas, and the groups of that. They take it along when they move, fade
/// or go, so this knows what it has from them.
/// </summary>
internal sealed class Surroundings(Drawable drawable, ICanvas canvas)
{
    public ICanvas Canvas => canvas;

    /// <summary>The group it is in, if any.</summary>
    public Group? Group { get; private set; }

    /// <summary>
    /// The thing itself, and then whatever takes it along, from the inside outwards: its groups, its plane, and the
    /// groups of that.
    /// </summary>
    public IEnumerable<Drawable> Carriers
    {
        get
        {
            for (var it = drawable; it is not null; it = it.Surroundings.Group ?? it.Canvas as Drawable)
                yield return it;
        }
    }

    /// <summary>The thing itself if it is in no group.</summary>
    public Drawable OutermostGroup => WithGroups.Last();

    /// <summary>Its opacity together with that of everything it is in or on.</summary>
    public double OpacityOnScene => ProductOfOpacities(Carriers);

    /// <summary>Its opacity together with that of its groups.</summary>
    public double OpacityOnCanvas => ProductOfOpacities(WithGroups);

    /// <summary>Its layer together with those of its groups.</summary>
    public int LayerOnCanvas => WithGroups.Sum(it => it.Layer);

    /// <summary>Whether it was pinned itself, or a group that it is in was.</summary>
    public bool IsPinnedOnCanvas => WithGroups.Any(it => it.Pinned);

    private IEnumerable<Drawable> WithGroups
    {
        get
        {
            for (var it = drawable; it is not null; it = it.Surroundings.Group) yield return it;
        }
    }

    /// <summary>Puts it in a group, which takes it along from now on. It has to be in none yet.</summary>
    public void Join(Group group, Carrier carrier)
    {
        Group = group;
        if (drawable.Placement is FreePlacement placement) placement.Join(carrier);
    }

    private static double ProductOfOpacities(IEnumerable<Drawable> drawables) =>
        drawables.Aggregate(1.0, (product, it) => product * it.Opacity);
}
