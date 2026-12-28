using Covary.Animate.Placing;

namespace Covary.Animate.Staging;

/// <summary>
/// What a thing is in and on: its groups, its canvas, and the groups of that. They take it along when they move, fade
/// or go, so this knows what it has from them. A label is on its owner in the same way.
/// </summary>
internal sealed class Surroundings(Drawable drawable, ICanvas canvas)
{
    private readonly List<Drawable> _labels = [];

    public ICanvas Canvas => canvas;

    /// <summary>The group it is in, or the Live that shows it, if any.</summary>
    public Drawable? Container { get; private set; }

    /// <summary>What it is a label of, if it is one.</summary>
    public Drawable? Owner { get; private set; }

    /// <summary>Its own labels, without those of its members.</summary>
    public IReadOnlyList<Drawable> Labels => _labels;

    /// <summary>
    /// The thing itself, and then whatever takes it along, from the inside outwards: its owner, its groups, its plane,
    /// and the groups of that.
    /// </summary>
    public IEnumerable<Drawable> Carriers
    {
        get
        {
            for (var it = drawable; it is not null; it = it.Surroundings.GroupOrOwner ?? it.Canvas as Drawable)
                yield return it;
        }
    }

    /// <summary>The thing itself if it is in no group. For a label it is that of its owner.</summary>
    public Drawable OutermostGroup => WithGroups.Last();

    /// <summary>
    /// The innermost group that both it and another thing are in, or null. The other may also be on a plane in it.
    /// </summary>
    public Drawable? FindGroupWith(Drawable other) =>
        WithGroups.Skip(1).FirstOrDefault(other.Surroundings.Carriers.Contains);

    /// <summary>Its opacity together with that of everything it is in or on.</summary>
    public double OpacityOnScene => ProductOfOpacities(Carriers);

    /// <summary>Its opacity together with that of its groups.</summary>
    public double OpacityOnCanvas => ProductOfOpacities(WithGroups);

    /// <summary>Its layer together with those of everything it is in or on.</summary>
    public int LayerOnScene => Carriers.Sum(it => it.Layer);

    /// <summary>Its layer together with those of its groups.</summary>
    public int LayerOnCanvas => WithGroups.Sum(it => it.Layer);

    /// <summary>Whether it was pinned itself, or a group that it is in was.</summary>
    public bool IsPinnedOnCanvas => WithGroups.Any(it => it.Pinned);

    // a label is in no group, as it goes along with its owner already
    private Drawable? GroupOrOwner => Container ?? Owner;

    private IEnumerable<Drawable> WithGroups
    {
        get
        {
            for (var it = drawable; it is not null; it = it.Surroundings.GroupOrOwner) yield return it;
        }
    }

    /// <summary>
    /// Puts it in a group or a Live, which takes it along from now on. It has to be in none yet.
    /// </summary>
    public void Join(Drawable container, Carrier carrier)
    {
        Container = container;
        if (drawable.Placement is FreePlacement placement) placement.Attachment.Join(carrier);
    }

    /// <summary>Makes something a label of this thing.</summary>
    public void Add(Drawable label)
    {
        label.Surroundings.Owner = drawable;
        _labels.Add(label);
    }

    private static double ProductOfOpacities(IEnumerable<Drawable> drawables) =>
        drawables.Aggregate(1.0, (product, it) => product * it.Opacity);
}
