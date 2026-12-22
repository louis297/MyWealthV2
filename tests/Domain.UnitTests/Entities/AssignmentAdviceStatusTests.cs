using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Advice-assignments R10: the status of the advice link of an assignment of portfolio 15.</summary>
public class AssignmentAdviceStatusTests
{
    private static AdviceLinkStatus StatusWith(RecommendationState? recommendation) =>
        AccountPortfolioAssignment.Assign(null, 4, 8, 15, "adviser", new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero))
            .AdviceStatus(recommendation);

    private static RecommendationState State(
        AdviceAction action, int? portfolio, bool inForce = true, AdviceOutcome? decision = null) =>
        new(action, portfolio, inForce, new DateOnly(2026, 12, 22), decision);

    [Test]
    public void NoRecommendation_IsNoAdvice()
    {
        StatusWith(null).ShouldBe(AdviceLinkStatus.NoAdvice);
    }

    [TestCase(AdviceAction.Assign)]
    [TestCase(AdviceAction.Change)]
    [TestCase(AdviceAction.Keep)]
    public void ARecommendationOfThePortfolio_Follows_WhateverTheDecision(AdviceAction action)
    {
        StatusWith(State(action, 15)).ShouldBe(AdviceLinkStatus.Follows);
        StatusWith(State(action, 15, decision: AdviceOutcome.Declined)).ShouldBe(AdviceLinkStatus.Follows);
    }

    [TestCase(AdviceAction.Assign, 16)]
    [TestCase(AdviceAction.Change, 16)]
    [TestCase(AdviceAction.Keep, 16)]
    [TestCase(AdviceAction.Remove, null)]
    [TestCase(AdviceAction.Remove, 15)]
    public void ARecommendationOfAnotherPortfolio_OrARemove_Differs(AdviceAction action, int? portfolio)
    {
        StatusWith(State(action, portfolio)).ShouldBe(AdviceLinkStatus.Differs);
    }

    [TestCase(AdviceAction.Assign, 15)]
    [TestCase(AdviceAction.Assign, 16)]
    [TestCase(AdviceAction.Remove, null)]
    public void ARecordThatIsNotInForce_IsNotInForce_WhateverThePortfolio(AdviceAction action, int? portfolio)
    {
        StatusWith(State(action, portfolio, inForce: false)).ShouldBe(AdviceLinkStatus.NotInForce);
    }
}
