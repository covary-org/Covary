using Covary.Numerics.LinearAlgebra;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>
/// How likely some data are, for lines that depend on the coefficients of a model. The log of it must bend down
/// everywhere (concave), so that climbing always leads to the top.
/// </summary>
internal interface ILikelihood
{
    /// <summary>
    /// The value of each line, such as one at each point. They are sums of the coefficients, each times an input, so
    /// this also turns a move of the coefficients into the moves of the lines.
    /// </summary>
    Vector<double> LinesAt(Vector<double> coefficients);

    /// <summary>The terms that add up to the log likelihood, such as one for each point.</summary>
    double[] LogLikelihoods(Vector<double> lines);

    /// <summary>
    /// The least squares whose answer is Newton's step from these lines. A move m of the coefficients raises the log
    /// likelihood by about $(\lVert t \rVert^2 - \lVert Am - t \rVert^2) / 2$, for the rows A and the target t. A
    /// large A can come as several blocks of rows.
    /// </summary>
    IEnumerable<LeastSquares> LeastSquaresAt(Vector<double> lines);

    /// <summary>
    /// The part of a move that makes the data more likely each time it is repeated, for ever, or null. If there is one,
    /// no coefficients are the most likely.
    /// </summary>
    Vector<double>? EndlessPartOf(Vector<double> move);
}
