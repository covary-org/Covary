module Covary.FromFSharp.Tests.Predictions

open Xunit
open Covary.Numerics.Predictions

let chances = [| 0.1; 0.4; 0.3; 0.8; 0.5; 0.7 |]
let answers = [| false; true; false; true; false; true |]

[<Fact>]
let RocCurve_ForAGoodScore_IsAboveOneThatSaysLittle () =
    let scores = [| 1.0; 2.0; 3.0; 4.0; 5.0; 6.0 |]
    let other = [| 3.0; 1.0; 2.0; 3.0; 1.0; 2.0 |]

    // 2, 4 and 6 are a yes, and beat 1, 2 and 3 of the nos
    let curve = RocCurve.Of(scores, answers)
    let interval = curve.ConfidenceIntervalForAuc(confidence = 0.95)
    let gain = RocCurve.ConfidenceIntervalForDifference(scores, other, answers, 0.95)

    Assert.Equal(2.0 / 3.0, curve.Auc, 1e-15)
    Assert.InRange(curve.Auc, interval.Lower, interval.Upper)
    Assert.True(gain.Upper > 0.0)
    Assert.Equal(RocPoint(6.0, 0.0, 1.0 / 3.0), curve.Points[1])

[<Fact>]
let Calibration_WithTwoGroups_ComparesTheirShares () =
    let cuts = [| 0.45 |]
    let halves = Calibration.ByCount(chances, answers, groups = 2)
    let grades = Calibration.ByCuts(chances, answers, cuts)

    Assert.Equal<CalibrationGroup>(halves, grades)
    Assert.Equal(1, halves[0].Yeses)
    Assert.Equal(CalibrationGroup(0.5, 0.25, 1, 4).ActualShare, 0.25)

[<Fact>]
let ScoringRules_ForEvenChances_GiveAQuarterAndLogTwo () =
    let even = Array.create 6 0.5

    Assert.Equal(0.25, ScoringRule.Brier(even, answers), 1e-15)
    Assert.Equal(log 2.0, ScoringRule.LogLoss(even, answers), 1e-15)
