using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R4 to R6, R10 to R16, R24: a review reason of an approved record, its kind, its fact key
/// and its detail, and how it is closed.</summary>
public class DueDiligenceReviewReasonTests
{
    private const int Tenant = 1;
    private const int Record = 10;
    private const int Approved = 20;

    private static readonly DateTimeOffset At = new(2027, 5, 3, 16, 0, 4, TimeSpan.Zero);
    private static readonly DueDiligenceActor Adviser = new(5, "Adviser A");
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    private static void ShouldBeRaisedByTheCheck(DueDiligenceReviewReason reason, ReviewReasonKind kind, string key)
    {
        reason.TenantId.ShouldBe(Tenant);
        reason.RecordId.ShouldBe(Record);
        reason.SubmissionId.ShouldBe(Approved);
        reason.Kind.ShouldBe(kind);
        reason.FactKey.ShouldBe(key);
        reason.RaisedAt.ShouldBe(At);
        reason.RaisedByUserId.ShouldBeNull();
        reason.RaisedByName.ShouldBeNull();
        reason.Note.ShouldBeNull();
        reason.Status.ShouldBe(ReviewReasonStatus.Open);
        reason.ClosedHow.ShouldBeNull();
        reason.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void AReasonOfAnAlert_KeepsTheAlert_AsItsKeyAndDetail_AndNamesNoPerson()
    {
        var reason = DueDiligenceReviewReason.RaiseForAlert(Tenant, Record, Approved, 77, At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.MonitoringAlert, "77");
        reason.AlertId.ShouldBe(77);
        reason.DueOn.ShouldBeNull();
        reason.HitId.ShouldBeNull();
    }

    [Test]
    public void AScheduledReview_KeepsTheDay_AsItsKeyAndDetail()
    {
        var reason = DueDiligenceReviewReason.RaiseScheduledReview(Tenant, Record, Approved, new DateOnly(2028, 12, 17), At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.ScheduledReview, "2028-12-17");
        reason.DueOn.ShouldBe(new DateOnly(2028, 12, 17));
    }

    [Test]
    public void AChangedTaxResidency_KeepsFromAndTo_AndIsKeyedByTheApprovedNumberAndTheResidencyNow()
    {
        var reason = DueDiligenceReviewReason.RaiseTaxResidencyChanged(
            Tenant, Record, Approved, 2, TaxResidency.NewZealand, TaxResidency.Overseas, At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.TaxResidencyChanged, "2:Overseas");
        reason.ResidencyFrom.ShouldBe(TaxResidency.NewZealand);
        reason.ResidencyTo.ShouldBe(TaxResidency.Overseas);
    }

    [Test]
    public void AChangedTaxResidency_ToTheSameResidency_IsRefused()
    {
        Should.Throw<DomainException>(() => DueDiligenceReviewReason.RaiseTaxResidencyChanged(
            Tenant, Record, Approved, 2, TaxResidency.Overseas, TaxResidency.Overseas, At));
    }

    [Test]
    public void ABankAccountInAnotherName_IsKeyedByTheAccount()
    {
        var reason = DueDiligenceReviewReason.RaiseBankAccountName(Tenant, Record, Approved, 31, At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.BankAccountName, "31");
        reason.NominatedBankAccountId.ShouldBe(31);
    }

    [Test]
    public void AScreeningMatch_IsKeyedByTheHit()
    {
        var reason = DueDiligenceReviewReason.RaiseScreeningMatch(Tenant, Record, Approved, 41, At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.ScreeningMatch, "41");
        reason.HitId.ShouldBe(41);
    }

    [Test]
    public void WithdrawnEvidence_IsKeyedByTheVerification()
    {
        var reason = DueDiligenceReviewReason.RaiseEvidenceWithdrawn(Tenant, Record, Approved, 51, At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.EvidenceWithdrawn, "51");
        reason.VerificationId.ShouldBe(51);
    }

    [Test]
    public void AnEndedReliance_NamesTheVerificationAndTheArrangement_AndIsKeyedByTheVerification()
    {
        var reason = DueDiligenceReviewReason.RaiseRelianceEnded(Tenant, Record, Approved, 51, 61, At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.RelianceEnded, "51");
        reason.VerificationId.ShouldBe(51);
        reason.RelianceArrangementId.ShouldBe(61);
    }

    [Test]
    public void ARatingNotOnTheList_KeepsTheName_AndIsKeyedByTheApprovedNumber()
    {
        var reason = DueDiligenceReviewReason.RaiseRiskRatingNotOnList(Tenant, Record, Approved, 3, "Elevated", At);

        ShouldBeRaisedByTheCheck(reason, ReviewReasonKind.RiskRatingNotOnList, "3");
        reason.RiskRatingName.ShouldBe("Elevated");
    }

    [Test]
    public void AReasonAPersonRaises_KeepsThePerson_TheNoteTrimmed_AndNoKey()
    {
        var reason = DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Adviser, "  The customer sold their business. ", At);

        reason.Kind.ShouldBe(ReviewReasonKind.RaisedByPerson);
        reason.FactKey.ShouldBeNull();
        reason.RaisedByUserId.ShouldBe(5);
        reason.RaisedByName.ShouldBe("Adviser A");
        reason.Note.ShouldBe("The customer sold their business.");
        reason.Status.ShouldBe(ReviewReasonStatus.Open);
        reason.SubmissionId.ShouldBe(Approved);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AReasonAPersonRaises_WithoutANote_IsRefused(string? note)
    {
        Should.Throw<DomainException>(() => DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Adviser, note, At))
            .Message.ShouldBe(DueDiligenceRecord.NoteMessage);
    }

    [Test]
    public void AReasonAPersonRaises_TakesANoteOf1000_AndRefusesOneOf1001()
    {
        DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Adviser, new string('a', 1000), At)
            .Note!.Length.ShouldBe(1000);
        Should.Throw<DomainException>(() =>
            DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Adviser, new string('a', 1001), At));
    }

    [Test]
    public void AnApproval_ClosesTheReason_WithTheSubmission_ThePerson_AndTheTime()
    {
        var reason = DueDiligenceReviewReason.RaiseByPerson(Tenant, Record, Approved, Adviser, "Note.", At);

        reason.CloseByApproval(77, Taylor, At.AddDays(2));

        reason.Status.ShouldBe(ReviewReasonStatus.Closed);
        reason.ClosedHow.ShouldBe(ReviewClosedHow.Approval);
        reason.ClosedBySubmissionId.ShouldBe(77);
        reason.ClosedByUserId.ShouldBe(8);
        reason.ClosedByName.ShouldBe("Taylor Admin");
        reason.ClosedAt.ShouldBe(At.AddDays(2));
        reason.ClosedByDecision.ShouldBeNull();
    }

    [Test]
    public void AClosedReason_IsNotClosedAgain()
    {
        var reason = DueDiligenceReviewReason.RaiseScheduledReview(Tenant, Record, Approved, new DateOnly(2028, 12, 17), At);
        reason.CloseByApproval(77, Taylor, At);

        Should.Throw<DomainException>(() => reason.CloseByApproval(78, Taylor, At));
        reason.ClosedBySubmissionId.ShouldBe(77);
    }
}
