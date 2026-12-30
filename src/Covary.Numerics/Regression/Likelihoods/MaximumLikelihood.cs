using Covary.Numerics.LinearAlgebra;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>The coefficients that make some data the most likely, and how sure we are of them.</summary>
internal sealed class MaximumLikelihood
{
    // the rows A of Newton's step at the answer. A^T * A is minus the second derivative of the log likelihood
    private readonly Qr<double> _qr;

    private MaximumLikelihood(Vector<double> coefficients, Qr<double> qr)
    {
        Coefficients = coefficients;
        _qr = qr;
    }

    public Vector<double> Coefficients { get; }

    /// <summary>
    /// Newton's method, where each step is a least squares (iteratively reweighted least squares). It gives null if a
    /// move can be repeated for ever and makes the data more likely each time, and says which.
    /// </summary>
    /// <param name="likelihood">How likely the data are.</param>
    /// <param name="start">The coefficients to start from.</param>
    /// <param name="penalty">
    /// Null, or a matrix P that takes $\lVert Pb \rVert^2 / 2$ from the log likelihood of the coefficients b. It has to
    /// grow along every move that could be repeated for ever, because none is looked for then.
    /// </param>
    /// <param name="endless">The move that can be repeated for ever, or null.</param>
    public static MaximumLikelihood? TryFit(
        ILikelihood likelihood, Vector<double> start, Matrix<double>? penalty, out Vector<double>? endless)
    {
        endless = null;
        var coefficients = start;

        // samples that are hard but have an answer need up to about 30 steps
        for (var step = 0; step < 100; step++)
        {
            var lines = likelihood.LinesAt(coefficients);
            var newton = PenalizedLeastSquaresAt(coefficients, lines);
            if (Qr<double>.TryFactorize(newton.Rows, out _) is not { } qr) break;

            var move = qr.SolveOnce(newton.Target);
            var moves = likelihood.LinesAt(move);

            // each step about squares the error, so after one this small it is far below 1e-5
            if (moves.AsSpan().ToArray().Max(Math.Abs) < 1e-5)
            {
                // the standard errors need the second derivative at the answer, and not that of one step before it
                var answer = coefficients + move;
                var atAnswer = PenalizedLeastSquaresAt(answer, likelihood.LinesAt(answer));
                if (Qr<double>.TryFactorize(atAnswer.Rows, out _) is not { } qrAtAnswer) break;

                return new MaximumLikelihood(answer, qrAtAnswer);
            }

            if (penalty is null)
            {
                endless = likelihood.EndlessPartOf(move);
                if (endless is not null) return null;
            }

            // the parabola is only close to the log likelihood near here, so halve a step that overshoots and makes the
            // data less likely. By 1e-12 of it that may be only rounding
            var length = 1.0;
            var before = TermsAfter(0);
            var least = before.Sum() - 1e-12 * before.Sum(Math.Abs);
            while (TermsAfter(length).Sum() < least) length /= 2;

            coefficients += length * move;

            double[] TermsAfter(double part)
            {
                var terms = likelihood.LogLikelihoods(lines + part * moves);

                return penalty is null
                    ? terms
                    : [.. terms, -(penalty * (coefficients + part * move)).SquaredNorm / 2];
            }
        }

        throw new CalculationException(
            "No answer was found. Two inputs may be almost equal, or one value or count very far from the others" +
            (penalty is null ? "" : ", or the penalty too small to hold the slopes"));

        LeastSquares PenalizedLeastSquaresAt(Vector<double> at, Vector<double> lines)
        {
            // a move m makes the penalty |P * (b + m)|^2 / 2, so its rows are P, and their target is -P * b
            var blocks = likelihood.LeastSquaresAt(lines);
            if (penalty is not null) blocks = blocks.Append(new LeastSquares(penalty, -(penalty * at)));

            return blocks.Aggregate((sofar, block) => sofar.And(block));
        }
    }

    /// <summary>The standard error of a sum of the coefficients, each times its entry in weights.</summary>
    public double StandardErrorOf(Vector<double> weights) => Math.Sqrt(_qr.Leverage(weights));
}
