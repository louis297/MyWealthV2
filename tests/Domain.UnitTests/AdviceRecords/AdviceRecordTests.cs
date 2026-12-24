using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.AdviceRecords.AdviceContents;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Advice-records R7, R25, R27, R31 to R35: a record is given once, keeps what it rests on, and does not change after
/// it; the decisions and a withdrawal come beside it.</summary>
public class AdviceRecordTests
{
    private static readonly AdvicePerson Tess = new(8, "Tess Admin");
    private static readonly AdvicePerson Alex = new(AdviserId, "Alex Adviser");

    [Test]
    public void AGive_KeepsEverythingItRestsOn()
    {
        var record = Open(Of(
            Entry(portfolio: APortfolio, goals: [Goal]),
            new AdviceRecommendationEntry(AdviceAction.Change, AnAccount, OtherPortfolio)
            {
                Reasons = "Why.", Risks = "Falls.", WhatChanges = "Bonds are sold.", DepartureReason = "The firm has not looked at it."
            },
            Entry(AdviceAction.Keep, OtherAccount)));

        record.Give(Kept(PortfolioId), Day.AddDays(6), AdviceChannel.Email, Tess, Alex, At);

        record.Status.ShouldBe(AdviceRecordStatus.Given);
        (record.GivenOn, record.GivenChannel, record.GivenAt).ShouldBe((Day.AddDays(6), AdviceChannel.Email, At));
        (record.GivenByUserId, record.GivenByName, record.AdviserUserId, record.AdviserName)
            .ShouldBe((8, "Tess Admin", AdviserId, "Alex Adviser"));
        (record.FactFindVersionId, record.AssessmentId, record.ProfileName, record.ProfileDescription)
            .ShouldBe((501, 601, "Growth", "Accepts large falls."));
        record.NetWorthJson.ShouldBe("{net}");
        record.DisclosureState.ShouldBe(StageState.Complete, "advice-disclosure R34: that of the day, not of the moment");
        record.RecommendationsInOrder()
            .Select(row => (row.PortfolioId, row.PortfolioJson, row.ProfileMatch, row.HeldPortfolioId, row.HeldPortfolioName))
            .ShouldBe(
            [
                (PortfolioId, "{growth}", ProfileMatch.Named, null, null),
                (OtherPortfolioId, "{balanced}", ProfileMatch.NotStated, PortfolioId, "Growth 80/20"),
                (PortfolioId, "{growth}", ProfileMatch.Named, PortfolioId, "Growth 80/20")
            ]);
        var raised = record.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AdviceRecordGiven>();
        (raised.TenantId, raised.AdviceRecordId, raised.OccurredAt).ShouldBe((TenantId, record.PublicId, At));
    }

    [Test]
    public void ARemove_KeepsThePortfolioItLeaves_AndNoMatch()
    {
        var record = Open(Of(new AdviceRecommendationEntry(AdviceAction.Remove, AnAccount)
        {
            Reasons = "Why.", Risks = "Falls.", WhatChanges = "Nothing is sold."
        }));

        Give(record, Kept(PortfolioId));

        var row = record.Recommendations[0];
        (row.PortfolioId, row.PortfolioJson, row.ProfileMatch, row.HeldPortfolioId, row.HeldPortfolioName)
            .ShouldBe((null, null, null, PortfolioId, "Growth 80/20"));
    }

    [Test]
    public void ACustomerWithNoFactFindAndNoAssessment_IsAdvised_WithNone()
    {
        var record = Open(Of(Entry(portfolio: APortfolio)));

        Give(record, new AdviceBasis { Portfolios = Kept(null).Portfolios, NetWorthJson = "{net}" });

        (record.FactFindVersionId, record.AssessmentId, record.ProfileName, record.ProfileDescription).ShouldBe((null, null, null, null));
        record.Recommendations[0].ProfileMatch.ShouldBe(ProfileMatch.NoProfile);
    }

    [Test]
    public void ARecordThatNeedsSomething_IsNotGiven_AndChangesNothing()
    {
        var record = Open(new AdviceRecordContent(Title, recommendations: [new AdviceRecommendationEntry(AdviceAction.Assign, null, APortfolio)]));

        record.GiveRefusals(Kept(null), Day).Select(refusal => (refusal.Field, refusal.Message)).ShouldBe(
        [
            ("Scope", AdviceNeed.ScopeMessage),
            ("Scope", AdviceNeed.ScopeExplainedOnMessage),
            ("Recommendations", AdviceNeed.ReasonsMessage),
            ("Recommendations", AdviceNeed.RisksMessage)
        ]);
        Should.Throw<DomainException>(() => Give(record, Kept(null))).Message.ShouldBe(AdviceNeed.ScopeMessage);
        record.Status.ShouldBe(AdviceRecordStatus.InPreparation);
        record.GivenOn.ShouldBeNull();
        record.DomainEvents.ShouldBeEmpty();
        record.NetWorthJson.ShouldBeNull();
        record.Recommendations[0].PortfolioJson.ShouldBeNull();
    }

