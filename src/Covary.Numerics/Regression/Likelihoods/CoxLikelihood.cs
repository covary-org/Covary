using Covary.Numerics.LinearAlgebra;
using Covary.Numerics.Statistics;
using static Covary.Numerics.SpecialFunctions.Exponentials;

namespace Covary.Numerics.Regression.Likelihoods;

/// <summary>
/// Cox's partial likelihood: at each event, how likely it was to happen to that subject, among all who were still at
/// risk. Subject i has the risk $r_i = e^{z_i}$, for the line $z_i$, and the probability is its share of the sum.
/// Events at the same time are counted by Efron's method.
/// </summary>
internal sealed class CoxLikelihood : ILikelihood
{
    // the latest subject first, so that those at risk at an event are all rows from the first to some place
    private readonly Matrix<double> _x;
    private readonly int[] _repeats;
    private readonly EventTime[] _events;

    /// <param name="x">
    /// One row for each subject, standardised so that all inputs are of a size, and no constant.
    /// </param>
    /// <param name="subjects">The time of each row, and how many subjects it stands for.</param>
    public CoxLikelihood(Matrix<double> x, (SurvivalTime Time, int Repeats)[] subjects)
    {
        // somebody censored at the time of an event was still at risk, so comes before the event in this order
        int[] order =
        [
            .. Enumerable.Range(0, subjects.Length)
                .OrderByDescending(i => subjects[i].Time.Time)
                .ThenBy(i => subjects[i].Time.IsEvent)
        ];
        _x = Matrix<double>.Create(x.Rows, x.Columns, (i, j) => x[order[i], j]);
        _repeats = [.. order.Select(i => subjects[i].Repeats)];

        var events = new List<EventTime>();
        var first = 0;
        for (var i = 0; i < order.Length;)
        {
            var time = subjects[order[i]].Time;
            var end = i + 1;
            if (time.IsEvent)
            {
                while (end < order.Length && subjects[order[end]].Time == time) end++;
                events.Add(new EventTime(first, i, end, _repeats[i..end].Sum()));
                first = end;
            }

            i = end;
        }

        _events = [.. events];
    }

    /// <summary>
    /// One time with events. The rows from FirstEvent to End have the event, and those from First to FirstEvent are the
    /// others who joined those at risk since the time before it in this order. Count is the number of events.
    /// </summary>
    private readonly record struct EventTime(int First, int FirstEvent, int End, int Count);

    public Vector<double> LinesAt(Vector<double> coefficients) => _x * coefficients;

    public double[] LogLikelihoods(Vector<double> lines)
    {
        var terms = new double[_events.Length];
        foreach (var (e, risks) in RisksAt(lines).Index())
        {
            // the log of a probability is the line of the subject, less the log of the risk of all together
            var (_, firstEvent, end, count) = _events[e];
            for (var i = firstEvent; i < end; i++) terms[e] += _repeats[i] * (lines[i] - risks.LogSum);
            foreach (var (_, atRisk) in Efron(count, risks)) terms[e] -= Math.Log(atRisk);
        }

        return terms;
    }

    /// <summary>
    /// The log of the cumulative hazard for a line of 0, at the time of each event, the latest first. It is Efron's
    /// estimate, a sum of 1 / risk over the events so far.
    /// </summary>
    public double[] LogHazards(Vector<double> lines) => LogHazards(RisksAt(lines));

    private double[] LogHazards(Risks[] risks)
    {
        // it grows from the earliest event, which is the last one here
        var logs = new double[_events.Length];
        var log = double.NegativeInfinity;
        for (var e = _events.Length - 1; e >= 0; e--)
        {
            var sum = Efron(_events[e].Count, risks[e]).Sum(one => 1 / one.AtRisk);
            log = LogOfSum(log, Math.Log(sum) - risks[e].LogSum);
            logs[e] = log;
        }

        return logs;
    }

    /// <summary>
    /// The risk of all at an event, and the shares of it that belong to those who have the event then and to the rest.
    /// </summary>
    private readonly record struct Risks(double LogSum, double Rest, double Having);

    private Risks[] RisksAt(Vector<double> lines)
    {
        // a line can be far above 700, so add the logs of the risks
        var risks = new Risks[_events.Length];
        var logSum = double.NegativeInfinity;
        for (var e = 0; e < _events.Length; e++)
        {
            var (first, firstEvent, end, _) = _events[e];
            var logRest = logSum;
            for (var i = first; i < firstEvent; i++) logRest = LogOfSum(logRest, LogRisk(i, lines));
            var logHaving = LogRisk(firstEvent, lines);
            for (var i = firstEvent + 1; i < end; i++) logHaving = LogOfSum(logHaving, LogRisk(i, lines));

            logSum = LogOfSum(logRest, logHaving);
            risks[e] = new Risks(logSum, Math.Exp(logRest - logSum), Math.Exp(logHaving - logSum));
        }

        return risks;
    }

    private double LogRisk(int i, Vector<double> lines) => Math.Log(_repeats[i]) + lines[i];

    /// <summary>
    /// Efron's method for events at the same time. In truth they came one after the other, in an order that nobody
    /// knows, so at the second of 3 an average of 2/3 of each of them was still at risk, and at the third 1/3. It gives
    /// that part for each event, and the risk of all at risk then, as a share of the risk of all at that time.
    /// </summary>
    private static IEnumerable<(double Part, double AtRisk)> Efron(int count, Risks risks)
    {
        for (var left = count; left > 0; left--)
        {
            var part = (double)left / count;
            yield return (part, risks.Rest + part * risks.Having);
        }
    }

