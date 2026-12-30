using Covary.Animate.Functions;
using Covary.Animate.Staging;
using Covary.Animate.Timeline;

namespace Covary.Animate.Tests.Staging;

/// <summary>Animations that change a track, as those of a drawable will.</summary>
public class AnimatorTests
{
    private readonly Clock _clock = new();
    private readonly Animator _animator;
    private readonly Track<double> _x;

    public AnimatorTests()
    {
        _animator = MakeAnimator(_clock);
        _x = new Track<double>("Dot.X", initial: 0, _clock, new ShortMemory(_clock), double.Lerp);
    }

    [Fact]
    public void Play_WhenAMoveByComesAfterAMoveTo_StartsWhereThatEnds()
    {
        _animator.Play(Animation.InTurn(MoveTo(5), MoveBy(1), MoveBy(1)));

        Assert.Equal([0, 5, 6, 7], new double[] { 0, 1, 2, 3 }.Select(ValueAt));
    }

    [Fact]
    public void Play_WhenThePartsAreWrittenInAnotherOrder_GivesTheSame()
    {
        _animator.Play(Animation.Together(MoveBy(1).After(2), MoveTo(5).Over(2), MoveTo(3).Over(0)));

        Assert.Equal([3, 4, 5, 6], new double[] { 0, 1, 2, 3 }.Select(ValueAt));
    }

    [Fact]
    public void Play_WhenAnEarlierOneStillHasToStart_LetsItGoOnFromTheNewPlace()
    {
        _animator.Play(MoveBy(1).After(3));

        _animator.Play(MoveTo(5));

        Assert.Equal([5, 5, 6], new double[] { 1, 3, 4 }.Select(ValueAt));
    }

    [Fact]
    public void Play_WhenChangesAreGivenOutOfOrder_MakesThemInTheOrderOfTime()
    {
        var made = new List<string>();
        Animation Note(string name) => _animator.Make(name, _ => made.Add(name));

        _animator.Play(Animation.Together(
            Note("last").After(2),
            Note("first"),
            Note("jump").Over(0),
            Animation.InTurn(Note("second"), Note("third"))));

        Assert.Equal(["jump", "first", "second", "third", "last"], made);
    }

