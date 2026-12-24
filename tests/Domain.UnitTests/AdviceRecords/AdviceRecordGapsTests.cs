using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.AdviceRecords.AdviceContents;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Advice-records R21, R23, R26: what a record still needs before it is given, each name alone and in order.</summary>
public class AdviceRecordGapsTests
{
    [Test]
    public void ARecordWithNothingMissing_NeedsNothing()
    {
        var record = Open(Of(Entry(portfolio: APortfolio, goals: [Goal])));

        record.Needs(Basis()).ShouldBeEmpty();
        record.Recommendations[0].Needs(Basis()).ShouldBeEmpty();
        Open(new AdviceRecordContent(Title, new AdviceScope("A plan.", null, Day), otherAdvice: "Keep some cash."))
            .Needs(Basis()).ShouldBeEmpty("other advice alone is advice");
    }

    [Test]
    public void ATitleAlone_NeedsTheScopeItsDayAndContent_InOrder()
    {
        ShouldNeed(
            Open(new AdviceRecordContent(Title)).Needs(Basis()),
            (AdviceGap.Scope, "Scope", AdviceNeed.ScopeMessage),
            (AdviceGap.ScopeExplainedOn, "Scope", AdviceNeed.ScopeExplainedOnMessage),
            (AdviceGap.Content, "Content", AdviceNeed.ContentMessage));
    }

    [Test]
    public void Disclosure_IsTheLastNameOfTheRecord_WhileTheFirmAsksForIt_AndIsNoRefusalOfItsOwn()
    {
        Open(new AdviceRecordContent(Title)).Needs(Basis(needsDisclosure: true)).Select(need => need.Gap)
            .ShouldBe([AdviceGap.Scope, AdviceGap.ScopeExplainedOn, AdviceGap.Content, AdviceGap.Disclosure]);

        var record = Open(Of(Entry(portfolio: APortfolio)));
        record.Needs(Basis(needsDisclosure: true)).Select(need => need.Gap).ShouldBe([AdviceGap.Disclosure]);
        record.Needs(Basis(needsDisclosure: true, disclosure: StageState.Complete)).ShouldBeEmpty();
        record.Needs(Basis(needsDisclosure: false)).ShouldBeEmpty();

        // The give answers disclosure_required for it, as of the day of the advice.
        record.GiveRefusals(Basis(needsDisclosure: true), Day).ShouldBeEmpty();
    }

    [Test]
    public void EachNameOfTheRecord_Alone()
    {
        ShouldNeed(Scoped(null, Day).Needs(Basis()), (AdviceGap.Scope, "Scope", AdviceNeed.ScopeMessage));
        ShouldNeed(Scoped("A plan.", null).Needs(Basis()), (AdviceGap.ScopeExplainedOn, "Scope", AdviceNeed.ScopeExplainedOnMessage));
        ShouldNeed(
            Replacing(null).Needs(Basis()),
            (AdviceGap.ChangeFromEarlier, "ChangeFromEarlier", AdviceNeed.ChangeFromEarlierMessage));
        ShouldNeed(
            Replacing("Less in shares.").Needs(Basis(replacedStands: false)), (AdviceGap.Replaces, "Replaces", AdviceNeed.ReplacesMessage));
        Replacing("Less in shares.").Needs(Basis()).ShouldBeEmpty();
        ShouldNeed(
            Replacing(null).Needs(Basis(replacedStands: false)),
            (AdviceGap.ChangeFromEarlier, "ChangeFromEarlier", AdviceNeed.ChangeFromEarlierMessage),
            (AdviceGap.Replaces, "Replaces", AdviceNeed.ReplacesMessage));

        static AdviceRecord Scoped(string? text, DateOnly? day) =>
            Open(new AdviceRecordContent(Title, new AdviceScope(text, "Limits.", day), otherAdvice: "Keep some cash."));

        static AdviceRecord Replacing(string? change) => Open(new AdviceRecordContent(
            Title, new AdviceScope("A plan.", null, Day), Earlier, change, otherAdvice: "Keep some cash."));
    }

    [Test]
    public void EachText_ARecommendationNeeds()
    {
        ShouldNeed(
            Needs(new AdviceRecommendationEntry(AdviceAction.Assign, null, APortfolio) { Benefits = "Growth.", Alternatives = "Cash." }, Basis()),
            (AdviceGap.Reasons, AdviceNeed.ReasonsMessage),
            (AdviceGap.Risks, AdviceNeed.RisksMessage));
        ShouldNeed(
            Needs(Entry(AdviceAction.Change, AnAccount, APortfolio), Basis(OtherPortfolioId)),
            (AdviceGap.WhatChanges, AdviceNeed.WhatChangesMessage));
        ShouldNeed(
            Needs(Entry(AdviceAction.Remove, AnAccount), Basis(OtherPortfolioId)), (AdviceGap.WhatChanges, AdviceNeed.WhatChangesMessage));
        Needs(Entry(AdviceAction.Keep, AnAccount), Basis(OtherPortfolioId)).ShouldBeEmpty();
        Needs(With(AdviceAction.Remove), Basis(OtherPortfolioId)).ShouldBeEmpty();
    }

