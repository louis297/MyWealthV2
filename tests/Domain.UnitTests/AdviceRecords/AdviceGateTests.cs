using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Advice-assignments R13, R14: the gate on an assign of portfolio 15.</summary>
public class AdviceGateTests
{
    private static readonly DateOnly Today = new(2027, 1, 31);

    private static readonly RecommendationState Good =
        new(AdviceAction.Assign, 15, true, new DateOnly(2026, 12, 22), AdviceOutcome.Accepted);

    private static AdviceGateFailure? Check(RecommendationState? recommendation, int months = 12, bool on = true) =>
        AdviceGate.Check(AdviceSettings.Create(on, months), recommendation, 15, Today);

    [Test]
    public void WithTheSettingOff_NothingFails()
    {
        Check(null, on: false).ShouldBeNull();
        Check(new RecommendationState(AdviceAction.Remove, null, true, new DateOnly(2001, 1, 1), AdviceOutcome.Declined), on: false)
            .ShouldBeNull();
    }

    [TestCase(AdviceAction.Assign)]
    [TestCase(AdviceAction.Change)]
    [TestCase(AdviceAction.Keep)]
    public void AcceptedAdviceOfThePortfolio_Passes(AdviceAction action)
    {
        Check(Good with { Action = action }).ShouldBeNull();
        Check(Good with { Action = action, Decision = AdviceOutcome.AcceptedInPart }).ShouldBeNull();
    }

    [Test]
    public void EachPart_FailsAlone()
    {
        Check(null).ShouldBe(AdviceGateFailure.NoRecommendation);
        Check(Good with { PortfolioId = 16 }).ShouldBe(AdviceGateFailure.AnotherPortfolio);
        Check(Good with { Action = AdviceAction.Remove, PortfolioId = null }).ShouldBe(AdviceGateFailure.AnotherPortfolio);
        Check(Good with { GivenOn = new DateOnly(2025, 12, 1) }).ShouldBe(AdviceGateFailure.TooOld);
        Check(Good with { Decision = null }).ShouldBe(AdviceGateFailure.NotAccepted);
        Check(Good with { Decision = AdviceOutcome.Declined }).ShouldBe(AdviceGateFailure.NotAccepted);
    }

    [Test]
    public void ThePartThatFailsFirst_IsTheOneReported()
    {
        var bad = new RecommendationState(AdviceAction.Assign, 16, true, new DateOnly(2001, 1, 1), null);

        Check(bad).ShouldBe(AdviceGateFailure.AnotherPortfolio);
        Check(bad with { PortfolioId = 15 }).ShouldBe(AdviceGateFailure.TooOld);
    }

    [TestCase(1, "2026-12-31", "2026-12-30")]
    [TestCase(2, "2026-11-30", "2026-11-29")]
    [TestCase(12, "2026-01-31", "2026-01-30")]
    [TestCase(120, "2017-01-31", "2017-01-30")]
    public void AdviceOfExactlySoManyMonthsAgo_Passes_AndOneDayOlderFails(int months, string oldest, string tooOld)
    {
        Check(Good with { GivenOn = DateOnly.Parse(oldest) }, months).ShouldBeNull();
        Check(Good with { GivenOn = DateOnly.Parse(tooOld) }, months).ShouldBe(AdviceGateFailure.TooOld);
    }
}
