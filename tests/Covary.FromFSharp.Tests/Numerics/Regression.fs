module Covary.FromFSharp.Tests.Regression

open System
open Xunit
open Covary.Numerics.Calculus
open Covary.Numerics.Distributions
open Covary.Numerics.LinearAlgebra
open Covary.Numerics.Regression
open Covary.Numerics.Statistics

// close to y = 1 + 2x, and off by 0.1 in turn
let x = [| 0.0; 1.0; 2.0; 3.0; 4.0; 5.0; 6.0; 7.0 |]
let y = [| 1.1; 2.9; 5.1; 6.9; 9.1; 10.9; 13.1; 14.9 |]
let errors = Array.create 8 0.1

// the same input as a table with one column, and a point in it
let table = Matrix<float>.Create(8, 1, fun i _ -> x[i])
let point = [| 3.0 |]

/// For answers that a line close to 1 + 2x gives at 3.
let nearSeven (value: float) = Assert.InRange(value, 6.8, 7.2)

let surrounds (value: float) (lower: float, upper: float) =
    Assert.True(lower < value && value < upper, $"{value} is not between {lower} and {upper}")

[<Fact>]
let LinearRegression_FromEveryInput_FindsTheLine () =
    let fits =
        [ LinearRegression.Fit(x, y)
          LinearRegression.Fit(x, y, standardErrors = errors)
          LinearRegression.Fit(table, y)
          LinearRegression.Fit(table, y, errors) ]

    for fit in fits do
        Assert.Equal(1.0, fit.Intercept, 0.1)
        Assert.Equal(2.0, fit.Slopes[0], 0.05)
        Assert.InRange(fit.RSquared, 0.99, 1.0)
        Assert.Equal(8, fit.Residuals.Length)
        nearSeven (fit.Predict 3.0)
        nearSeven (fit.Predict point)

[<Fact>]
let LinearRegression_AskedForItsUncertainty_AnswersAtANumberAndAPoint () =
    let fit = LinearRegression.Fit(x, y)

    Assert.Equal(6, fit.DegreesOfFreedom)
    Assert.InRange(fit.ResidualStandardDeviation, 0.05, 0.2)
    Assert.Equal(fit.StandardErrorOfSlope 0, sqrt (fit.CoefficientCovariance()[1, 1]), 1e-12)
    Assert.Equal(fit.StandardErrorAt 3.0, fit.StandardErrorAt point, 1e-12)
    for interval in
        [ fit.ConfidenceIntervalAt(3.0, confidence = 0.95); fit.ConfidenceIntervalAt(point, 0.95) ] do
        surrounds (fit.Predict 3.0) (interval.Lower, interval.Upper)
    for interval in
        [ fit.PredictionIntervalAt(3.0, probability = 0.95); fit.PredictionIntervalAt(point, 0.95) ] do
        surrounds (fit.Predict 3.0) (interval.Lower, interval.Upper)

    let slope = fit.ConfidenceIntervalForSlope(input = 0, confidence = 0.95)
    surrounds 2.0 (slope.Lower, slope.Upper)
    Assert.InRange(fit.TestSlope(0).PValue, 0.0, 1e-6)
    Assert.Equal(1.0, fit.TestSlopes(Range(0, 1)).NullDistribution.NumeratorDegrees)

[<Fact>]
let NonlinearRegression_ForALine_FindsTheSameLine () =
    // F# has to be told the type of x, or it does not know whether x is a number or errors come first
    let line (x: float) (p: Vector<Dual>) = p[0] + p[1] * Dual.op_Implicit x
    let guess = [| 0.0; 1.0 |]
    let fits =
        [ NonlinearRegression.Fit(x, y, line, initial = guess)
          NonlinearRegression.Fit(x, y, errors, line, guess) ]

    for fit in fits do
        Assert.Equal(2.0, fit.Parameters[1], 0.05)
        Assert.Equal(6, fit.DegreesOfFreedom)
        Assert.Equal(8, fit.Residuals.Length)
        nearSeven (fit.Predict 3.0)

    let fit = fits[0]
    Assert.InRange(fit.ResidualStandardDeviation, 0.05, 0.2)
    Assert.True(fit.StandardErrorOfParameter 1 > 0.0)
    Assert.True(fit.StandardErrorAt 3.0 > 0.0)
    let slope = fit.ConfidenceIntervalForParameter(parameter = 1, confidence = 0.95)
    let curve = fit.ConfidenceIntervalAt(3.0, 0.95)
    let next = fit.PredictionIntervalAt(3.0, 0.95)
    surrounds 2.0 (slope.Lower, slope.Upper)
    surrounds (fit.Predict 3.0) (curve.Lower, curve.Upper)
    surrounds (fit.Predict 3.0) (next.Lower, next.Upper)