    [Test]
    public void OneNeedOfSeveralRecommendations_IsRefusedOnce()
    {
        var bare = new AdviceRecommendationEntry(AdviceAction.Assign, null, APortfolio) { Risks = "Falls." };

        Open(Of(bare, bare)).GiveRefusals(Kept(null), Day)
            .ShouldBe([new AdviceRefusal("Recommendations", AdviceNeed.ReasonsMessage)]);
    }

    [Test]
    public void TheGivenDay_IsNotBeforeTheScopeWasExplained()
    {
        var record = Open(Of(Entry(portfolio: APortfolio)));

        record.GiveRefusals(Kept(null), Day).ShouldBeEmpty();
        record.GiveRefusals(Kept(null), Day.AddDays(-1)).ShouldBe([new AdviceRefusal("GivenOn", AdviceRecord.GivenOnMessage)]);
        Should.Throw<DomainException>(() => record.Give(Kept(null), Day.AddDays(-1), AdviceChannel.Phone, Alex, Alex, At));
    }

    [Test]
    public void AGivenRecord_IsNotWrittenAndNotGivenAgain()
    {
        var record = Open(Of(Entry(portfolio: APortfolio)));
        record.StatusRefusal(AdviceRecordStatus.InPreparation, "saved").ShouldBeNull();
        record.StatusRefusal(AdviceRecordStatus.Given, "withdrawn")
            .ShouldBe(new AdviceRefusal("Status", "The advice record is in preparation and cannot be withdrawn."));
        Give(record, Kept(null));

        Should.Throw<DomainException>(() => record.Write(new AdviceRecordContent("Another"), References, 6, At))
            .Message.ShouldBe("The advice record is given and cannot be saved.");
        Should.Throw<DomainException>(() => Give(record, Kept(null)))
            .Message.ShouldBe("The advice record is given and cannot be given.");
        record.StatusRefusal(AdviceRecordStatus.InPreparation, "discarded")
            .ShouldBe(new AdviceRefusal("Status", "The advice record is given and cannot be discarded."));
        record.Title.ShouldBe(Title);
    }

    [Test]
    public void ADecision_IsALine_AndTheLastRecordedIsTheDecision()
    {
        var record = Given();

        record.Decide(AdviceOutcome.AcceptedInPart, Day, AdviceChannel.Phone, " Riley described the fall. ", " The first only. ", Alex, At.AddDays(1));
        record.Decide(AdviceOutcome.Accepted, Day.AddDays(3), AdviceChannel.InPerson, "Riley said it back.", " ", Tess, At.AddDays(4));

        record.DecisionsLatestFirst().Select(line => (line.Outcome, line.DecidedOn, line.Channel, line.Understanding, line.Note,
            line.RecordedByUserId, line.RecordedByName, line.RecordedAt, line.TenantId)).ShouldBe(
        [
            (AdviceOutcome.Accepted, Day.AddDays(3), AdviceChannel.InPerson, "Riley said it back.", null, 8, "Tess Admin", At.AddDays(4), TenantId),
            (AdviceOutcome.AcceptedInPart, Day, AdviceChannel.Phone, "Riley described the fall.", "The first only.", AdviserId,
                "Alex Adviser", At.AddDays(1), TenantId)
        ]);
        record.Status.ShouldBe(AdviceRecordStatus.Given);
        record.DomainEvents.Count.ShouldBe(1, "the one of the give");
    }

