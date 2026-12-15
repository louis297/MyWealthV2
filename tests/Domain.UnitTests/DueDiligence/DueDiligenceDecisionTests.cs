using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-decision R4 to R21: the statuses of a submission and of a record, and the actions on it.</summary>
public class DueDiligenceDecisionTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);
    private static readonly DueDiligenceActor Adviser = new(5, "Alex Adviser");
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");
    private static readonly DueDiligenceActor Tia = new(9, "Tia Admin");
    private static readonly RiskRating Low = new("Low", RiskBand.Low);

    [Test]
    public void ANewRecord_IsInPreparation_WithNoChange_AndItsTime()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        record.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        record.ChangeStatus.ShouldBeNull();
        record.StatusAt.ShouldBe(At);
        record.CurrentSubmission.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        record.ApprovedSubmission.ShouldBeNull();
    }

    [Test]
    public void IsReady_NeedsNothingMissing_AndNothingUnverified()
    {
        var empty = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        empty.IsReady(anythingUnverified: false).ShouldBeFalse();

        var complete = Complete();
        complete.IsReady(anythingUnverified: false).ShouldBeTrue();
        complete.IsReady(anythingUnverified: true).ShouldBeFalse();
    }

    [Test]
    public void Submit_KeepsWhoWhenAndWhatItRestsOn_AndTheRecordIsSubmitted()
    {
        var record = Complete();
        var later = At.AddHours(1);

        record.Submit(Adviser, later, anythingUnverified: false, [31, 32, 31]);

        var submission = record.CurrentSubmission;
        submission.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
        submission.SubmittedByUserId.ShouldBe(5);
        submission.SubmittedByName.ShouldBe("Alex Adviser");
        submission.SubmittedAt.ShouldBe(later);
        submission.RestsOn.Select(row => row.VerificationId).ShouldBe([31, 32]);
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
        record.ChangeStatus.ShouldBeNull();
        record.StatusAt.ShouldBe(later);
    }

    [Test]
    public void Submit_ARecordThatIsNotReady_IsRefused_AndChangesNothing()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);

        Should.Throw<DomainException>(() => record.Submit(Adviser, At, false, []));
        Should.Throw<DomainException>(() => Complete().Submit(Adviser, At, true, []));

        record.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }

    [Test]
    public void Submit_Twice_IsRefusedAtTheStatus()
    {
        var record = Submitted();

        Should.Throw<DueDiligenceStatusException>(() => record.Submit(Adviser, At, false, []))
            .Message.ShouldBe("The record is submitted and cannot be submitted.");
    }

    [Test]
    public void Prepare_WhileSubmitted_IsRefused()
    {
        var record = Submitted();

        Should.Throw<DueDiligenceStatusException>(() => record.Prepare(
                HolderKind.Individual, Jordan(), DueDiligenceRelationship.Create("Savings.", null, null, null), 5, At))
            .Message.ShouldBe(DueDiligenceRecord.SubmittedWriteMessage);
        record.WriteRefusal().ShouldBe(DueDiligenceRecord.SubmittedWriteMessage);
        record.EvidenceRefusal().ShouldBe(DueDiligenceRecord.SubmittedEvidenceMessage);
    }

    [Test]
    public void Prepare_WhenApprovedOrDeclined_IsRefused_WithTheWordOfTheStatus()
    {
        var approved = Approved();
        var declined = Submitted();
        declined.Decline(Taylor, At, "No.", Adviser);

        Should.Throw<DueDiligenceStatusException>(() => approved.Prepare(
                HolderKind.Individual, Jordan(), DueDiligenceRelationship.Create("Savings.", null, null, null), 5, At))
            .Message.ShouldBe("The record is approved. Start a new submission to change it.");
        declined.WriteRefusal().ShouldBe("The record is declined. Start a new submission to change it.");
        approved.EvidenceRefusal().ShouldBeNull();
        Complete().WriteRefusal().ShouldBeNull();
    }

    [Test]
    public void Return_PutsItBackInPreparation_KeepsTheReturn_AndClearsTheSubmitAndWhatItRestedOn()
    {
        var record = Submitted();
        var later = At.AddHours(2);

        record.Return(Taylor, later, "  Please add the second address line. ");

        var submission = record.CurrentSubmission;
        submission.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        submission.ReturnedByUserId.ShouldBe(8);
        submission.ReturnedByName.ShouldBe("Taylor Admin");
        submission.ReturnedAt.ShouldBe(later);
        submission.ReturnNote.ShouldBe("Please add the second address line.");
        submission.SubmittedByUserId.ShouldBeNull();
        submission.SubmittedByName.ShouldBeNull();
        submission.SubmittedAt.ShouldBeNull();
        submission.RestsOn.ShouldBeEmpty();
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        record.StatusAt.ShouldBe(later);
        record.WriteRefusal().ShouldBeNull();
    }

    [Test]
    public void Return_BySubmitter_IsAllowed()
    {
        var record = Submitted();

        record.Return(Adviser, At, "Taking it back.");

        record.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void Return_WithoutANote_IsRefused(string? note)
    {
        Should.Throw<DomainException>(() => Submitted().Return(Taylor, At, note));
    }

    [Test]
    public void Return_InPreparation_IsRefusedAtTheStatus()
    {
        Should.Throw<DueDiligenceStatusException>(() => Complete().Return(Taylor, At, "Note."))
            .Message.ShouldBe("The record is in preparation and cannot be returned.");
    }

    [Test]
    public void Approve_KeepsTheDecision_TheRating_TheAdviser_AndTheRecordIsApproved()
    {
        var record = Submitted();
        var later = At.AddDays(1);

        record.Approve(Taylor, later, DueDiligenceLevel.Standard, Low, " NZ resident, salary earner. ", " Fine. ", Adviser);

        var submission = record.CurrentSubmission;
        submission.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        submission.DecidedByUserId.ShouldBe(8);
        submission.DecidedByName.ShouldBe("Taylor Admin");
        submission.DecidedAt.ShouldBe(later);
        submission.DecisionNote.ShouldBe("Fine.");
        submission.Level.ShouldBe(DueDiligenceLevel.Standard);
        submission.RiskRating.ShouldBe(Low);
        submission.RiskRatingReason.ShouldBe("NZ resident, salary earner.");
        submission.AdviserUserId.ShouldBe(5);
        submission.AdviserName.ShouldBe("Alex Adviser");
        submission.SubmittedByName.ShouldBe("Alex Adviser");
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        record.ChangeStatus.ShouldBeNull();
        record.StatusAt.ShouldBe(later);
        record.ApprovedSubmission.ShouldBeSameAs(submission);
    }

    [Test]
    public void Approve_WithoutANote_KeepsNone()
    {
        var record = Submitted();

        record.Approve(Taylor, At, DueDiligenceLevel.Standard, Low, "Reason.", null, Adviser);

        record.CurrentSubmission.DecisionNote.ShouldBeNull();
    }

    [Test]
    public void Approve_OrDecline_ByTheSubmitter_IsRefused()
    {
        var record = Submitted(by: Taylor);

        Should.Throw<DueDiligenceStatusException>(() =>
                record.Approve(Taylor, At, DueDiligenceLevel.Standard, Low, "Reason.", null, Adviser))
            .Message.ShouldBe(DueDiligenceRecord.FourEyesMessage);
        Should.Throw<DueDiligenceStatusException>(() => record.Decline(Taylor, At, "No.", Adviser))
            .Message.ShouldBe(DueDiligenceRecord.FourEyesMessage);
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
    }

    [Test]
    public void Approve_ByAnotherTenantAdmin_OfATenantAdminsSubmission_IsAllowed()
    {
        var record = Submitted(by: Taylor);

        record.Approve(Tia, At, DueDiligenceLevel.Standard, Low, "Reason.", null, Adviser);

        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void Approve_WithoutAReason_IsRefused(string? reason)
    {
        Should.Throw<DomainException>(() =>
            Submitted().Approve(Taylor, At, DueDiligenceLevel.Standard, Low, reason, null, Adviser));
    }

    [Test]
    public void Approve_WithAnUnknownLevel_IsRefused()
    {
        Should.Throw<DomainException>(() =>
            Submitted().Approve(Taylor, At, (DueDiligenceLevel)2, Low, "Reason.", null, Adviser));
    }

    [Test]
    public void Approve_InPreparation_IsRefusedAtTheStatus()
    {
        Should.Throw<DueDiligenceStatusException>(() =>
                Complete().Approve(Taylor, At, DueDiligenceLevel.Standard, Low, "Reason.", null, Adviser))
            .Message.ShouldBe("The record is in preparation and cannot be approved.");
    }

    [Test]
    public void Decline_KeepsTheNote_NoLevelOrRating_AndTheRecordIsDeclined()
    {
        var record = Submitted();

        record.Decline(Taylor, At, " Source of funds not shown. ", Adviser);

        var submission = record.CurrentSubmission;
        submission.Status.ShouldBe(DueDiligenceSubmissionStatus.Declined);
        submission.DecisionNote.ShouldBe("Source of funds not shown.");
        submission.DecidedByName.ShouldBe("Taylor Admin");
        submission.AdviserName.ShouldBe("Alex Adviser");
        submission.Level.ShouldBeNull();
        submission.RiskRating.ShouldBeNull();
        submission.RiskRatingReason.ShouldBeNull();
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Declined);
        record.ApprovedSubmission.ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase("")]
    public void Decline_WithoutANote_IsRefused(string? note)
    {
        Should.Throw<DomainException>(() => Submitted().Decline(Taylor, At, note, Adviser));
    }

    [Test]
    public void Start_AfterAnApproval_CopiesTheContent_TakesTheNextNumber_AndTheChangeIsInPreparation()
    {
        var record = Approved();
        var later = At.AddDays(40);

        var next = record.StartSubmission(Adviser, later);

        next.Number.ShouldBe(2);
        next.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        next.ParticularsOf(record.CustomerParty).ShouldBe(Jordan());
        next.Relationship.ShouldBe(record.ApprovedSubmission!.Relationship);
        next.UpdatedByUserId.ShouldBe(5);
        next.UpdatedAt.ShouldBe(later);
        record.CurrentSubmission.ShouldBeSameAs(next);
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        record.ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        record.StatusAt.ShouldBe(later);
        record.WriteRefusal().ShouldBeNull();
    }

    [Test]
    public void Start_AfterADecline_IsInPreparation_WithNoChange()
    {
        var record = Submitted();
        record.Decline(Taylor, At, "No.", Adviser);

        record.StartSubmission(Adviser, At);

        record.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        record.ChangeStatus.ShouldBeNull();
    }

    [Test]
    public void Start_WhileASubmissionIsOpen_IsRefused()
    {
        Should.Throw<DueDiligenceStatusException>(() => Complete().StartSubmission(Adviser, At))
            .Message.ShouldBe(DueDiligenceRecord.StartMessage);
        Should.Throw<DueDiligenceStatusException>(() => Submitted().StartSubmission(Adviser, At))
            .Message.ShouldBe(DueDiligenceRecord.StartMessage);
    }

    [Test]
    public void AChange_GoesThroughItsStates_AndASecondApproval_KeepsTheFirst()
    {
        var record = Approved();
        var first = record.ApprovedSubmission!;
        record.StartSubmission(Adviser, At);
        var lee = PersonParticulars.Create(
            "Jordan", "Mere", "Lee-Tane", new DateOnly(1984, 3, 17), Address.Create(["12 Example Street"], "NZ"), Today);
        record.Prepare(HolderKind.Individual, lee, first.Relationship, 5, At);

        record.Submit(Adviser, At.AddDays(1), false, [40]);
        record.ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        record.ApprovedSubmission.ShouldBeSameAs(first);

        record.Approve(Tia, At.AddDays(2), DueDiligenceLevel.Standard, new RiskRating("Medium", RiskBand.Medium), "Unchanged.", null, Adviser);

        record.ChangeStatus.ShouldBeNull();
        record.ApprovedSubmission!.Number.ShouldBe(2);
        first.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        first.ParticularsOf(record.CustomerParty).FamilyName.ShouldBe("Lee");
        first.RiskRating.ShouldBe(Low);
        first.DecidedByName.ShouldBe("Taylor Admin");
    }

    [Test]
    public void ADeclineOfAChange_LeavesTheApprovalStanding()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);
        record.Submit(Adviser, At, false, []);

        record.Decline(Taylor, At.AddDays(3), "Not needed.", Adviser);

        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        record.ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.Declined);
        record.ApprovedSubmission!.Number.ShouldBe(1);
        record.CurrentSubmission.Number.ShouldBe(2);
    }

    [Test]
    public void Discard_ClearsTheContent_FallsBackToTheSubmissionBefore_AndKeepsWhoAndWhen()
    {
        var record = Approved();
        var next = record.StartSubmission(Adviser, At);
        var later = At.AddDays(5);

        record.Discard(Adviser, later);

        next.Status.ShouldBe(DueDiligenceSubmissionStatus.Discarded);
        next.DiscardedByUserId.ShouldBe(5);
        next.DiscardedAt.ShouldBe(later);
        next.ParticularsOf(record.CustomerParty).ShouldBe(PersonParticulars.Empty);
        next.Relationship.ShouldBe(DueDiligenceRelationship.Empty);
        record.CurrentSubmission.Number.ShouldBe(1);
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        record.ChangeStatus.ShouldBeNull();
        record.StatusAt.ShouldBe(later);
        record.Submissions.Count.ShouldBe(2);
    }

    [Test]
    public void Discard_OfTheFirstSubmission_IsRefused()
    {
        Should.Throw<DueDiligenceStatusException>(() => Complete().Discard(Adviser, At))
            .Message.ShouldBe(DueDiligenceRecord.DiscardFirstMessage);
    }

    [Test]
    public void Discard_OfASubmittedChange_IsRefusedAtTheStatus()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);
        record.Submit(Adviser, At, false, []);

        Should.Throw<DueDiligenceStatusException>(() => record.Discard(Adviser, At))
            .Message.ShouldBe("The record is submitted and cannot be discarded.");
    }

    [Test]
    public void ANumber_IsNeverUsedAgain_AfterADiscard()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);
        record.Discard(Adviser, At);

        record.StartSubmission(Adviser, At).Number.ShouldBe(3);
    }

    [Test]
    public void ARenameOfAPerson_AfterADecision_LeavesTheKeptNames()
    {
        var record = Approved();
        var renamed = Adviser with { Name = "Alex Renamed" };

        record.StartSubmission(renamed, At);

        record.ApprovedSubmission!.SubmittedByName.ShouldBe("Alex Adviser");
        record.ApprovedSubmission.AdviserName.ShouldBe("Alex Adviser");
    }

    [Test]
    public void ASubmit_KeepsTheOpenReasonsItAnswers_EachOnce()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);

        record.Submit(Adviser, At, false, [31], [61, 62, 61]);

        record.CurrentSubmission.Answers.Select(row => row.ReasonId).ShouldBe([61, 62]);
    }

    [Test]
    public void AFirstSubmit_AnswersNothing()
    {
        Submitted().CurrentSubmission.Answers.ShouldBeEmpty();
    }

    [Test]
    public void AReturn_ClearsTheReasonsTheSubmissionAnswered()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);
        record.Submit(Adviser, At, false, [31], [61]);

        record.Return(Taylor, At, "Please check the address.");

        record.CurrentSubmission.Answers.ShouldBeEmpty();
    }

    [Test]
    public void AnApproval_ReturnsTheReasonsItsSubmissionAnswers_ToClose()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);
        record.Submit(Adviser, At, false, [31], [61, 62]);

        var toClose = record.Approve(Taylor, At, DueDiligenceLevel.Standard, Low, "Reason.", null, Adviser);

        toClose.ShouldBe([61, 62]);
    }

    [Test]
    public void ADecline_KeepsWhatTheSubmissionAnswered()
    {
        var record = Approved();
        record.StartSubmission(Adviser, At);
        record.Submit(Adviser, At, false, [31], [61]);

        record.Decline(Taylor, At, "Not shown.", Adviser);

        record.Submissions.Single(submission => submission.Number == 2).Answers.Select(row => row.ReasonId).ShouldBe([61]);
    }

    private static DueDiligenceRecord Complete()
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(HolderKind.Individual, Jordan(), DueDiligenceRelationship.Create("Savings.", "Salary.", null, null), 5, At);
        return record;
    }

    private static DueDiligenceRecord Submitted(DueDiligenceActor? by = null)
    {
        var record = Complete();
        record.Submit(by ?? Adviser, At, false, [31]);
        return record;
    }

    private static DueDiligenceRecord Approved()
    {
        var record = Submitted();
        record.Approve(Taylor, At, DueDiligenceLevel.Standard, Low, "Reason.", null, Adviser);
        return record;
    }

    private static PersonParticulars Jordan() => PersonParticulars.Create(
        "Jordan", "Mere", "Lee", new DateOnly(1984, 3, 17),
        Address.Create(["12 Example Street", "Kelburn", "Wellington 6012"], "NZ"), Today);
}
