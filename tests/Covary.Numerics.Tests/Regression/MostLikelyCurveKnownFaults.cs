using Covary.Numerics.Regression;
using Covary.Tests;
using QuickCheck;
using static Covary.Numerics.Tests.Regression.MostLikelyCurveRules;

namespace Covary.Numerics.Tests.Regression;

public class MostLikelyCurveKnownFaults
{
    // where a few light points decide one direction, the rounding of a count of a million hides what they say. The
    // search then does not end, although there is an answer: 4 of 1.7 million, so one night cannot say if it is mended
    [Fact]
    public void Fit_WhenACountOfAMillionIsBesideAFew_FindsTheCurve() =>
        Property.ForAll(Points.Where(HasAMillion), Inputs, (points, inputs) =>
        {
            Property.Assume(!CanMoveForEver(points, isYesOrNo: false));

            PoissonRegression.Fit(
                InputsOf(points, inputs),
                [.. points.Select(point => point.Count)],
                [.. points.Select(point => point.Exposure)]);
        }).CountAtNight(usual: 2.4e-6);
}
