using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.AdviceRecords.AdviceContents;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Advice-records R9 to R16, R18: the shape of an advice record, each refusal once at its key, and what a write
/// stores.</summary>
public class AdviceRecordContentTests
{
    [Test]
    public void ATitleAlone_AndTheWholeDocument_AreTaken()
    {
        new AdviceRecordContent("T").Refusals().ShouldBeEmpty();
        new AdviceRecordContent(new string('t', 100)).Refusals().ShouldBeEmpty();
        Whole().Refusals().ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ATitle_IsRequired(string? title) => ShouldRefuse(new AdviceRecordContent(title), "Title", AdviceRecordContent.TitleMessage);

    [Test]
    public void ATitleOf101Characters_IsRefused_AndSpacesAroundItDoNotCount()
    {
        ShouldRefuse(new AdviceRecordContent(new string('t', 101)), "Title", AdviceRecordContent.TitleMessage);
        new AdviceRecordContent($"  {new string('t', 100)}  ").Refusals().ShouldBeEmpty();
    }

    [Test]
    public void AScope_TakesAnyOfItsParts_AndADayWithNoText()
    {
        Scoped(new AdviceScope(null, null, null)).Refusals().ShouldBeEmpty();
        Scoped(new AdviceScope(null, null, Day)).Refusals().ShouldBeEmpty();
        Scoped(new AdviceScope(Long(2000), Long(2000), new DateOnly(1900, 1, 1))).Refusals().ShouldBeEmpty();
        ShouldRefuse(Scoped(new AdviceScope(Long(2001), null, null)), "Scope", AdviceRecordContent.ScopeTextMessage);
        ShouldRefuse(Scoped(new AdviceScope(null, Long(2001), null)), "Scope", AdviceRecordContent.ScopeLimitsMessage);
        ShouldRefuse(
            Scoped(new AdviceScope(null, null, new DateOnly(1899, 12, 31))), "Scope", AdviceRecordContent.ScopeExplainedOnMessage);
    }

    [Test]
    public void TheOtherTexts_HaveTheirBounds()
    {
        new AdviceRecordContent(
            Title,
            replaces: Earlier,
            changeFromEarlier: Long(2000),
            otherAdvice: Long(4000),
            conduct: new AdviceConduct(Long(2000), Long(2000))).Refusals().ShouldBeEmpty();
        ShouldRefuse(new AdviceRecordContent(Title, otherAdvice: Long(4001)), "OtherAdvice", AdviceRecordContent.OtherAdviceMessage);
        ShouldRefuse(
            new AdviceRecordContent(Title, conduct: new AdviceConduct(Long(2001), null)), "Conduct", AdviceRecordContent.ConflictsMessage);
        ShouldRefuse(
            new AdviceRecordContent(Title, conduct: new AdviceConduct(null, Long(2001))), "Conduct", AdviceRecordContent.ExtraCareMessage);
        ShouldRefuse(
            new AdviceRecordContent(Title, replaces: Earlier, changeFromEarlier: Long(2001)),
            "ChangeFromEarlier",
            AdviceRecordContent.ChangeFromEarlierMessage);
    }

    [Test]
    public void AChangeFromEarlier_IsTakenOnlyWithReplaces()
    {
        ShouldRefuse(
            new AdviceRecordContent(Title, changeFromEarlier: "Less in shares."),
            "ChangeFromEarlier",
            AdviceRecordContent.ChangeFromEarlierMessage);
        new AdviceRecordContent(Title, changeFromEarlier: "  ").Refusals().ShouldBeEmpty();
        new AdviceRecordContent(Title, replaces: Earlier).Refusals().ShouldBeEmpty();
    }

    [Test]
    public void EachActionWithWhatItTakes_IsTaken()
    {
        Of(
            Entry(portfolio: APortfolio),
            Entry(portfolio: OtherPortfolio),
            Entry(AdviceAction.Keep, AnAccount),
            Entry(AdviceAction.Remove, OtherAccount),
            Entry(AdviceAction.Change, Guid.NewGuid(), APortfolio),
            Entry(AdviceAction.Assign, Guid.NewGuid(), APortfolio)).Refusals().ShouldBeEmpty();
        new AdviceRecordContent(Title, recommendations: [new AdviceRecommendationEntry(AdviceAction.Remove, AnAccount)])
            .Refusals().ShouldBeEmpty("a save never asks what a record still needs");
    }

    private static readonly TestCaseData[] RefusedEntries =
    [
        Case("NoAction", AdviceRecordContent.ActionMessage, Entry(null, AnAccount)),
        Case("AnUnknownAction", AdviceRecordContent.ActionMessage, Entry((AdviceAction)9, AnAccount)),
        Case("ANewAccountWithKeep", AdviceRecordContent.NewAccountMessage, Entry(AdviceAction.Keep)),
        Case("ANewAccountWithChange", AdviceRecordContent.NewAccountMessage, Entry(AdviceAction.Change, null, APortfolio)),
        Case("ANewAccountWithRemove", AdviceRecordContent.NewAccountMessage, Entry(AdviceAction.Remove)),
        Case("AnAssignWithNoPortfolio", AdviceRecordContent.PortfolioRequiredMessage, Entry(AdviceAction.Assign, AnAccount)),
        Case("AChangeWithNoPortfolio", AdviceRecordContent.PortfolioRequiredMessage, Entry(AdviceAction.Change, AnAccount)),
        Case("AKeepWithAPortfolio", AdviceRecordContent.PortfolioNotTakenMessage, Entry(AdviceAction.Keep, AnAccount, APortfolio)),
        Case("ARemoveWithAPortfolio", AdviceRecordContent.PortfolioNotTakenMessage, Entry(AdviceAction.Remove, AnAccount, APortfolio)),
        Case("AnAccountTwice", AdviceRecordContent.AccountTwiceMessage, Entry(AdviceAction.Keep, AnAccount), Entry(AdviceAction.Remove, AnAccount)),
        Case("AnIdTwice", AdviceRecordContent.RecommendationIdMessage,
            Entry(AdviceAction.Keep, AnAccount, id: Goal), Entry(AdviceAction.Keep, OtherAccount, id: Goal)),
        Case("AGoalTwice", AdviceRecordContent.GoalsMessage, Entry(portfolio: APortfolio, goals: [Goal, Goal])),
        Case("TwentyOneGoals", AdviceRecordContent.GoalsMessage,
            Entry(portfolio: APortfolio, goals: Enumerable.Range(0, 21).Select(_ => Guid.NewGuid()).ToArray())),
        Case("TwentyOneRecommendations", AdviceRecordContent.RecommendationsLimitMessage,
            Enumerable.Range(0, 21).Select(_ => Entry(portfolio: APortfolio)).ToArray())
    ];

    [TestCaseSource(nameof(RefusedEntries))]
    public void ARecommendation_IsRefusedWithItsMessage(string message, AdviceRecommendationEntry[] entries) =>
        ShouldRefuse(Of(entries), "Recommendations", message);

    [Test]
    public void TwentyRecommendations_AndTwentyGoals_AreTaken()
    {
        var goals = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToArray();
        Of(Enumerable.Range(0, 20).Select(_ => Entry(portfolio: APortfolio, goals: goals)).ToArray()).Refusals().ShouldBeEmpty();
    }

    [TestCase("Reasons")]
    [TestCase("Benefits")]
    [TestCase("Risks")]
    [TestCase("Alternatives")]
    [TestCase("WhatChanges")]
    [TestCase("DepartureReason")]
    public void ATextOfARecommendation_Has2000CharactersAtMost(string field)
    {
        Of(With(field, Long(2000))).Refusals().ShouldBeEmpty();
        ShouldRefuse(Of(With(field, Long(2001))), "Recommendations", AdviceRecordContent.RecommendationTextMessage(field));
    }

    [Test]
    public void ARefusal_IsReportedOnce_HoweverManyRecommendationsHaveIt() =>
        ShouldRefuse(
            Of(Entry(AdviceAction.Assign, AnAccount), Entry(AdviceAction.Assign, OtherAccount)),
            "Recommendations",
            AdviceRecordContent.PortfolioRequiredMessage);

    [Test]
    public void Open_StoresTheDocument_Trimmed_InPreparation()
    {
        var record = Open(Whole());

        record.PublicId.ShouldNotBe(Guid.Empty);
        record.TenantId.ShouldBe(TenantId);
        record.CustomerId.ShouldBe(CustomerId);
        record.Status.ShouldBe(AdviceRecordStatus.InPreparation);
        record.Title.ShouldBe(Title);
        (record.ScopeText, record.ScopeLimits, record.ScopeExplainedOn).ShouldBe(("A plan.", "Our own portfolios.", Day));
        (record.ReplacesAdviceRecordId, record.ChangeFromEarlier).ShouldBe((EarlierId, "Less in shares."));
        (record.OtherAdvice, record.Conflicts, record.ExtraCare).ShouldBe(("Keep some cash.", "We earn a fee.", "We met twice."));
        (record.UpdatedByUserId, record.UpdatedAt).ShouldBe((AdviserId, At));
        record.DomainEvents.ShouldBeEmpty();

        var rows = record.RecommendationsInOrder();
        rows.Select(row => (row.Position, row.Action, row.AccountId, row.PortfolioId)).ShouldBe(
        [
            (0, AdviceAction.Change, AccountId, OtherPortfolioId),
            (1, AdviceAction.Assign, null, PortfolioId),
            (2, AdviceAction.Keep, OtherAccountId, null)
        ]);
        rows.ShouldAllBe(row => row.TenantId == TenantId && row.PublicId != Guid.Empty);
        var first = rows[0];
        (first.Reasons, first.Benefits, first.Risks, first.Alternatives, first.WhatChanges, first.DepartureReason)
            .ShouldBe(("Why.", "Growth.", "Falls.", "Cash.", "A quarter is sold.", "It is needed soon."));
        first.Goals.Select(goal => (goal.TenantId, goal.GoalId)).ShouldBe([(TenantId, GoalId), (TenantId, OtherGoalId)], ignoreOrder: true);
    }

    [Test]
    public void AnEmptyText_IsStoredAsNone()
    {
        var record = Open(new AdviceRecordContent(
            Title,
            new AdviceScope("  ", "", null),
            otherAdvice: " ",
            conduct: new AdviceConduct("", " "),
            recommendations: [new AdviceRecommendationEntry(AdviceAction.Keep, AnAccount) { Reasons = " ", Risks = "" }]));

        new[] { record.ScopeText, record.ScopeLimits, record.OtherAdvice, record.Conflicts, record.ExtraCare }.ShouldAllBe(text => text == null);
        var row = record.Recommendations.ShouldHaveSingleItem();
        (row.Reasons, row.Risks).ShouldBe((null, null));
    }

    [Test]
    public void AWrite_ReplacesEverything_AndClearsWhatItLeavesOut()
    {
        var record = Open(Whole());

        record.Write(new AdviceRecordContent("Another title"), References, 6, At.AddDays(1));

        record.Title.ShouldBe("Another title");
        new object?[]
        {
            record.ScopeText, record.ScopeLimits, record.ScopeExplainedOn, record.ReplacesAdviceRecordId, record.ChangeFromEarlier,
            record.OtherAdvice, record.Conflicts, record.ExtraCare
        }.ShouldAllBe(value => value == null);
        record.Recommendations.ShouldBeEmpty();
        (record.UpdatedByUserId, record.UpdatedAt).ShouldBe((6, At.AddDays(1)));
    }

    [Test]
    public void ARecommendationThatCarriesItsId_KeepsIt_WhateverItsPlaceAndItsAccount()
    {
        var record = Open(Of(Entry(AdviceAction.Keep, AnAccount), Entry(AdviceAction.Keep, OtherAccount), Entry(portfolio: APortfolio)));
        var ids = record.RecommendationsInOrder().Select(row => row.PublicId).ToArray();

        record.Write(
            Of(Entry(AdviceAction.Remove, AnAccount, id: ids[1]), Entry(portfolio: APortfolio), Entry(AdviceAction.Keep, OtherAccount, id: ids[0])),
            References,
            AdviserId,
            At);

        var rows = record.RecommendationsInOrder();
        rows.Select(row => row.Position).ShouldBe([0, 1, 2]);
        rows[0].PublicId.ShouldBe(ids[1]);
        rows[0].AccountId.ShouldBe(AccountId);
        rows[2].PublicId.ShouldBe(ids[0]);
        ids.ShouldNotContain(rows[1].PublicId);
    }

    [Test]
    public void AnIdThatIsNotOfTheRecord_AndAShapeThatIsRefused_ThrowAndChangeNothing()
    {
        var record = Open(Of(Entry(portfolio: APortfolio)));
        var strange = Of(Entry(portfolio: APortfolio, id: Guid.NewGuid()));

        record.RecommendationIdRefusal(strange)
            .ShouldBe(new AdviceRefusal("Recommendations", AdviceRecordContent.RecommendationIdMessage));
        record.RecommendationIdRefusal(Of(Entry(portfolio: APortfolio, id: record.Recommendations[0].PublicId))).ShouldBeNull();
        Should.Throw<DomainException>(() => record.Write(strange, References, 6, At))
            .Message.ShouldBe(AdviceRecordContent.RecommendationIdMessage);
        Should.Throw<DomainException>(() => record.Write(new AdviceRecordContent(null), References, 6, At))
            .Message.ShouldBe(AdviceRecordContent.TitleMessage);
        Should.Throw<DomainException>(() => Open(strange));
        record.Title.ShouldBe(Title);
        record.Recommendations.Count.ShouldBe(1);
        record.UpdatedByUserId.ShouldBe(AdviserId);
    }

    private static AdviceRecordContent Whole() => new(
        $"  {Title} ",
        new AdviceScope(" A plan. ", " Our own portfolios. ", Day),
        Earlier,
        " Less in shares. ",
        [
            new AdviceRecommendationEntry(AdviceAction.Change, AnAccount, OtherPortfolio)
            {
                GoalIds = [Goal, OtherGoal],
                Reasons = " Why. ",
                Benefits = "Growth.",
                Risks = "Falls.",
                Alternatives = "Cash.",
                WhatChanges = "A quarter is sold.",
                DepartureReason = "It is needed soon."
            },
            Entry(portfolio: APortfolio),
            Entry(AdviceAction.Keep, OtherAccount)
        ],
        " Keep some cash. ",
        new AdviceConduct(" We earn a fee. ", " We met twice. "));

    private static AdviceRecordContent Scoped(AdviceScope scope) => new(Title, scope);

    private static AdviceRecommendationEntry With(string field, string text) => new(AdviceAction.Change, AnAccount, APortfolio)
    {
        Reasons = field == "Reasons" ? text : null,
        Benefits = field == "Benefits" ? text : null,
        Risks = field == "Risks" ? text : null,
        Alternatives = field == "Alternatives" ? text : null,
        WhatChanges = field == "WhatChanges" ? text : null,
        DepartureReason = field == "DepartureReason" ? text : null
    };

    private static string Long(int length) => new('x', length);

    private static TestCaseData Case(string name, string message, params AdviceRecommendationEntry[] entries) =>
        new TestCaseData(message, entries).SetArgDisplayNames(name);

    private static void ShouldRefuse(AdviceRecordContent content, string field, string message) =>
        content.Refusals().ShouldBe([new AdviceRefusal(field, message)]);
}
