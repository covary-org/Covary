using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Morphing;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// One thing turning into another. Meanwhile neither is drawn, but what is between them, in the place of the second.
/// Both can still move, turn and change their colours, as they are looked at again for each picture.
/// </summary>
/// <remarks>
/// <see cref="Pairing"/> says which members of two groups belong together. Everything happens on the scene, so the two
/// can be on different canvases.
/// </remarks>
internal sealed class Transformation
{
    private readonly Stage _stage;
    private readonly Timing _timing;

    private readonly (Drawable[] From, Drawable[] To)[] _pairs;

    // what goes where, by how many changes the script had made when that was found out
    private readonly LastResult<int, Morph[]> _morphs;

    /// <param name="stage">The one that all are on.</param>
    /// <param name="pairs">What turns into what: things that come and go by themselves.</param>
    /// <param name="timing">When it happens.</param>
    public Transformation(Stage stage, (Drawable[] From, Drawable[] To)[] pairs, Timing timing)
    {
        _stage = stage;
        _timing = timing;
        _pairs = pairs;
        _morphs = new LastResult<int, Morph[]>(_ => FindMorphs());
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

        if (FollowingOrder.Follows(other, first))
        {
            throw new ArgumentException(
                $"The {other.Description} follows what is to turn into it, and that is gone afterwards. Make it at a "
                + "place of its own, without NextTo",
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
    public IReadOnlyDictionary<Drawable, StandIn> Parts => _stage.Memory.Once(this, nameof(Parts), () =>
    {
        var fraction = Fraction;
        var drawn = new Dictionary<Drawable, StandIn>();
        foreach (var ((from, to), found) in _pairs.Zip(_morphs.For(_stage.Clock.Changes)))
        {
            var (first, second) = (Draw(from), Draw(to));

            // it goes to the layer of the second halfway. It can jump to the front by that, but not at either end
            foreach (var part in to.SelectMany(leaf => leaf.Contents.Parts))
                drawn[part] = new StandIn([], LayerOf(fraction < 0.5 && first.Length > 0 ? first[^1].Part : part));

            // a function can give something else each time, such as a number that counts. With new pairs for each
            // picture, a digit that happens to match would jump to where it goes
            var (mine, its) = (PiecesOf(first), PiecesOf(second));
            var morph = found.Fits(mine, its) ? found : new Morph(mine, its, onlyFades: true);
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
    private Morph[] FindMorphs() =>
    [
        .. _pairs.Select(pair => new Morph(
            _stage.Clock.At(_timing.Start, () => PiecesOf(Draw(pair.From))),
            _stage.Clock.At(_timing.End, () => PiecesOf(Draw(pair.To))))),
    ];

    private static (Drawable Part, Piece Piece)[] Draw(Drawable[] leaves) =>
    [
        .. leaves.SelectMany(leaf => leaf.Contents.Parts)
            .SelectMany(part => SceneDrawing.DrawInFull(part).Select(piece => (part, piece))),
    ];

    private static Piece[] PiecesOf((Drawable Part, Piece Piece)[] all) => [.. all.Select(it => it.Piece)];

    private static int LayerOf(Drawable part) => part.Surroundings.LayerOnScene;

    /// <summary>What stands for a part of the second on the way.</summary>
    internal readonly record struct StandIn(List<Piece> Pieces, int Layer);
}
