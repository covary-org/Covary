module Covary.FromFSharp.Tests.Statistics

open System
open Xunit
open Covary.Numerics.LinearAlgebra
open Covary.Numerics.Statistics

let x = [| 1.0; 2.0; 3.0; 4.0; 5.0 |]
let y = [| 2.0; 4.0; 6.0; 8.0; 10.0 |]

let values = [| 5.1; 4.8; 6.0; 5.5; 5.9; 6.3; 5.2; 5.7 |]

[<Fact>]
let SampleStatistics_OfAnArray_AreCalledOnASpanOrAsFunctions () =
    // x.Mean() is for a span, and F# does not turn an array into one before a dot
    Assert.Equal(3.0, ReadOnlySpan(x).Mean())
    Assert.Equal(3.0, SampleStatistics.Mean<float> x)
    Assert.Equal(3.0, SampleStatistics.Median<float> x)
    Assert.Equal(3.0, SampleStatistics.Quantile<float>(x, probability = 0.5))
    Assert.Equal(2.0, SampleStatistics.PopulationVariance<float> x, 1e-12)
    Assert.Equal(2.5, SampleStatistics.SampleVariance<float> x, 1e-12)
    Assert.Equal(sqrt 2.0, SampleStatistics.PopulationStandardDeviation<float> x, 1e-12)
    Assert.Equal(sqrt 2.5, SampleStatistics.SampleStandardDeviation<float> x, 1e-12)
    Assert.Equal(2.0, SampleStatistics.Mean<int>(ReadOnlySpan [| 1; 2; 3 |]))

[<Fact>]
let SampleStatistics_OfTwoArrays_NeedBothTypes () =
    Assert.Equal(5.0, SampleStatistics.SampleCovariance<float, float>(x, y), 1e-12)
    Assert.Equal(1.0, SampleStatistics.Correlation<float, float>(x, y), 1e-12)
    Assert.Equal(1.0, SampleStatistics.SpearmanCorrelation<float, float>(x, y), 1e-12)
    Assert.Equal(1.0, SampleStatistics.KendallCorrelation<float, float>(x, y), 1e-12)

[<Fact>]
let ConfidenceIntervals_ForSimpleSamples_SurroundTheirEstimate () =
    let mean = ConfidenceInterval.ForMean(x, confidence = 0.95)
    let difference = ConfidenceInterval.ForDifferenceOfMeans(x, y, 0.95)
    let share = ConfidenceInterval.ForProportion(successes = 5, trials = 10, confidence = 0.95)
    let resampled =
        Bootstrap.ConfidenceIntervalFor<float>(
            values, (fun sample -> Array.average sample), 0.95, Random 1, resamples = 500)

    Assert.Equal(3.0, (mean.Lower + mean.Upper) / 2.0, 1e-12)
    Assert.InRange(-3.0, difference.Lower, difference.Upper)
    Assert.InRange(0.5, share.Lower, share.Upper)
    Assert.InRange(Array.average values, resampled.Lower, resampled.Upper)

[<Fact>]
let Results_TakenApart_GiveEveryPart () =
    // F# has no pattern for these, but returns the out arguments of Deconstruct as a tuple
    let interval = ConfidenceInterval(1.0, 2.0, 0.95)

    Assert.Equal((1.0, 2.0, 0.95), interval.Deconstruct())
    Assert.Equal((1.0, 2.0, 0.9), PredictionInterval(1.0, 2.0, 0.9).Deconstruct())
    Assert.True((interval = ConfidenceInterval(1.0, 2.0, 0.95)))

[<Fact>]
let SampleSizes_FromTheRemarks_AreTheSame () =
    Assert.Equal(5209, SampleSize.ForProportion(margin = 0.005, proportion = 0.03, confidence = 0.95))
    Assert.Equal(99, SampleSize.ForMean(margin = 2.0, standardDeviation = 10.0, confidence = 0.95))

[<Fact>]
let RunningStatistics_InTwoParts_MatchTheWhole () =
    let running, rest = RunningStatistics(), RunningStatistics()
    for value in x do
        running.Add value
    for value in y do
        rest.Add value
    running.Add rest

    let all = Array.append x y
    Assert.Equal(10L, running.Count)
    Assert.Equal(4.5, running.Mean, 1e-12)
    Assert.Equal(SampleStatistics.SampleVariance<float> all, running.SampleVariance, 1e-12)
    Assert.Equal(sqrt running.SampleVariance, running.SampleStandardDeviation, 1e-12)

