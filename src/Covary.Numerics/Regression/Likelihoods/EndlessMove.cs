using Covary.Numerics.LinearAlgebra;
using static Covary.Numerics.LinearAlgebra.NumberSize;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>
/// Looks for a move of the coefficients that makes the data more likely each time it is repeated, for ever. If there is
/// one, no coefficients are the most likely.
/// </summary>
internal static class EndlessMove
{
    /// <summary>
    /// Gives the row of a place where a move goes the wrong way, or null if there is none. The dot product of the two
    /// is how far it goes there, and has to be more than rounding.
    /// </summary>
    /// <param name="move">The move.</param>
    /// <param name="lines">How far it takes each line.</param>
    /// <param name="isMoreThanRounding">Says so for a distance, and the row's length times the move's.</param>
    public delegate Vector<double>? WrongRow(
        Vector<double> move, Vector<double> lines, Func<double, double, bool> isMoreThanRounding);

    /// <summary>What is left of a move once all that goes the wrong way is taken out, or null if nothing is.</summary>
    /// <param name="move">Newton's move, for inputs that are all of about one size.</param>
    /// <param name="linesAt">How far a move takes each line.</param>
    /// <param name="wrongRowOf">Finds where a move goes the wrong way.</param>
    public static Vector<double>? PartOf(
        Vector<double> move,
        Func<Vector<double>, Vector<double>> linesAt,
        WrongRow wrongRowOf)
    {
        // Newton's move is close to an endless one, if there is one, but also takes other rows a little the wrong way.
        // So find a row that goes wrong, take out the part of the move along it, which leaves that row alone, and look
        // again. Only the inputs decide what is left, and no rounding of large counts
        // for a no at 0, and a yes and a no at 1, the rows are (1, 0), (1, 1) and (1, 1), and the move (-2, 4) changes
        // the lines by -2, 2 and 2. The last goes wrong, so take out 1 times its row. The rest, (-3, 3), changes them
        // by -3, 0 and 0, for ever
        var takenOut = new List<Vector<double>>(); // orthonormal, so there is at most one for each coefficient
        var left = move;

        // Newton's move is only right to about 1e-12 of its size. And a line is a logarithm, and an endless move takes
        // one about 1 further each time, so what moves none by 1e-5, where the search would call the answer found, ends
        var nothing = Math.Max(1e-12 * LargestMagnitude(linesAt(move)), 1e-5);

        while (takenOut.Count < move.Length)
        {
            var lines = linesAt(left);
            var largest = LargestMagnitude(lines);
            if (largest <= nothing) return null;
            if (wrongRowOf(left, lines, IsMoreThanRounding) is not { } wrong) return left;

            // what is left is at right angles to all that was taken out, so a row that it moves along is not made of
            // that alone, and gives a direction of its own
            var direction = TakeOut(wrong);
            takenOut.Add(direction / direction.Norm);
            left = TakeOut(left);

            // where two inputs are almost equal, the products of a sum are far larger than the sum
            bool IsMoreThanRounding(double distance, double lengths) =>
                distance > 1e-12 * largest && distance > 1e-14 * lengths;
        }

        return null;

        // twice, because what the first time leaves can be small beside its rounding. The directions would then not be
        // orthonormal, and the rounds might not end
        Vector<double> TakeOut(Vector<double> from) => takenOut.Concat(takenOut)
            .Aggregate(from, (rest, direction) => rest - rest.Dot(direction) * direction);
    }
}
