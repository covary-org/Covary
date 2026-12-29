using Covary.Animate.Drawing;
using Covary.Animate.Morphing;
using Covary.Animate.Shapes;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// One thing turning into another. Meanwhile neither is drawn, but what is between them, in the place of the second.
/// Both can still move, turn and change their colours, as they are looked at again for each picture.
/// </summary>
/// <remarks>
/// Groups turn into each other member by member. If one has fewer members, those of the other are dealt out over them
/// in order. Everything happens on the scene, so the two can be on different canvases.
/// </remarks>
internal sealed class Turning
{
    private readonly Stage _stage;
    private readonly Timing _timing;

    // things that come and go by themselves, on one side or both a single one
    private readonly (Drawable[] From, Drawable[] To)[] _pairs;

    // what goes where, and how many changes the script had made when that was found out
    private (int Changes, Morph[] Morphs)? _found;
    private readonly Lock _lock = new();

    /// <param name="stage">The one that both are on.</param>
    /// <param name="first">What goes.</param>
    /// <param name="second">What comes.</param>
    /// <param name="leaves">What is there of the first and does not go in its own way.</param>
    /// <param name="timing">When it happens.</param>
    public Turning(Stage stage, Drawable first, Drawable second, IReadOnlySet<Drawable> leaves, Timing timing)
    {
        _stage = stage;
        _timing = timing;
        _pairs = [.. Pair([first], [second], leaves)];
    }

    /// <summary>The animation that lets one thing turn into another. Throws if they cannot.</summary>
    public static Animation Make(string name, Drawable first, Drawable other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var stage = first.Stage;
        if (other.Stage != stage)
            throw new ArgumentException($"The {other.Description} belongs to another scene", nameof(other));
        if (other == first)
            throw new ArgumentException($"The {first.Description} cannot turn into itself", nameof(other));
        if (first.Surroundings.Carriers.Contains(other) || other.Surroundings.Carriers.Contains(first))
        {
            throw new ArgumentException(
                $"The {first.Description} cannot turn into the {other.Description}, as one is in the other or on it",
                nameof(other));
        }

        return stage.Animator.Make(name, Turn, leaving: first);

        void Turn(Timing timing)
        {
            stage.Cast.TurnInto(first, other, timing);
            stage.Animator.AfterPlay(() =>
            {
                stage.Cast.CheckCarriersStay(other.Contents.WithLabels, timing.Start);
                stage.Expectations.CheckOnceReached(timing.End, CheckIsFollowedByNobody);
            });

            void CheckIsFollowedByNobody()
            {
                if (first.Followers.Any) stage.Cast.CheckNothingFollowsWhatHasTurned(timing.End);
            }
        }
    }

    /// <summary>False at the very start, when the first is drawn as it always was.</summary>
    public bool HasBegun => Fraction != 0;

    /// <summary>What to draw now for each part of the second, in units of the scene, and on which layer.</summary>
    public IReadOnlyDictionary<Drawable, Drawn> Parts => _stage.Memory.Once(this, nameof(Parts), () =>
    {
        var fraction = Fraction;
        var drawn = new Dictionary<Drawable, Drawn>();
        foreach (var ((from, to), found) in _pairs.Zip(FindMorphs()))
        {
            var (first, second) = (Draw(from), Draw(to));

            // it goes to the layer of the second halfway. It can jump to the front by that, but not at either end
            foreach (var part in to.SelectMany(leaf => leaf.Contents.Parts))
                drawn[part] = new Drawn([], LayerOf(fraction < 0.5 && first.Length > 0 ? first[^1].Part : part));

            // a function can give something of another kind each time, and a plane more or fewer lines
            var (mine, its) = (PiecesOf(first), PiecesOf(second));
            var morph = found.Fits(mine, its) ? found : new Morph(mine, its);
            foreach (var (k, piece) in morph.At(mine, its, fraction).Where(it => it.Piece.Opacity > 0))
                drawn[second.Length > 0 ? second[k].Part : to[0].Contents.Parts.First()].Pieces.Add(piece);
        }

        return drawn;
    });

    /// <summary>The way in which the first goes: it is not drawn itself.</summary>
    public Appearance Hide(Appearance full, double _) => full with { TurnsInto = this };

    /// <summary>The way in which the second comes.</summary>
    public Appearance Show(Appearance full, double fraction) =>
        fraction == 1 ? full : full with { ComesFrom = this };

    private double Fraction => _timing.FractionAt(_stage.Clock.Now);

    /// <summary>
    /// What goes where. That is found out once, for the first as it is at the start and the second as it is at the end.
    /// If it were done for each picture, a square that turns meanwhile would jump from one corner to the next.
    /// </summary>
    private Morph[] FindMorphs()
    {
        lock (_lock)
        {
            var changes = _stage.Clock.Changes;
            if (_found is { } found && found.Changes == changes) return found.Morphs;

            Morph[] morphs =
            [
                .. _pairs.Select(pair => new Morph(
                    _stage.Clock.At(_timing.Start, () => PiecesOf(Draw(pair.From))),
                    _stage.Clock.At(_timing.End, () => PiecesOf(Draw(pair.To))))),
            ];
            _found = (changes, morphs);

            return morphs;
        }
    }

    private static (Drawable Part, Piece Piece)[] Draw(Drawable[] leaves) =>
    [
        .. leaves.SelectMany(leaf => leaf.Contents.Parts)
            .SelectMany(part => SceneDrawing.DrawInFull(part).Select(piece => (part, piece))),
    ];

    private static Piece[] PiecesOf((Drawable Part, Piece Piece)[] all) => [.. all.Select(it => it.Piece)];

    private static int LayerOf(Drawable part) => part.Surroundings.LayerOnScene;

    /// <summary>Pairs members with members, until there is only one thing left on a side.</summary>
    private static IEnumerable<(Drawable[] From, Drawable[] To)> Pair(
        Drawable[] from, Drawable[] to, IReadOnlySet<Drawable> leaves)
    {
        // some members may not have come in yet, or be gone already
        Drawable[][] mine = [.. from.Select(it => MembersOf(it, leaves.Contains))];
        Drawable[][] its = [.. to.Select(it => MembersOf(it, _ => true))];
        var count = mine.Concat(its).Select(members => members.Length).Distinct().ToArray();

        // one card into three: its picture goes to the pictures of all three, and its words to all words
        if ((from.Length == 1 || to.Length == 1) && count is [> 0 and var same])
        {
            return Enumerable.Range(0, same).SelectMany(k => Pair(
                [.. mine.Select(members => members[k])], [.. its.Select(members => members[k])], leaves));
        }

        if (from.Length == 1 && mine[0].Length > 0) from = mine[0];
        if (to.Length == 1 && its[0].Length > 0) to = its[0];
        if (from.Length > 1 && to.Length > 1)
            return Morph.Share(from, to).SelectMany(both => Pair(both.From, both.To, leaves));

        return
        [
            ([.. from.SelectMany(it => it.Contents.Leaves).Where(leaves.Contains)],
                [.. to.SelectMany(it => it.Contents.Leaves)]),
        ];

        static Drawable[] MembersOf(Drawable drawable, Func<Drawable, bool> isWanted) => drawable is Group group
            ? [.. group.Members.Where(member => member.Contents.Leaves.Any(isWanted))]
            : [];
    }

    /// <summary>What stands for a part of the second on the way.</summary>
    internal readonly record struct Drawn(List<Piece> Pieces, int Layer);
}