[<Fact>]
let Scaling_ThereAndBack_IsTheValue () =
    let scaling = Scaling.Fit x

    Assert.Equal((3.0, sqrt 2.5), (scaling.Offset, scaling.Scale))
    Assert.Equal(0.0, scaling.Apply 3.0, 1e-12)
    Assert.Equal(5.0, scaling.Undo(scaling.Apply 5.0), 1e-12)
    Assert.Equal(5.0, scaling.Undo(scaling.Apply x)[4], 1e-12)
    Assert.Equal(2.0 * sqrt 2.5, scaling.UndoSpread 2.0, 1e-12)

[<Fact>]
let DensityEstimate_WithAndWithoutABandwidth_IsHighestInTheMiddle () =
    let estimate = DensityEstimate.Fit x
    let given = DensityEstimate.Fit(x, bandwidth = 0.5)

    Assert.True(estimate.Density 3.0 > estimate.Density 0.0)
    Assert.True(estimate.Bandwidth > 0.0)
    Assert.Equal(0.5, given.Bandwidth)

[<Fact>]
let KaplanMeier_WhenSomeAreCensored_FallsAtTheEvents () =
    // 3 of 4 get past 1, and then 1 of the 2 that are left gets past 3
    let censored = [ false; true; false; true ]
    let times =
        [| for time, isCensored in Seq.zip x censored ->
               if isCensored then SurvivalTime.CensoredAt time else SurvivalTime.EventAt time |]
    let curve = KaplanMeier.Fit times
    let interval = curve.ConfidenceIntervalAt(3.0, confidence = 0.95)

    Assert.Equal(0.375, curve.ProbabilityAbove 3.5, 1e-12)
    Assert.Equal(sqrt (21.0 / 256.0), curve.StandardErrorAt 3.5, 1e-12)
    Assert.Equal((2, 3.0), (curve.AtRisk 3.0, curve.Quantile(probability = 0.5)))
    Assert.True(interval.Lower < 0.375 && 0.375 < interval.Upper)
    Assert.Equal(1.0, curve.ConfidenceIntervalForQuantile(0.5, confidence = 0.95).Lower)
    Assert.Equal(KaplanMeierStep(1.0, 4, 1, 0.75, curve.StandardErrorAt 1.0), curve.Steps[0])
    Assert.Equal((1.0, 4, 1, 0.75, curve.StandardErrorAt 1.0), curve.Steps[0].Deconstruct())

[<Fact>]
let PrincipalComponents_OfPointsOnALine_HaveOneDirection () =
    // the points are on y = 2x, so the first direction holds everything
    let points = Matrix<float>.Create(5, 2, fun i j -> if j = 0 then x[i] else y[i])
    let components = PrincipalComponents.Fit(points, standardize = false)
    let scores = components.Scores(points, components = 1)

    Assert.Equal(1.0, components.ProportionOfVariance[0], 1e-12)
    Assert.Equal(2.0, components.Directions[1, 0] / components.Directions[0, 0], 1e-9)
    Assert.Equal(10.0, components.Reconstruct(scores)[4, 1], 1e-9)

// a record of F#, as somebody would read it from a file
type House =
    { Area: float
      Price: float option
      District: string }

let houses =
    [| { Area = 80.0; Price = Some 200.0; District = "north" }
       { Area = 120.0; Price = None; District = "south" }
       { Area = 100.0; Price = Some 260.0; District = "south" } |]

[<Fact>]
let Inputs_FromRecordsOfFSharp_MakeATable () =
    // a function for a Nullable has to make one
    let inputs =
        Inputs<House>(houses)
            .Number("area", fun house -> Nullable house.Area)
            .Category("district", (fun house -> house.District), leaveOut = "north")

    Assert.Equal<string[]>([| "area"; "district = south" |], inputs.ColumnNames)
    Assert.Equal(1.0, inputs.ToMatrix()[1, 1])
    Assert.Equal<float[]>([| 80.0; 0.0 |], inputs.Row houses[0])
    Assert.Equal(Range(1, 2), inputs.ColumnsOf "district")

[<Fact>]
let SkipMissing_WithAnOptionOfFSharp_SkipsNone () =
    // SkipMissing does not look inside an option, so make it a Nullable. The last argument is params in C#, and F#
    // needs it, also when it is empty
    let price: Func<House, obj> = Func<_, _>(fun house -> box (Option.toNullable house.Price))
    let area: Func<House, obj> = Func<_, _>(fun house -> box house.Area)
    let struct (kept, skipped) = houses.SkipMissing(price, ReadOnlySpan [| area |])

    Assert.Equal((2, 1), (kept.Length, skipped.Length))
    Assert.Equal("south", skipped[0].District)
