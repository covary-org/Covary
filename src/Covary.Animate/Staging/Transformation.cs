using Covary.Animate.Drawing;
using Covary.Animate.Following;
using Covary.Animate.Morphing;
using Covary.Animate.Timeline;

namespace Covary.Animate.Staging;

/// <summary>
/// Some things turning into another. Meanwhile neither those nor that are drawn, but what is between them. Both can
/// still move, turn and change their colours, as they are looked at again for each picture.
/// </summary>
/// <remarks>
/// <see cref="Pairing"/> says which members belong together. Everything happens on the scene, so the two sides can be
/// on different canvases.
/// </remarks>
/// <param name="stage">The one that all are on.</param>
/// <param name="first">What goes.</param>
/// <param name="second">What comes.</param>
/// <param name="parts">
/// What of both takes part, and comes and goes by itself. A label or a word that the second gets later on does not.
/// </param>
/// <param name="timing">When it happens.</param>
internal sealed class Transformation(
    Stage stage, IReadOnlyList<Drawable> first, Drawable second, IReadOnlySet<Drawable> parts, Timing timing)
{
    // while eight cards come out of one, they lie on top of each other nearly all of the way
    private const double WayTogether = 0.9;

    // the part of the way after which a copy that one can see through is there in full
    private const double WayToShow = 0.3;

    // what goes where, by how many changes the script had made when that was found out. It is for both as they are at
    // the start. If it were done for each picture, a square that turns meanwhile would jump from one corner to the next
    private readonly LastResult<int, Pair[]> _pairs = new(_ => stage.Clock.At(timing.Start, () => Pairing
        .Of(first, second, parts, leaf => PiecesOf(Draw([leaf])))
        .Select(it => new Pair(
            it.From, it.To, new Morph(PiecesOf(Draw(it.From)), PiecesOf(Draw(it.To)), it.AreOnShapes)))
        .ToArray()));

    /// <summary>The animation that lets some things turn into another one. Throws if they cannot.</summary>
    /// <param name="name">For messages, such as Dot.TurnInto.</param>
    /// <param name="first">At least one.</param>
    /// <param name="other">What comes.</param>
    public static Animation Make(string name, IReadOnlyList<Drawable> first, Drawable other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var stage = first[0].Stage;
        if (other.Stage != stage)
            throw new ArgumentException($"The {other.Description} belongs to another scene", nameof(other));
        foreach (var one in first) CheckCanTurn(one, other);

        return stage.Animator.Make(name, Turn, leaving: first);

        void Turn(Timing timing)
        {
            stage.Cast.TurnInto(first, other, timing);
            stage.Animator.AfterPlay(() =>
            {
                stage.Cast.CheckCarriersStay(other.Contents.WithLabels, timing.Start);
                stage.Expectations.CheckOnceReached(
                    timing.End, () => stage.Cast.CheckNothingFollows(first, timing.End));
            });
        }
    }

    /// <summary>Gives several things back if they can turn into one, and throws otherwise.</summary>
    public static Drawable[] CheckTogether(Drawable[] drawables)
    {
        if (drawables.Length == 0)
            throw new ArgumentException("There is nothing in drawables that could turn into anything");
        var before = new HashSet<Drawable>();
        for (var i = 0; i < drawables.Length; i++)
        {
            var it = drawables[i] ?? throw new ArgumentException($"drawables[{i}] is null");
            if (it.Stage != drawables[0].Stage)
                throw new ArgumentException($"The {it.Description} belongs to another scene");
            if (!before.Add(it)) throw new ArgumentException($"The {it.Description} is in drawables twice");
            if (it.Surroundings.Owner is { } owner)
            {
                throw new ArgumentException(
                    $"The {it.Description} is a label, and goes where its owner goes. Turn the {owner.Description}");
            }
        }

        foreach (var it in drawables)
        {
            if (it.Surroundings.Carriers.Skip(1).FirstOrDefault(before.Contains) is { } carrier)
            {
                throw new ArgumentException(
                    $"The {it.Description} is in the {carrier.Description} or on it, and turns with that. Leave it "
                    + "out");
            }

            if (it.Canvas != drawables[0].Canvas)
            {
                throw new ArgumentException(
                    $"The {it.Description} is on another canvas than the {drawables[0].Description}. Turn those of "
                    + "one canvas at a time");
            }
        }

        return drawables;
    }

    /// <summary>False at the very start, when the first is drawn as it always was.</summary>
    public bool HasBegun => Fraction != 0;

    /// <summary>
    /// What to draw now in place of both, in units of the scene. Things that one has on top of others stay there, by
    /// the order of the side with fewer pieces for as long as those are on top of each other. If both have as many, it
    /// is that of the first until halfway.
    /// </summary>
    public IReadOnlyList<Layered> PiecesNow => stage.Memory.Once(this, nameof(PiecesNow), () =>
    {
        var all = new List<Between>();
        var (count, countOfNext) = (0, 0);
        foreach (var (from, to, found) in _pairs.For(stage.Clock.Changes))
        {
            // a function can give something else each time, such as a number that counts. With new pairs for each
            // picture, a digit that happens to match would jump to where it goes
            var (some, others) = (Draw(from), Draw(to));
            var (mine, its) = (some.Select(ComingOff).ToArray(), PiecesOf(others));
            var morph = found.Fits(mine, its) ? found : new Morph(mine, its, onlyFades: true);
            PieceOnTheWay[] pieces = [.. morph.At(mine, its, Fraction).Where(it => it.Piece.Opacity > 0)];
            (count, countOfNext) = (count + mine.Length, countOfNext + its.Length);

            // a copy stays among what was on top of the original until it is clear of that
            var clear = some.Select(it => it.Arrival.Origin).Distinct()
                .Where(origin => origin?.IsClearOfPlace(pieces.Select(it => it.Piece)) ?? false).ToHashSet();
            all.AddRange(pieces.Select(it => new Between(
                it.From is { } i ? some[i].PlaceIf(clear) : null,
                it.To is { } k ? others[k].PlaceIf(clear) : null,
                it.Piece)));
        }

        var timeOfNext = count.CompareTo(countOfNext) switch { < 0 => WayTogether, 0 => 0.5, _ => 1 - WayTogether };

        return Arrange(Fraction < timeOfNext ? all : [.. all.Select(it => new Between(it.Other, it.Place, it.Piece))]);
    });

    /// <summary>The way in which the first goes: it is not drawn itself.</summary>
    public Appearance Hide(Appearance full, double _) => full with { TurnsInto = this };

    /// <summary>The way in which the second comes.</summary>
    public Appearance Show(Appearance full, double fraction) =>
        fraction == 1 ? full : full with { ComesFrom = this };

    private double Fraction => timing.FractionAt(stage.Clock.Now);

    private static void CheckCanTurn(Drawable first, Drawable other)
    {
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
    }

    /// <summary>
    /// Puts pieces in the order of their places. One without a place goes right below what is above it on the other
    /// side: a card that comes in behind a word is behind it from the start.
    /// </summary>
    private static Layered[] Arrange(IReadOnlyList<Between> all)
    {
        var inOrder = all.Where(it => it.Place is not null).OrderBy(it => it.Place).ToList();
        foreach (var alone in all.Where(it => it.Place is null).OrderByDescending(it => it.Other))
        {
            var above = inOrder.FindIndex(it => it.Other is { } other && other.CompareTo(alone.Other) > 0);
            var next = above >= 0 ? inOrder[above] : inOrder.LastOrDefault();
            inOrder.Insert(above >= 0 ? above : inOrder.Count, alone with { Place = next.Place ?? alone.Other });
        }

        return [.. inOrder.Select(it => new Layered(it.Place!.Layer, it.Place.Rank, it.Place.IsInFront, [it.Piece]))];
    }

    private static Drawn[] Draw(Drawable[] leaves) =>
    [
        .. leaves
            .SelectMany(leaf => leaf.Contents.Parts.Select(part => (Part: part, leaf.Presence.Now.Arrival)))
            .SelectMany(it => SceneDrawing.DrawInFull(it.Part).Select(piece => (it.Part, it.Arrival, Piece: piece)))
            .Select((it, k) => new Drawn(
                it.Piece,
                it.Part.Surroundings.LayerOnScene,
                it.Piece.IsInFront ? SceneDrawing.FindTopOn(it.Part, it.Arrival) : it.Arrival,
                k)),
    ];

    private static Piece[] PiecesOf(Drawn[] all) => [.. all.Select(it => it.Piece)];

    /// <summary>
    /// A piece of the first. What one can see through fades in if it is a copy that nobody has seen yet, or it would be
    /// there twice at once.
    /// </summary>
    private Piece ComingOff(Drawn drawn)
    {
        if (drawn.Arrival.Origin is not { } origin || !stage.Clock.At(timing.Start, () => origin.IsUnseen))
            return drawn.Piece;

        return drawn.Piece.WithOpacities(opacity =>
            opacity * drawn.Piece.Opacity < 1 ? opacity * Math.Clamp(Fraction / WayToShow, 0, 1) : opacity);
    }

    /// <summary>What turns into what: things that come and go by themselves.</summary>
    private sealed record Pair(Drawable[] From, Drawable[] To, Morph Morph);

    /// <summary>A piece of either side, with what its place from the back to the front goes by.</summary>
    private readonly record struct Drawn(Piece Piece, int Layer, Arrival Arrival, int Number)
    {
        /// <summary>Its place if the copies of some things are clear of those.</summary>
        public Place PlaceIf(IReadOnlySet<Origin?> clear) => new(
            Layer,
            Arrival.Origin?.PlaceOf(Arrival.Rank, clear.Contains(Arrival.Origin)) ?? Arrival.Rank,
            Piece.IsInFront,
            Number);
    }

    /// <summary>A piece on the way, with its place on the side whose order holds now, and on the other.</summary>
    private readonly record struct Between(Place? Place, Place? Other, Piece Piece);

    /// <summary>A place from the back to the front.</summary>
    private sealed record Place(int Layer, Rank Rank, bool IsInFront, int Number) : IComparable<Place>
    {
        public int CompareTo(Place? other) => other is null
            ? 1
            : Comparer<(int, Rank, bool, int)>.Default.Compare(
                (Layer, Rank, IsInFront, Number), (other.Layer, other.Rank, other.IsInFront, other.Number));
    }
}