    [Fact]
    public void Play_WhenTwoChangeTheSameThingAtOnce_NamesBothTimes()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => _animator.Play(Animation.Staggered(0.5, MoveTo(5), MoveBy(1))));

        Assert.Equal(
            "Dot.X already changes from 0 s to 1 s, so it cannot also change from 0.5 s to 1.5 s. "
            + "Let one wait for the other, such as in a Play of its own",
            error.Message);
    }

    [Fact]
    public void Play_WhenPlayedBefore_ThrowsAndChangesNothing()
    {
        var move = MoveBy(1);
        _animator.Play(move);
        _clock.AdvanceTo(Moment.FromSeconds(1));

        var error = Assert.Throws<InvalidOperationException>(() => _animator.Play(move));

        Assert.Contains("Dot.MoveBy is played twice", error.Message);
        Assert.Equal(1, ValueAt(10));
    }

    [Fact]
    public void Play_WhenAPartIsPlayedBeforeOrIsThereTwice_ThrowsAndChangesNothing()
    {
        var part = MoveBy(1);
        var whole = Animation.InTurn(MoveBy(1), part);
        _animator.Play(part);

        Assert.Throws<InvalidOperationException>(() => _animator.Play(whole));

        var twice = MoveBy(1);
        Assert.Throws<InvalidOperationException>(() => _animator.Play(Animation.InTurn(twice, twice)));
        Assert.Equal(1, ValueAt(10));
    }

    [Fact]
    public void Play_WhenTwoSetTheSameAtOneMoment_ThrowsUnlessOneIsAfterTheOther()
    {
        // nobody could say whether it is 1 or 2
        AssertRefused(Animation.Together(MoveTo(1).Over(0), MoveTo(2).Over(0)));
        AssertRefused(Animation.Staggered(0, MoveTo(1).Over(0), MoveTo(2).Over(0)));
        AssertRefused(Animation.Together(Animation.InTurn(MoveTo(1), MoveBy(1)).Over(0), MoveTo(2).Over(0)));
        AssertRefused(Animation.InTurn(MoveBy(1), Animation.Together(MoveTo(1).Over(0), MoveTo(2).Over(0))));

        AssertGives(2, Animation.InTurn(MoveTo(1).Over(0), MoveTo(2).Over(0)));
        AssertGives(3, Animation.InTurn(MoveTo(1), Animation.Together(MoveBy(2))).Over(0));
        AssertGives(5, Animation.Staggered(1, MoveTo(1), MoveTo(5)).Over(0));
        AssertGives(6, Animation.Together(MoveTo(1).Over(0), MoveTo(6))); // put in its place, and off it goes
        AssertGives(7, MoveTo(7).Over(0));
        AssertGives(8, MoveTo(8).Over(0)); // in a Play of its own

        void AssertRefused(Animation animation)
        {
            var error = Assert.Throws<InvalidOperationException>(() => _animator.Play(animation));
            Assert.Contains("so it cannot also change at", error.Message);
            _clock.AdvanceTo(new Moment(_clock.Reached.Microseconds + 2_000_000));
        }

        void AssertGives(double expected, Animation animation)
        {
            _animator.Play(animation);
            _clock.AdvanceTo(animation.End!.Value);
            Assert.Equal(expected, _x.Now);
        }
    }

    [Fact]
    public void Play_WhenEachIsANewOneFromTheSame_PlaysBoth()
    {
        var move = MoveBy(1);

        _animator.Play(Animation.InTurn(move.Over(1), move.Over(2)));

        Assert.Equal([1, 2], new double[] { 1, 3 }.Select(ValueAt));
    }

    [Fact]
    public void Unplayed_WhenEverythingIsPlayed_IsEmpty()
    {
        _animator.Play(Animation.InTurn(MoveTo(5).Over(2).After(1), Animation.Together(MoveBy(1))).With(Easing.Linear));

        Assert.Empty(_animator.Unplayed);
    }

    [Fact]
    public void Unplayed_WhenOneIsForgotten_HasIt()
    {
        _animator.Play(MoveTo(5));
        var forgotten = MoveBy(1);

        Assert.Equal([forgotten], _animator.Unplayed);
    }

    [Fact]
    public void Unplayed_WhenOverIsCalledAndItsResultDropped_HasTheResult()
    {
        // somebody who thinks that Over changes the animation itself
        var move = MoveTo(5);
        var slow = move.Over(3);
        _animator.Play(move);

        Assert.Equal([slow], _animator.Unplayed);
    }

    [Fact]
    public void Unplayed_WhenSeveralAreForgottenTogether_HasOnlyTheWhole()
    {
        var whole = Animation.Together(MoveTo(5), MoveBy(1));

        Assert.Equal([whole], _animator.Unplayed);
    }

    [Fact]
    public void PlayAndMake_InsideAFunctionThatDraws_Throw()
    {
        var move = MoveTo(5);

        Assert.Throws<InvalidOperationException>(() => _clock.At(Moment.FromSeconds(1), () => MoveTo(5)));
        Assert.Throws<InvalidOperationException>(() => _clock.At(Moment.FromSeconds(1), () =>
        {
            _animator.Play(move);

            return 0;
        }));
        Assert.Equal([move], _animator.Unplayed);
        Assert.Equal(0, ValueAt(1));
    }

    [Fact]
    public void Play_WhenTheAnimationIsFromAnotherScene_Throws()
    {
        var other = MakeAnimator(new Clock());

        Assert.Contains("Dot.MoveTo", Assert.Throws<InvalidOperationException>(() => other.Play(MoveTo(5))).Message);
        Assert.Throws<ArgumentException>(() => Animation.Together(MoveTo(5), other.Make("Other", _ => { })));
    }

    private static Animator MakeAnimator(Clock clock) =>
        new(clock, new FunctionCheck(clock, new ShortMemory(clock)));

    private Animation MoveTo(double value) => _animator.Make("Dot.MoveTo", timing => _x.ChangeTo(value, timing));

    private Animation MoveBy(double amount) => _animator.Make(
        "Dot.MoveBy",
        timing => _x.Change((from, fraction) => from + fraction * amount, timing));

    private double ValueAt(double seconds) => _x.At(Moment.FromSeconds(seconds));
}