[<Fact>]
let LogisticRegression_WithMoreYesLaterOn_HasARisingChance () =
    let passed = [| false; false; true; false; true; false; true; true |]
    let fits = [ LogisticRegression.Fit(x, passed); LogisticRegression.Fit(table, passed) ]

    for fit in fits do
        Assert.True(fit.Slopes[0] > 0.0)
        Assert.True(fit.Intercept < 0.0)
        Assert.True(fit.LogLikelihood < 0.0)
        Assert.True(fit.Predict 0.0 < fit.Predict 7.0)
        Assert.Equal(fit.Predict 3.0, fit.Predict point, 1e-12)
        Assert.True(fit.StandardErrorOfSlope 0 > 0.0)
        Assert.InRange(fit.TestSlope(0).PValue, 0.0, 1.0)
        Assert.InRange(fit.TestSlopes(Range(0, 1)).PValue, 0.0, 1.0)

        let slope = fit.ConfidenceIntervalForSlope(0, 0.95)
        surrounds fit.Slopes[0] (slope.Lower, slope.Upper)
        for interval in [ fit.ConfidenceIntervalAt(3.0, 0.95); fit.ConfidenceIntervalAt(point, 0.95) ] do
            surrounds (fit.Predict 3.0) (interval.Lower, interval.Upper)

[<Fact>]
let MultinomialRegression_WithMoreTrainsLaterOn_HasARisingChance () =
    let ways = [| "bus"; "car"; "bus"; "train"; "car"; "train"; "bus"; "train" |]
    let outcomes = [| "bus"; "car"; "train" |]
    let once = Array.create 8 1
    let fits =
        [ MultinomialRegression.Fit(x, ways, outcomes)
          MultinomialRegression.Fit(table, ways, outcomes)
          MultinomialRegression.Fit(x, ways, outcomes, once)
          MultinomialRegression.Fit(table, ways, outcomes, repeats = once) ]

    for fit in fits do
        Assert.Equal<string[]>(outcomes, fit.Outcomes)
        Assert.True(fit.Slopes("train")[0] > 0.0)
        Assert.True(fit.Intercept "train" < 0.0)
        Assert.True(fit.LogLikelihood < 0.0)
        Assert.True(fit.Predict(0.0)[2] < fit.Predict(7.0)[2])
        Assert.Equal(fit.Predict(3.0)[1], fit.Predict(point)[1], 1e-12)
        Assert.True(fit.StandardErrorOfSlope("train", 0) > 0.0)
        Assert.InRange(fit.TestSlope("train", 0).PValue, 0.0, 1.0)
        Assert.InRange(fit.TestSlopes(Range(0, 1)).PValue, 0.0, 1.0)
        let slope = fit.ConfidenceIntervalForSlope("train", 0, 0.95)
        surrounds (fit.Slopes("train")[0]) (slope.Lower, slope.Upper)

    let model (a: float[]) (b: string[]) =
        let fit = MultinomialRegression.Fit(a, b, outcomes)
        Func<float, Vector<float>>(fun point -> fit.Predict point)
    let predicted = CrossValidation.Predict<string>(x, ways, 8, Random 1, model)
    Assert.Equal(1.0, predicted[0, 0] + predicted[0, 1] + predicted[0, 2], 1e-12)

