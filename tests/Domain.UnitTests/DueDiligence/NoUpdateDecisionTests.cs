using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R25 to R29: a no-update decision of one person, the reasons it closes, the match it
/// does not close, and the last review of a record.</summary>
public class NoUpdateDecisionTests
{
    private const int Tenant = 1;
    private const int Record = 10;
    private const int Approved = 20;

    private static readonly DateTimeOffset At = new(2028, 12, 18, 1, 10, 0, TimeSpan.Zero);
    private static readonly DueDiligenceActor Riley = new(8, "Riley Admin");

    private static DueDiligenceReviewReason Scheduled() =>
        DueDiligenceReviewReason.RaiseScheduledReview(Tenant, Record, Approved, new DateOnly(2028, 12, 17), At.AddDays(-1));

    private static DueDiligenceReviewReason Match() =>
        DueDiligenceReviewReason.RaiseScreeningMatch(Tenant, Record, Approved, 41, At.AddDays(-1));

    private static NoUpdateDecision Decide(string? note, params (DueDiligenceReviewReason Reason, bool MatchStands)[] reasons) =>
        NoUpdateDecision.Decide(Tenant, Record, Approved, Riley, note, At, reasons);

    [Test]
    public void ADecision_KeepsThePerson_TheTime_TheNote_AndTheApprovedSubmission_AndClosesItsReasons()
    {
        var scheduled = Scheduled();
        var byHand = DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Riley, "Raised.", At.AddDays(-1));

        var decision = Decide("  Particulars confirmed; rating stays.  ", (scheduled, false), (byHand, false));

        decision.PublicId.ShouldNotBe(Guid.Empty);
        (decision.TenantId, decision.RecordId, decision.SubmissionId).ShouldBe((Tenant, Record, Approved));
        (decision.DecidedByUserId, decision.DecidedByName, decision.DecidedAt).ShouldBe((8, "Riley Admin", At));
        decision.Note.ShouldBe("Particulars confirmed; rating stays.");
        foreach (var reason in new[] { scheduled, byHand })
        {
            reason.Status.ShouldBe(ReviewReasonStatus.Closed);
            reason.ClosedHow.ShouldBe(ReviewClosedHow.NoUpdate);
            reason.ClosedByDecision.ShouldBeSameAs(decision);
            reason.ClosedBySubmissionId.ShouldBeNull();
            (reason.ClosedByUserId, reason.ClosedByName, reason.ClosedAt).ShouldBe((8, "Riley Admin", At));
        }
    }

    [Test]
    public void ADecisionWithNoReason_IsRefused()
    {
        Should.Throw<DomainException>(() => Decide("Note.")).Message.ShouldBe(NoUpdateDecision.ReasonsMessage);
    }

    [Test]
    public void ADecisionThatNamesAClosedReason_IsRefused_AndClosesNothing()
    {
        var closed = Scheduled();
        closed.CloseByApproval(77, Riley, At);
        var open = DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Riley, "Raised.", At);

        Should.Throw<DomainException>(() => Decide("Note.", (open, false), (closed, false)))
            .Message.ShouldBe(NoUpdateDecision.ReasonsMessage);
        open.Status.ShouldBe(ReviewReasonStatus.Open);
    }

    [Test]
    public void ADecisionThatNamesAReasonOfAnotherRecord_IsRefused()
    {
        var other = DueDiligenceReviewReason.RaiseScheduledReview(Tenant, 11, 21, new DateOnly(2028, 12, 17), At);

        Should.Throw<DomainException>(() => Decide("Note.", (other, false))).Message.ShouldBe(NoUpdateDecision.ReasonsMessage);
    }

    [Test]
    public void AMatchThatStands_IsRefused_AndNothingIsClosed()
    {
        var scheduled = Scheduled();
        var match = Match();

        Should.Throw<DomainException>(() => Decide("Note.", (scheduled, false), (match, true)))
            .Message.ShouldBe(NoUpdateDecision.MatchStandsMessage);
        scheduled.Status.ShouldBe(ReviewReasonStatus.Open);
        match.Status.ShouldBe(ReviewReasonStatus.Open);
    }

    [Test]
    public void AMatchThatWasTakenBack_IsClosed()
    {
        var match = Match();

        Decide("The hit was reopened and dismissed.", (match, false));

        match.Status.ShouldBe(ReviewReasonStatus.Closed);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void ADecisionWithoutANote_IsRefused(string? note)
    {
        Should.Throw<DomainException>(() => Decide(note, (Scheduled(), false))).Message.ShouldBe(DueDiligenceRecord.NoteMessage);
    }

    [Test]
    public void TheLastReview_IsTheApproval_WithNoDecision()
    {
        DueDiligenceRecord.LastReviewedAt(At, null).ShouldBe(At);
    }

    [Test]
    public void TheLastReview_IsTheLaterOfTheApprovalAndTheLatestDecision()
    {
        DueDiligenceRecord.LastReviewedAt(At, At.AddDays(3)).ShouldBe(At.AddDays(3));
        DueDiligenceRecord.LastReviewedAt(At.AddDays(3), At).ShouldBe(At.AddDays(3));
    }
}