    public IEnumerable<LeastSquares> LeastSquaresAt(Vector<double> lines)
    {
        // the second derivative of the log likelihood is minus the sum over the events of the variance of x among those
        // at risk, where each counts by its risk. A variance grows by one square for each who joins (Welford):
        //   S * variance + s * u * u^T,   where u = x - the mean before,   s = S * r / (S + r)
        // for a risk r that joins a sum S. Those at risk only become more towards earlier times, so the square of one
        // subject stands in the variance of every earlier event too, and one row root(weight) * u is enough for it
        // the first derivative is the sum over the events of x - mean, and is made of the same u
        var risks = RisksAt(lines);
        var logHazards = LogHazards(risks);
        var a = new Matrix<double>(_x.Rows + _events.Length, _x.Columns); // one more row for each event, see below
        var target = new Vector<double>(a.Rows);
        var all = new RiskSet(_x.Columns);
        for (var e = 0; e < _events.Length; e++)
        {
            var (first, firstEvent, end, count) = _events[e];
            var logEarlier = e + 1 < _events.Length ? logHazards[e + 1] : double.NegativeInfinity;

            for (var i = first; i < firstEvent; i++)
            {
                var logSquare = all.Join(_x.Row(i), LogRisk(i, lines), a.WritableRow(i));
                Finish(i, Math.Exp(logSquare + logHazards[e]), derivative: 0);
            }

            // Efron counts those who have the event in part, so they form a set of their own first
            var (ofHaving, across, between) = (0.0, 0.0, 0.0);
            foreach (var (part, atRisk) in Efron(count, risks[e]))
            {
                ofHaving += part / atRisk;
                across += risks[e].Rest * part * risks[e].Having / (atRisk * atRisk);
                between += risks[e].Rest / atRisk;
            }

            var having = new RiskSet(_x.Columns);
            var before = 0.0;
            for (var i = firstEvent; i < end; i++)
            {
                var logRisk = LogRisk(i, lines);
                var logBefore = having.LogSum;
                var logSquare = having.Join(_x.Row(i), logRisk, a.WritableRow(i));

                // the mean moves by share * u, away from those before, and this one is (1 - share) * u from it
                var share = Math.Exp(logRisk - having.LogSum);
                var derivative = _repeats[i] * Math.Exp(logBefore - having.LogSum) - before * share;
                before += _repeats[i];
                var weight = ofHaving * Math.Exp(logSquare - risks[e].LogSum) + Math.Exp(logSquare + logEarlier);
                Finish(i, weight, derivative);
            }

            // then that set joins the others, as one subject at its mean
            var logBetween = all.Join(having.Mean, having.LogSum, a.WritableRow(_x.Rows + e));
            Finish(_x.Rows + e, across + Math.Exp(logBetween + logEarlier), between);
        }

        return [new LeastSquares(a, target)];

        void Finish(int row, double weight, double derivative)
        {
            // where the weight rounds to 0, the floor avoids 0 / 0, and the row has no say
            var root = Math.Sqrt(Math.Max(weight, 1e-300));
            Entries.Multiply(a.Row(row), root, a.WritableRow(row));
            target[row] = derivative / root;
        }
    }

    /// <summary>
    /// Subjects at risk, with the log of the sum of their risks and the mean of x where each counts by its risk.
    /// </summary>
    private sealed class RiskSet(int inputs)
    {
        public double LogSum { get; private set; } = double.NegativeInfinity;

        public double[] Mean { get; } = new double[inputs];

        /// <summary>
        /// Adds a subject. It writes x less the mean before, and returns the log of what its square is multiplied by.
        /// </summary>
        public double Join(ReadOnlySpan<double> x, double logRisk, Span<double> fromMean)
        {
            if (double.IsNegativeInfinity(LogSum))
            {
                x.CopyTo(Mean);
                LogSum = logRisk;
                fromMean.Clear();
                return double.NegativeInfinity;
            }

            var logBefore = LogSum;
            LogSum = LogOfSum(logBefore, logRisk);
            var share = Math.Exp(logRisk - LogSum);
            for (var j = 0; j < Mean.Length; j++)
            {
                fromMean[j] = x[j] - Mean[j];
                Mean[j] += share * fromMean[j];
            }

            return logBefore + logRisk - LogSum;
        }
    }

    public Vector<double>? EndlessPartOf(Vector<double> move)
    {
        // repeated for ever, a move takes the probability of an event to 0 if the line of another subject at risk rises
        // above that of the one who has it, and else never lowers it. If that holds at every event and some line moves,
        // no slopes are the most likely
        return EndlessMove.PartOf(move, LinesAt, RiseAboveAnEvent);
    }

    /// <summary>
    /// The inputs of a subject at risk less those of one who has the event, if the line of the first rises above that
    /// of the second, or null if no line does.
    /// </summary>
    private Vector<double>? RiseAboveAnEvent(
        Vector<double> move, Vector<double> moves, Func<double, double, bool> isMoreThanRounding)
    {
        var highest = 0; // of all at risk
        foreach (var (first, firstEvent, end, _) in _events)
        {
            for (var i = first; i < end; i++)
            {
                if (moves[i] > moves[highest]) highest = i;
            }

            for (var i = firstEvent; i < end; i++)
            {
                if (moves[highest] <= moves[i]) continue;

                // two subjects can be almost equal, so measure the rise by what they differ in
                var difference = Vector<double>.From(_x.Row(highest)) - Vector<double>.From(_x.Row(i));
                if (isMoreThanRounding(difference.Dot(move), difference.Norm * move.Norm)) return difference;
            }
        }

        return null;
    }
}