[<Fact>]
let CoxRegression_WhenLargeInputsHaveTheEventEarly_HasAHazardThatRises () =
    let months = [ 9.0; 7.0; 8.0; 4.0; 5.0; 2.0; 3.0; 3.0 ]
    let times = [| for i, month in Seq.indexed months ->
                       if i = 1 then SurvivalTime.CensoredAt month else SurvivalTime.EventAt month |]
    let once = Array.create 8 1
    let fits =
        [ CoxRegression.Fit(x, times)
          CoxRegression.Fit(table, times)
          CoxRegression.Fit(x, times, once)
          CoxRegression.Fit(table, times, repeats = once) ]

    for fit in fits do
        Assert.True(fit.Slopes[0] > 0.0)
        Assert.True(fit.LogLikelihood < 0.0)
        Assert.Equal(exp (2.0 * fit.Slopes[0]), fit.HazardRatio(5.0, reference = 3.0), 1e-9)
        Assert.Equal(exp (2.0 * fit.Slopes[0]), fit.HazardRatio([| 5.0 |], point), 1e-9)
        Assert.InRange(fit.TestSlope(0).PValue, 0.0, 1.0)
        Assert.InRange(fit.TestSlopes(Range(0, 1)).PValue, 0.0, 1.0)
        let slope = fit.ConfidenceIntervalForSlope(0, 0.95)
        surrounds fit.Slopes[0] (slope.Lower, slope.Upper)
        Assert.Equal((slope.Upper - slope.Lower) / 2.0, 1.959964 * fit.StandardErrorOfSlope 0, 1e-5)

        let curve = fit.Predict 3.0
        Assert.Equal(curve.ProbabilityAbove 5.0, fit.Predict(point).ProbabilityAbove 5.0, 1e-12)
        Assert.True(fit.Predict(7.0).ProbabilityAbove 5.0 < curve.ProbabilityAbove 5.0)
        Assert.InRange(curve.Quantile(probability = 0.5), 2.0, curve.LastTime)

[<Fact>]
let PoissonRegression_WithCountsThatDouble_HasTheSlopeLog2 () =
    let counts = [| 1; 2; 4; 8; 16; 32; 64; 128 |]
    let hours = Array.create 8 1.0
    let fits =
        [ PoissonRegression.Fit(x, counts)
          PoissonRegression.Fit(x, counts, exposures = hours)
          PoissonRegression.Fit(table, counts)
          PoissonRegression.Fit(table, counts, hours) ]

    for fit in fits do
        Assert.Equal(log 2.0, fit.Slopes[0], 1e-6)
        Assert.Equal(0.0, fit.Intercept, 1e-6)
        Assert.Equal(8.0, fit.Predict 3.0, 1e-5)
        Assert.Equal(8.0, fit.Predict point, 1e-5)
        Assert.False fit.IsQuasiPoisson
        Assert.True(fit.StandardErrorOfSlope 0 > 0.0)
        Assert.InRange(fit.TestSlope(0).PValue, 0.0, 1e-6)
        Assert.InRange(fit.TestSlopes(Range(0, 1)).PValue, 0.0, 1e-6)

        let slope = fit.ConfidenceIntervalForSlope(0, 0.95)
        surrounds (log 2.0) (slope.Lower, slope.Upper)
        for interval in [ fit.ConfidenceIntervalAt(3.0, 0.95); fit.ConfidenceIntervalAt(point, 0.95) ] do
            surrounds 8.0 (interval.Lower, interval.Upper)

    // and with counts that do not follow a curve exactly
    let uneven = PoissonRegression.Fit(x, ReadOnlySpan [| 1; 5; 2; 9; 12; 40; 50; 140 |])
    Assert.True(uneven.AsQuasiPoisson().IsQuasiPoisson)
    Assert.True(uneven.Dispersion > 1.0)

[<Fact>]
let BayesianLinearRegression_WithAVagueSlope_FindsTheLine () =
    let vague = Normal.FromStandardDeviation(0.0, 100.0)
    let fits =
        [ BayesianLinearRegression.Fit(x, y, slope = vague)
          BayesianLinearRegression.Fit(table, y, slopes = ReadOnlySpan [| vague |]) ]

    for fit in fits do
        Assert.Equal(2.0, fit.Slope(0).Mean, 0.05)
        Assert.Equal(2.0, fit.Combination(ReadOnlySpan [| 1.0 |]).Mean, 0.05)
        nearSeven (fit.Predict(3.0).Mean)
        nearSeven (fit.Predict(point).Mean)
        nearSeven (fit.PredictObservation(3.0).Mean)
        nearSeven (fit.PredictObservation(point).Mean)
        Assert.Equal(8, fit.LeaveOneOutLogDensities().Length)
        Assert.Equal(8, fit.Residuals.Length)
        Assert.InRange(fit.NoiseStandardDeviation, 0.05, 0.2)
        Assert.True(Double.IsFinite fit.LogMarginalLikelihood)

