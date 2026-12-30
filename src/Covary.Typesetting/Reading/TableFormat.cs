namespace Covary.Typesetting.Reading;

/// <summary>How an environment such as matrix or aligned sets its rows and columns. Lengths are in em.</summary>
/// <param name="Name">What is written in \begin{...}.</param>
/// <param name="Alignments">l, c or r for each column.</param>
/// <param name="Level">The style of the cells: 0 for a display, 1 for text and 2 for a script.</param>
internal sealed record TableFormat(string Name, string Alignments, int Level)
{
    // LaTeX puts an invisible strut in each row, which is as tall as a line of text: 12 points, of which 8.4 are above
    // the baseline. A point is 0.1 em here, as in a document with letters of 10 points
    private const double StrutHeight = 0.84;
    private const double StrutDepth = 0.36;

    /// <summary>
    /// Whether the alignments begin again after the last, so that there can be any number of columns.
    /// </summary>
    public bool Repeats { get; init; } = true;

    /// <summary>The space between two columns.</summary>
    public double ColumnGap { get; init; } = 1;

    /// <summary>The space at the left and at the right of the table.</summary>
    public double Margin { get; init; }

    public double LeastHeight { get; init; } = StrutHeight;
    public double LeastDepth { get; init; } = StrutDepth;

    /// <summary>
    /// The distance between two baselines, unless that leaves less than LineSkipLimit between the rows. Then there is
    /// LineSkip between them. These are the three numbers that TeX has for every page of text.
    /// </summary>
    public double BaselineSkip { get; init; }

    public double LineSkipLimit { get; init; }
    public double LineSkip { get; init; }

    /// <summary>The columns that have a line on their left. One past the last column is a line on the right.</summary>
    public IReadOnlyList<int> RulesBefore { get; init; } = [];

    /// <summary>Whether the columns are the two sides of equations, which meet at the sign between them.</summary>
    public bool HasEquations { get; init; }

    public static TableFormat Matrix(string name) => new(name, "c", Level: 1);

    // cases has lines that are 1.2 times as tall
    public static TableFormat Cases { get; } = new("cases", "ll", Level: 1)
    {
        Repeats = false,
        LeastHeight = 1.2 * StrutHeight,
        LeastDepth = 1.2 * StrutDepth,
    };

    public static TableFormat Array(string alignments, IReadOnlyList<int> rulesBefore) =>
        new("array", alignments, Level: 1) { Repeats = false, Margin = 0.5, RulesBefore = rulesBefore };

    // lines of equations are 3 points further apart than lines of text
    public static TableFormat Aligned(string name) =>
        new(name, "rl", Level: 0)
        {
            Repeats = name != "split", // which has one equation in each row
            BaselineSkip = 1.5,
            LineSkipLimit = 0.3,
            LineSkip = 0.4,
            HasEquations = true,
        };

    public static TableFormat Gathered { get; } = new("gathered", "c", Level: 0)
    {
        Repeats = false,
        BaselineSkip = 1.5,
        LineSkipLimit = 0.3,
        LineSkip = 0.4,
    };

    public static TableFormat SmallMatrix { get; } = new("smallmatrix", "c", Level: 2)
    {
        ColumnGap = 5 / 18.0,
        Margin = 3 / 18.0,
        LeastHeight = 0,
        LeastDepth = 0,
        BaselineSkip = 0.6,
        LineSkipLimit = 0.15,
        LineSkip = 0.15,
    };

    /// <summary>The lines under a sum, which are as far apart as the two parts of a fraction without a bar.</summary>
    public static TableFormat Substack { get; } = new("substack", "c", Level: 2)
    {
        Repeats = false,
        LeastHeight = 0,
        LeastDepth = 0,
        BaselineSkip = 0.7 * (0.444 + 0.345),
        LineSkipLimit = 0.7 * 0.12,
        LineSkip = 0.7 * 0.12,
    };

    /// <summary>The space between a column and the next. The two sides of an equation have none.</summary>
    public double GapAfter(int column) => HasEquations && column % 2 == 0 ? 0 : ColumnGap;

    public char AlignmentOf(int column) => Alignments[column % Alignments.Length];
}
