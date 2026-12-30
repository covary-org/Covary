using Covary.Animate.Shapes;

namespace Covary.Animate.Staging;

/// <summary>
/// What a thing consists of. A group has members, a <see cref="Live"/> has what its function gives now, and anything
/// can have labels, so it depends on what somebody wants to know.
/// </summary>
/// <remarks>
/// As an example, a group has a dot and a Live in it, and the Live gives an arrow. All of them have a label.
/// <code>
/// Leaves of the group      dot, Live                                        what comes and goes by itself
/// WithLabels of the group  dot, Live, labels of the dot, Live and group     what comes in at the same time
/// Shapes of the group      dot, arrow                                       what the box and the edge go round
/// Parts of the Live        arrow, label of the arrow                        what is drawn for one leaf
/// Seen of the Live         arrow                                            what somebody would say that it is
/// </code>
/// Words that have been taken out of a text are in it as if it were a group, and it is one of the leaves itself.
/// </remarks>
internal sealed class Contents(Drawable drawable)
{
    /// <summary>
    /// What comes and goes by itself. A group does not, as it is there if one of its members is, unless it has none.
    /// </summary>
    public IEnumerable<Drawable> Leaves => drawable switch
    {
        Group { Members.Count: > 0 } group => group.Members.SelectMany(member => member.Contents.Leaves),
        Text text => [text, .. text.TakenOut],
        _ => [drawable],
    };

    /// <summary>All that comes in with it. Labels are last, so that they are on top.</summary>
    public IEnumerable<Drawable> WithLabels => Leaves.Concat(Labels);

    /// <summary>Those of its members, its own, and the labels of labels.</summary>
    public IEnumerable<Drawable> Labels
    {
        get
        {
            var own = drawable.Surroundings.Labels.SelectMany(label => label.Contents.WithLabels);

            return drawable switch
            {
                Group group => group.Members.SelectMany(member => member.Contents.Labels).Concat(own),
                Text text => text.TakenOut.SelectMany(part => part.Contents.Labels).Concat(own),
                _ => own,
            };
        }
    }

    /// <summary>What has a shape in it now, without any labels.</summary>
    public IEnumerable<Drawable> Shapes => drawable switch
    {
        Group group => group.Members.SelectMany(member => member.Contents.Shapes),
        Live live => live.Given.Contents.Shapes,
        Text text => [text, .. text.TakenOut],
        _ => [drawable],
    };

    /// <summary>
    /// What to draw for a leaf now, each on its own layer. The labels of what a Live gives are not on the scene, and
    /// only come up here.
    /// </summary>
    public IEnumerable<Drawable> Parts => drawable is Live live
        ? live.Given.Contents.WithLabels.SelectMany(it => it.Contents.Parts)
        : [drawable];

    /// <summary>The thing that one sees, which is another one for a Live.</summary>
    public Drawable Seen => drawable is Live live ? live.Given.Contents.Seen : drawable;
}