[<Fact>]
let MixedEffectsRegression_WithThreeGroups_FindsTheSharedSlope () =
    // y = level + 2x, where the three groups have the levels 0, 5 and 10
    let input = Array.init 12 (fun i -> float (i % 4))
    let groups = Array.init 12 (fun i -> [| "a"; "b"; "c" |][i / 4])
    let output = Array.init 12 (fun i -> 5.0 * float (i / 4) + 2.0 * input[i] + 0.1 * (-1.0) ** float (i % 3))
    let column = Matrix<float>.Create(12, 1, fun i _ -> input[i])
    let at = [| 1.0 |]
    let fits =
        [ MixedEffectsRegression.Fit(input, output, groups, varyingSlopes = ReadOnlySpan<int>())
          MixedEffectsRegression.Fit(column, output, groups, ReadOnlySpan<int>()) ]

    for fit in fits do
        Assert.Equal(2.0, fit.Slopes[0], 0.1)
        Assert.Equal(5.0, fit.Intercept, 0.3)
        Assert.Equal<string[]>([| "a"; "b"; "c" |], fit.Groups)
        Assert.Equal(12, fit.Residuals.Length)
        Assert.True(fit.DegreesOfFreedom > 0)
        Assert.InRange(fit.ResidualStandardDeviation, 0.01, 0.3)
        Assert.Equal(7.0, fit.Predict 1.0, 0.3)
        Assert.Equal(7.0, fit.Predict at, 0.3)
        Assert.Equal(2.0, fit.Predict(1.0, group = "a"), 0.3)
        Assert.Equal(12.0, fit.Predict(at, "c"), 0.3)
        Assert.Equal(5.0, fit.GroupStandardDeviationAt 1.0, 0.5)
        Assert.Equal(5.0, fit.GroupStandardDeviationAt at, 0.5)
        Assert.True(fit.StandardErrorOfSlope 0 > 0.0)
        Assert.InRange(fit.TestSlope(0).PValue, 0.0, 0.01)
        Assert.InRange(fit.TestGroups().PValue, 0.0, 0.01)

        let slope = fit.ConfidenceIntervalForSlope(0, 0.95)
        surrounds 2.0 (slope.Lower, slope.Upper)
        for interval in [ fit.PredictionIntervalAt(1.0, 0.95); fit.PredictionIntervalAt(at, 0.95) ] do
            surrounds 7.0 (interval.Lower, interval.Upper)
        for interval in [ fit.PredictionIntervalAt(1.0, "a", 0.95); fit.PredictionIntervalAt(at, "a", 0.95) ] do
            surrounds 2.0 (interval.Lower, interval.Upper)

[<Fact>]
let MixedEffectsRegression_WithSlopesThatVary_TestsThem () =
    // y = slope * x, where the five groups have the slopes 1 to 5
    let input = Array.init 30 (fun i -> float (i % 6))
    let groups = Array.init 30 (fun i -> string (i / 6))
    let output = Array.init 30 (fun i -> float (1 + i / 6) * input[i] + 0.1 * float (i * i % 7 - 3))
    let fit = MixedEffectsRegression.Fit(input, output, groups, varyingSlopes = ReadOnlySpan [| 0 |])

    Assert.Equal(3.0, fit.Slopes[0], 0.1)
    Assert.InRange(fit.TestVaryingSlopes(0).PValue, 0.0, 1e-6)

[<Fact>]
let CrossValidation_WithEveryInput_PredictsTheLeftOutPoints () =
    // the type of the outputs is needed, <float>, and so are a Func around the prediction and the types of a and b
    let random = Random 1
    let groups = [| "a"; "a"; "b"; "b"; "c"; "c"; "d"; "d" |]
    let line (a: float[]) (b: float[]) = Func<float, float>(LinearRegression.Fit(a, b).Predict)
    let plane (a: Matrix<float>) (b: float[]) =
        let fit = LinearRegression.Fit(a, b)
        Func<ReadOnlySpan<float>, float>(fun point -> fit.Predict point)
    let predictions =
        [ CrossValidation.Predict<float>(x, y, folds = 4, random = random, fit = line)
          CrossValidation.Predict<float>(x, y, groups, 4, random, line)
          CrossValidation.Predict<float>(table, y, 4, random, plane)
          CrossValidation.Predict<float>(table, y, groups, 4, random, plane) ]

    for predicted in predictions do
        nearSeven predicted[3]

