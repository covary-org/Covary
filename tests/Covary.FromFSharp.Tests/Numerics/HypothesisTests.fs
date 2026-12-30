module Covary.FromFSharp.Tests.HypothesisTests

open System
open Xunit
open Covary.Numerics.Distributions
open Covary.Numerics.HypothesisTests
open Covary.Numerics.LinearAlgebra
open Covary.Numerics.Statistics

let x = [| 1.0; 2.0; 3.0; 4.0; 5.0 |]

// values without ties, for the tests that go by rank
let before = [| 5.1; 4.8; 6.0; 5.5; 5.9; 6.3; 5.2; 5.7 |]
let after = [| 5.6; 5.4; 6.7; 5.9; 6.8; 7.1; 5.5; 6.75 |]
let groups = [| before; after; Array.map (fun value -> value + 2.0) before |]

let isAProbability (result: HypothesisTestResult) =
    Assert.InRange(result.PValue, 0.0, 1.0)
    Assert.True(Double.IsFinite result.Statistic)

[<Fact>]
let Results_TakenApart_GiveEveryPart () =
    let interval = ConfidenceInterval(1.0, 2.0, 0.95)

    Assert.Equal((1.5, interval), EffectSize(1.5, interval).Deconstruct())
    Assert.Equal((0, 1, 1.5, interval, 0.04), GroupComparison(0, 1, 1.5, interval, 0.04).Deconstruct())
    Assert.Equal((2.0, 0.04), HypothesisTestResult(2.0, 0.04).Deconstruct())

    let exact = NonparametricTestResult(2.0, 0.04, PValueMethod.Exact)
    let withT = HypothesisTestResult<StudentT>(2.0, 0.04, StudentT 5.0)
    Assert.Equal(PValueMethod.Exact, exact.Method)
    Assert.Equal(5.0, withT.NullDistribution.DegreesOfFreedom)

[<Fact>]
let TestsOfMeans_ForPairsThatRose_FindTheRise () =
    Assert.InRange(HypothesisTest.PairedT(before, after).PValue, 0.0, 0.01)
    Assert.Equal(1.0, HypothesisTest.OneSampleT(x, mean = 3.0).PValue, 1e-9)
    isAProbability (HypothesisTest.WelchT(before, after))
    isAProbability (HypothesisTest.PooledT(before, after))
    isAProbability (HypothesisTest.WelchAnova groups)
    isAProbability (HypothesisTest.OneWayAnova groups)
    isAProbability (HypothesisTest.Permutation(before, after, Random 1, shuffles = 99))
    Assert.True(EffectSize.CohensD(after, before, confidence = 0.95).Value > 0.0)

[<Fact>]
let TestsOfRanks_ForPairsThatRose_FindTheRise () =
    // the method is a Nullable, and takes a plain PValueMethod
    let signs = HypothesisTest.Sign(before, after)
    let exact = HypothesisTest.WilcoxonSignedRank(before, after, method = PValueMethod.Exact)

    Assert.Equal(2.0 / 256.0, signs.PValue, 1e-12) // all 8 rose
    Assert.Equal(2.0 / 256.0, exact.PValue, 1e-12)
    Assert.Equal(PValueMethod.Exact, exact.Method)
    isAProbability (HypothesisTest.MannWhitney(before, after))
    isAProbability (HypothesisTest.KruskalWallis(groups, Random 1, shuffles = 99))
    Assert.InRange(HypothesisTest.Kendall(before, after, Random 1).PValue, 0.0, 0.05)

[<Fact>]
let TestsOfCounts_ForEvenCounts_FindNothing () =
    let table = Matrix<int>.Create(2, 2, fun _ _ -> 10)
    let observed, expected = [| 10; 10 |], [| 10.0; 10.0 |]

    Assert.Equal(1.0, HypothesisTest.ChiSquaredGoodnessOfFit(observed, expected).PValue, 1e-9)
    Assert.Equal(1.0, HypothesisTest.ChiSquaredIndependence(table).PValue, 1e-9)
    Assert.Equal(1.0, HypothesisTest.FisherExact(table).PValue, 1e-9)
    Assert.Equal(1.0, HypothesisTest.McNemar(yesThenNo = 5, noThenYes = 5).PValue, 1e-9)

[<Fact>]
let TestsOfShapeAndSpread_ForOrdinaryValues_GiveAProbability () =
    let normal = Normal.FromStandardDeviation(5.5, 0.5)

    isAProbability (HypothesisTest.KolmogorovSmirnov(before, normal.CumulativeProbability))
    isAProbability (HypothesisTest.KolmogorovSmirnov(before, after))
    isAProbability (HypothesisTest.ShapiroWilk(before, Random 1, draws = 99))
    isAProbability (HypothesisTest.LjungBox(before, lags = 2))
    isAProbability (HypothesisTest.OneSampleVariance(before, variance = 0.25))
    isAProbability (HypothesisTest.Levene groups)
    isAProbability (HypothesisTest.Grubbs before)

    // a function that takes a span has to be written in place, with its type
    let fitted =
        HypothesisTest.KolmogorovSmirnov(
            before, (fun (values: ReadOnlySpan<float>) -> Normal.Fit values), Random 1, draws = 99)
    isAProbability fitted

[<Fact>]
let GroupComparisons_ForThreeGroups_CompareEachPair () =
    for comparisons in [ HypothesisTest.GamesHowell(groups, 0.95); HypothesisTest.Tukey(groups, confidence = 0.95) ] do
        Assert.Equal(3, comparisons.Length)
        Assert.Equal((0, 1), (comparisons[0].First, comparisons[0].Second))

[<Fact>]
let MultipleTesting_WithTwoPValues_MakesThemLarger () =
    let pValues = [| 0.01; 0.04 |]

    Assert.Equal(0.02, MultipleTesting.Holm(pValues)[0], 1e-12)
    Assert.Equal(0.04, MultipleTesting.BenjaminiHochberg(pValues)[1], 1e-12)

[<Fact>]
let LogRank_ForGroupsOfSurvivalTimes_ComparesThem () =
    let first = [| SurvivalTime.EventAt 1.0; SurvivalTime.CensoredAt 3.0 |]
    let second = [| SurvivalTime.EventAt 2.0; SurvivalTime.EventAt 4.0 |]
    let both = [| first; second |] // F# turns an array with a name into a span, and not one written in the call
    let result = HypothesisTest.LogRank both

    Assert.Equal(1.0 / 17.0, result.Statistic, 1e-12)