    [TestCase(SuitedProfileMatch.Named, true, false)]
    [TestCase(SuitedProfileMatch.NotNamed, true, true)]
    [TestCase(SuitedProfileMatch.NotStated, true, true)]
    [TestCase(SuitedProfileMatch.NotNamed, false, false)]
    [TestCase(SuitedProfileMatch.NotStated, false, false)]
    public void ADepartureReason_IsNeededUnlessThePortfolioNamesTheProfile_OrTheCustomerHasNone(SuitedProfileMatch match, bool hasProfile, bool needed)
    {
        var basis = Basis(PortfolioId, match, hasProfile);
        foreach (var entry in new[] { Entry(portfolio: APortfolio), Entry(AdviceAction.Keep, AnAccount) })
        {
            Needs(entry, basis).Select(need => need.Gap).ShouldBe(needed ? [AdviceGap.DepartureReason] : []);
        }

        Needs(new AdviceRecommendationEntry(AdviceAction.Assign, null, APortfolio)
        {
            Reasons = "Why.", Risks = "Falls.", DepartureReason = "The money is needed soon."
        }, basis).ShouldBeEmpty();
    }

    private static readonly TestCaseData[] Misplaced =
    [
        Case("AnAssignOnAnAccountThatFollowsOne", Entry(AdviceAction.Assign, AnAccount, APortfolio), OtherPortfolioId, AdviceNeed.AssignMessage),
        Case("AKeepOnAnAccountThatFollowsNone", Entry(AdviceAction.Keep, AnAccount), null, AdviceNeed.HeldMessage),
        Case("AChangeOnAnAccountThatFollowsNone", With(AdviceAction.Change, APortfolio), null, AdviceNeed.HeldMessage),
        Case("ARemoveOnAnAccountThatFollowsNone", With(AdviceAction.Remove), null, AdviceNeed.HeldMessage),
        Case("AChangeToThePortfolioItFollows", With(AdviceAction.Change, APortfolio), PortfolioId, AdviceNeed.SamePortfolioMessage)
    ];

    [TestCaseSource(nameof(Misplaced))]
    public void AnActionThatDoesNotStartFromWhereTheAccountIs_NeedsTheAccount(AdviceRecommendationEntry entry, int? held, string message)
    {
        ShouldNeed(Needs(entry, Basis(held)), (AdviceGap.Account, message));
        ShouldNeed(Needs(entry, Basis(held, open: false)), (AdviceGap.Account, AdviceRecordContent.AccountMessage));
    }

    [Test]
    public void ANewAccount_IsNeverMisplaced() => Needs(Entry(portfolio: APortfolio), Basis(open: false)).ShouldBeEmpty();

    [Test]
    public void ADisabledPortfolio_AndAGoalThatIsGone()
    {
        ShouldNeed(Needs(Entry(portfolio: APortfolio), Basis(active: false)), (AdviceGap.Portfolio, AdviceNeed.PortfolioMessage));
        ShouldNeed(
            Needs(Entry(portfolio: APortfolio, goals: [Goal, OtherGoal]), Basis(goals: [GoalId])), (AdviceGap.Goals, AdviceNeed.GoalsMessage));
    }

    [Test]
    public void SeveralAtOnce_AreInTheOrderOfTheNames()
    {
        var entry = new AdviceRecommendationEntry(AdviceAction.Change, AnAccount, APortfolio) { GoalIds = [Goal] };

        Needs(entry, Basis(null, SuitedProfileMatch.NotNamed, active: false, goals: [])).Select(need => need.Gap).ShouldBe(
        [
            AdviceGap.Reasons, AdviceGap.Risks, AdviceGap.WhatChanges, AdviceGap.DepartureReason, AdviceGap.Account,
            AdviceGap.Portfolio, AdviceGap.Goals
        ]);
    }

    private static IReadOnlyList<AdviceNeed> Needs(AdviceRecommendationEntry entry, AdviceBasis basis) =>
        Open(Of(entry)).Recommendations[0].Needs(basis);

    private static AdviceRecommendationEntry With(AdviceAction action, Guid? portfolio = null) =>
        new(action, AnAccount, portfolio) { Reasons = "Why.", Risks = "Falls.", WhatChanges = "Bonds are sold." };

    private static TestCaseData Case(string name, AdviceRecommendationEntry entry, int? held, string message) =>
        new TestCaseData(entry, held, message).SetArgDisplayNames(name);

    private static void ShouldNeed(IReadOnlyList<AdviceNeed> needs, params (AdviceGap Gap, string Message)[] expected) =>
        ShouldNeed(needs, expected.Select(row => (row.Gap, "Recommendations", row.Message)).ToArray());

    private static void ShouldNeed(IReadOnlyList<AdviceNeed> needs, params (AdviceGap Gap, string Field, string Message)[] expected) =>
        needs.ShouldBe(expected.Select(row => new AdviceNeed(row.Gap, new AdviceRefusal(row.Field, row.Message))));
}