[<Fact>]
let CrossValidation_OfAModelWithTwoNumbers_GivesARowForEachPoint () =
    let random = Random 1
    let groups = [| "a"; "a"; "b"; "b"; "c"; "c"; "d"; "d" |]
    let withOne value = Vector<float>.From(ReadOnlySpan [| value; 1.0 |])
    let line (a: float[]) (b: float[]) =
        let fit = LinearRegression.Fit(a, b)
        Func<float, Vector<float>>(fun point -> withOne (fit.Predict point))
    let plane (a: Matrix<float>) (b: float[]) =
        let fit = LinearRegression.Fit(a, b)
        Func<ReadOnlySpan<float>, Vector<float>>(fun point -> withOne (fit.Predict point))
    let predictions =
        [ CrossValidation.Predict<float>(x, y, 4, random, line)
          CrossValidation.Predict<float>(x, y, groups, 4, random, line)
          CrossValidation.Predict<float>(table, y, 4, random, plane)
          CrossValidation.Predict<float>(table, y, groups, folds = 4, random = random, fit = plane) ]

    for predicted in predictions do
        nearSeven predicted[3, 0]
        Assert.Equal(1.0, predicted[7, 1])

[<Fact>]
let Repeats_OfEveryRowTwice_LeaveTheSlopesAndNarrowTheErrors () =
    let twice = Array.create 8 2
    let passed = [| false; false; true; false; true; false; true; true |]
    let counts = [| 1; 5; 2; 9; 12; 40; 50; 140 |]

    // a third list is still that of the errors or the exposures
    Assert.Equal(6, LinearRegression.Fit(x, y, errors).DegreesOfFreedom)

    for fit in
        [ LinearRegression.Fit(x, y, repeats = twice)
          LinearRegression.Fit(table, y, repeats = twice)
          LinearRegression.Fit(x, y, standardErrors = errors, repeats = twice)
          LinearRegression.Fit(table, y, errors, twice) ] do
        Assert.Equal(14, fit.DegreesOfFreedom)
        Assert.Equal(LinearRegression.Fit(x, y).Slopes[0], fit.Slopes[0], 1e-12)

    for fit in [ LogisticRegression.Fit(x, passed, twice); LogisticRegression.Fit(table, passed, repeats = twice) ] do
        let once = LogisticRegression.Fit(x, passed)
        Assert.Equal(once.Slopes[0], fit.Slopes[0], 1e-9)
        Assert.Equal(once.StandardErrorOfSlope 0, sqrt 2.0 * fit.StandardErrorOfSlope 0, 1e-9)

    for fit in
        [ PoissonRegression.Fit(x, counts, repeats = twice)
          PoissonRegression.Fit(table, counts, exposures = Array.create 8 1.0, repeats = twice) ] do
        let once = PoissonRegression.Fit(x, counts)
        Assert.Equal(once.Slopes[0], fit.Slopes[0], 1e-9)
        Assert.Equal(once.StandardErrorOfSlope 0, sqrt 2.0 * fit.StandardErrorOfSlope 0, 1e-9)

[<Fact>]
let Ridge_WithATinyPenalty_IsThePlainFit () =
    let passed = [| false; false; true; false; true; false; true; true |]
    let counts = [| 1; 5; 2; 9; 12; 40; 50; 140 |]
    let ones = Array.create 8 1.0
    let once = Array.create 8 1

    for fit in
        [ LinearRegression.FitRidge(x, y, 1e-9, true)
          LinearRegression.FitRidge(table, y, penalty = 1e-9, standardize = false)
          LinearRegression.FitRidge(x, y, 1e-9, true, repeats = once)
          LinearRegression.FitRidge(table, y, 1e-9, true, ones, once) ] do
        Assert.Equal(LinearRegression.Fit(x, y).Predict 7.0, fit.Predict 7.0, 1e-6)

    for fit in
        [ LogisticRegression.FitRidge(x, passed, 1e-9, true)
          LogisticRegression.FitRidge(table, passed, 1e-9, true, once) ] do
        Assert.Equal(LogisticRegression.Fit(x, passed).Slopes[0], fit.Slopes[0], 1e-6)

    for fit in
        [ PoissonRegression.FitRidge(x, counts, 1e-9, true)
          PoissonRegression.FitRidge(table, counts, 1e-9, true, exposures = ones, repeats = once) ] do
        Assert.Equal(PoissonRegression.Fit(x, counts).Slopes[0], fit.Slopes[0], 1e-6)

    // the penalty is chosen by points that were left out
    let ridge (a: float[]) (b: bool[]) = Func<float, float>(LogisticRegression.FitRidge(a, b, 1.0, true).Predict)
    let predicted = CrossValidation.Predict<bool>(x, passed, folds = 4, random = Random 1, fit = ridge)

    Assert.True(predicted |> Array.forall (fun p -> p > 0.0 && p < 1.0))
