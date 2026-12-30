using Covary.Numerics.LinearAlgebra;

namespace Covary.Numerics.Regression;

/// <summary>
/// How often each row was seen, for a fit to a table that was already counted. A row that was not seen may hold
/// anything, such as the mean of no values.
/// </summary>
internal static class Repeats
{
    /// <summary>Rows that were each seen once.</summary>
    public static int[] SeenOnce(int count) => Enumerable.Repeat(1, count).ToArray();

    /// <summary>How many points there are, once the repeats are checked.</summary>
    /// <param name="repeats">How often each row was seen, under the same name as in the public methods.</param>
    /// <param name="rows">How many rows the table has.</param>
    /// <param name="list">The name of the list that has a value for each row.</param>
    public static int CountPoints(ReadOnlySpan<int> repeats, int rows, string list = "y")
    {
        if (repeats.Length != rows)
            throw new ArgumentException(
                $"{list} has {rows} values, but repeats has {repeats.Length}. Give one for each row", nameof(repeats));

        var points = 0L;
        for (var i = 0; i < repeats.Length; i++)
        {
            if (repeats[i] < 0)
                throw new ArgumentException(
                    $"repeats[{i}] is {repeats[i]}, but a row cannot be seen fewer than 0 times", nameof(repeats));

            points += repeats[i];
        }

        if (points == 0 && rows > 0)
            throw new ArgumentException("repeats is 0 for every row, so there are no points", nameof(repeats));
        if (points > int.MaxValue)
            throw new ArgumentException(
                $"repeats add up to {points}, but at most {int.MaxValue} points can be counted", nameof(repeats));

        return (int)points;
    }

    /// <summary>The numbers of the rows that were seen.</summary>
    public static int[] NumbersOfSeen(ReadOnlySpan<int> repeats)
    {
        var seen = new List<int>(repeats.Length);
        for (var i = 0; i < repeats.Length; i++)
        {
            if (repeats[i] > 0) seen.Add(i);
        }

        return [.. seen];
    }

    /// <summary>
    /// The values, with another one in the rows that were not seen. A check then passes those, and names the others by
    /// the numbers that the caller knows.
    /// </summary>
    public static T[] Blank<T>(ReadOnlySpan<T> values, ReadOnlySpan<int> repeats, T blank)
    {
        var blanked = values.ToArray();
        for (var i = 0; i < Math.Min(blanked.Length, repeats.Length); i++)
        {
            if (repeats[i] == 0) blanked[i] = blank;
        }

        return blanked;
    }

    /// <summary>The same for a table, with 0 in the rows that were not seen.</summary>
    public static Matrix<double> Blank(Matrix<double> x, int[] seen)
    {
        if (seen.Length == x.Rows) return x;

        var blanked = new Matrix<double>(x.Rows, x.Columns);
        foreach (var i in seen) x.Row(i).CopyTo(blanked.WritableRow(i));

        return blanked;
    }

    /// <summary>Only the rows of a table that were seen.</summary>
    public static Matrix<double> Pick(Matrix<double> x, int[] seen) =>
        seen.Length == x.Rows ? x : Matrix<double>.Create(seen.Length, x.Columns, (i, j) => x[seen[i], j]);

    /// <summary>Only the values of the rows that were seen.</summary>
    public static T[] Pick<T>(ReadOnlySpan<T> values, int[] seen)
    {
        var picked = new T[seen.Length];
        for (var i = 0; i < seen.Length; i++) picked[i] = values[seen[i]];

        return picked;
    }

    /// <summary>The mean and the sample standard deviation of the points, which is 0 for a single one.</summary>
    public static (double Mean, double Deviation) MeanAndDeviation(Vector<double> values, int[] repeats)
    {
        // measured from the first value, equal ones are exactly 0, and timestamps keep their digits
        var above = values.AsSpan().ToArray().Select(value => value - values[0]).ToArray();
        var points = repeats.Sum();
        var mean = above.Zip(repeats, (value, times) => times * value).Sum() / points;
        var squares = above.Zip(repeats, (value, times) => times * (value - mean) * (value - mean)).Sum();

        return (values[0] + mean, points == 1 ? 0 : Math.Sqrt(squares / (points - 1)));
    }
}
