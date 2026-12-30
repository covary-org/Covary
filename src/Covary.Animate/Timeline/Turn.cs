namespace Covary.Animate.Timeline;

/// <summary>
/// Where a change is among those that go one after the other. Two that take no time can happen at the same moment, and
/// only this says whether the script has put one before the other.
/// </summary>
/// <param name="Of">What goes one after the other, such as the parts of one InTurn, or all that is played.</param>
/// <param name="Number">Which of those it is in.</param>
/// <param name="Outer">The same for what that is a part of, if it is.</param>
internal sealed record Turn(object Of, int Number, Turn? Outer)
{
    /// <summary>The turn of the whole Play that it is in.</summary>
    public Turn OfPlay => Outer?.OfPlay ?? this;

    /// <summary>Whether one is before the other, because somewhere they are in different parts of the same.</summary>
    public bool IsApartFrom(Turn other)
    {
        for (var mine = this; mine is not null; mine = mine.Outer)
        {
            for (var its = other; its is not null; its = its.Outer)
            {
                if (mine.Of == its.Of && mine.Number != its.Number) return true;
            }
        }

        return false;
    }
}