    [Test]
    public void ADecision_IsRefused_BeforeTheGivenDay_AndWithoutItsTexts()
    {
        var record = Given();

        record.DecisionRefusal(Day).ShouldBeNull();
        record.DecisionRefusal(Day.AddDays(-1)).ShouldBe(new AdviceRefusal("DecidedOn", AdviceDecision.DecidedOnMessage));
        Refused(AdviceOutcome.Accepted, null, null).ShouldBe(AdviceDecision.UnderstandingMessage);
        Refused(AdviceOutcome.Accepted, new string('x', 2001), null).ShouldBe(AdviceDecision.UnderstandingMessage);
        Refused(AdviceOutcome.AcceptedInPart, "Said it back.", " ").ShouldBe(AdviceDecision.NoteMessage);
        Refused(AdviceOutcome.Declined, "Said it back.", new string('x', 2001)).ShouldBe(AdviceDecision.NoteMessage);
        Refused(AdviceOutcome.Accepted, "Said it back.", null, Day.AddDays(-1)).ShouldBe(AdviceDecision.DecidedOnMessage);
        record.Decisions.ShouldBeEmpty();

        string Refused(AdviceOutcome outcome, string? understanding, string? note, DateOnly? day = null) =>
            Should.Throw<DomainException>(() =>
                record.Decide(outcome, day ?? Day, AdviceChannel.Phone, understanding, note, Alex, At)).Message;
    }

    [Test]
    public void ARecordInPreparation_TakesNoDecision() =>
        Should.Throw<DomainException>(() => Open(Of(Entry(portfolio: APortfolio)))
                .Decide(AdviceOutcome.Accepted, Day, AdviceChannel.Phone, "Said it back.", null, Alex, At))
            .Message.ShouldBe("The advice record is in preparation and cannot be decided on.");

    [Test]
    public void AWithdrawal_KeepsEverything_AndIsNotTakenBack()
    {
        var record = Given();
        record.Decide(AdviceOutcome.Declined, Day, AdviceChannel.Phone, "Said it back.", null, Alex, At);

        record.Withdraw(Tess, At.AddDays(2), "  Given under the wrong customer. ");

        record.Status.ShouldBe(AdviceRecordStatus.Withdrawn);
        (record.WithdrawnByUserId, record.WithdrawnByName, record.WithdrawnAt, record.WithdrawalNote)
            .ShouldBe((8, "Tess Admin", At.AddDays(2), "Given under the wrong customer."));
        (record.GivenOn, record.NetWorthJson, record.Decisions.Count, record.Recommendations.Count).ShouldBe((Day, "{net}", 1, 1));
        record.DomainEvents.Count.ShouldBe(1, "the one of the give");
        Should.Throw<DomainException>(() => record.Withdraw(Tess, At, "Again."))
            .Message.ShouldBe("The advice record is withdrawn and cannot be withdrawn.");
        Should.Throw<DomainException>(() =>
                record.Decide(AdviceOutcome.Accepted, Day, AdviceChannel.Phone, "Said it back.", null, Alex, At))
            .Message.ShouldBe("The advice record is withdrawn and cannot be decided on.");
        Should.Throw<DomainException>(() => record.Write(new AdviceRecordContent("Another"), References, 6, At));
    }

    [Test]
    public void AWithdrawal_NeedsAGivenRecord_AndANote()
    {
        Should.Throw<DomainException>(() => Open(Of(Entry(portfolio: APortfolio))).Withdraw(Tess, At, "A mistake."))
            .Message.ShouldBe("The advice record is in preparation and cannot be withdrawn.");
        var record = Given();
        foreach (var note in new[] { null, " ", new string('x', 1001) })
        {
            Should.Throw<DomainException>(() => record.Withdraw(Tess, At, note)).Message.ShouldBe(AdviceRecord.WithdrawalNoteMessage);
        }

        record.Status.ShouldBe(AdviceRecordStatus.Given);
        record.WithdrawnAt.ShouldBeNull();
    }

    private static AdviceRecord Given()
    {
        var record = Open(Of(Entry(portfolio: APortfolio)));
        Give(record, Kept(null));
        return record;
    }

    private static void Give(AdviceRecord record, AdviceBasis basis) => record.Give(basis, Day, AdviceChannel.InPerson, Alex, Alex, At);

    /// <summary>What a give is handed: the basis with the JSON it keeps, and the other portfolio with no profile stated.</summary>
    private static AdviceBasis Kept(int? held)
    {
        var basis = Basis(held);
        return new AdviceBasis
        {
            FactFindVersionId = basis.FactFindVersionId,
            Goals = basis.Goals,
            Profile = basis.Profile,
            Accounts = basis.Accounts,
            Portfolios = new Dictionary<int, AdvicePortfolio>
            {
                [PortfolioId] = new("Growth 80/20", true, SuitedProfileMatch.Named, "{growth}"),
                [OtherPortfolioId] = new("Balanced model", true, SuitedProfileMatch.NotStated, "{balanced}")
            },
            NetWorthJson = "{net}",
            Disclosure = StageState.Incomplete,
            DisclosureOnTheDay = StageState.Complete
        };
    }
}
