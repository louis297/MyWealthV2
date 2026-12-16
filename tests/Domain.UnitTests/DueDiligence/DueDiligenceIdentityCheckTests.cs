using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R9 to R15, R18 to R21: an identity check, what it keeps, its statuses and
/// whether it is of the particulars.</summary>
public class DueDiligenceIdentityCheckTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 16, 2, 10, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DueDiligenceActor Alex = new(7, "Alex Adviser");
    private static readonly DueDiligenceActor Taylor = new(8, "Taylor Admin");

    private static readonly IdentityCheckConsent Consent = new(Today, "Signed application form, section 4.");

    private static PersonParticulars Casey(
        string? firstName = "Casey",
        string? middleNames = null,
        string? familyName = "Ngata",
        DateOnly? dateOfBirth = null) =>
        PersonParticulars.Create(firstName, middleNames, familyName, dateOfBirth ?? new DateOnly(1992, 11, 3), null, Today);

    private static DueDiligenceIdentityCheck Ask(PersonParticulars? particulars = null, int? documentId = 9) =>
        DueDiligenceIdentityCheck.Ask(1, 2, 3, 4, particulars ?? Casey(), documentId, Consent, "simulator", "NZ", Alex, At);

    private static IdentityCheckFinding Finding(
        string source = "Sample passport register",
        IdentityCheckOutcome document = IdentityCheckOutcome.Matched) =>
        new(source, IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, document, null);

    [Test]
    public void ACheck_KeepsTheName_TheDateOfBirth_TheDocument_TheConsent_TheConnection_TheCountry_AndWhoAsked()
    {
        var check = Ask(Casey(middleNames: "Mere"));

        check.Status.ShouldBe(IdentityCheckStatus.Pending);
        check.Particulars.ShouldBe(new ScreenedParticulars("Casey", "Mere", "Ngata", new DateOnly(1992, 11, 3)));
        (check.TenantId, check.RecordId, check.PartyId, check.SubmissionId).ShouldBe((1, 2, 3, 4));
        check.DocumentId.ShouldBe(9);
        check.Consent.ShouldBe(Consent);
        (check.Connection, check.ProviderCountry).ShouldBe(("simulator", "NZ"));
        (check.RequestedByUserId, check.RequestedByName, check.RequestedAt).ShouldBe((7, "Alex Adviser", At));
        check.Attempts.ShouldBe(0);
        check.LastFailure.ShouldBeNull();
        check.AnsweredAt.ShouldBeNull();
        check.Results.ShouldBeEmpty();
        check.CancelledAt.ShouldBeNull();
        check.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void ACheckWithNoDocument_NamesNone()
    {
        Ask(documentId: null).DocumentId.ShouldBeNull();
    }

    [Test]
    public void APartyWithoutAFamilyName_OrADateOfBirth_IsNotChecked()
    {
        var noFamilyName = PersonParticulars.Create("Casey", null, null, new DateOnly(1992, 11, 3), null, Today);
        var noDateOfBirth = PersonParticulars.Create("Casey", null, "Ngata", null, null, Today);

        Should.Throw<DomainException>(() => Ask(noFamilyName)).Message.ShouldBe(DueDiligenceIdentityCheck.NoParticularsMessage);
        Should.Throw<DomainException>(() => Ask(noDateOfBirth)).Message.ShouldBe(DueDiligenceIdentityCheck.NoParticularsMessage);
    }

    [Test]
    public void AConsent_KeepsTheDay_AndHowTrimmed()
    {
        IdentityCheckConsent.Create(Today, "  Signed application form, section 4.  ", Today)
            .ShouldBe(new IdentityCheckConsent(Today, "Signed application form, section 4."));
    }

    [TestCase("1900-01-01")]
    [TestCase("2026-12-17")]
    public void AConsentDay_AtEachBound_IsKept(string day)
    {
        IdentityCheckConsent.Create(DateOnly.Parse(day), "Phone call.", Today).GivenOn.ShouldBe(DateOnly.Parse(day));
    }

    private static IEnumerable<TestCaseData> WrongConsents()
    {
        yield return new TestCaseData(null, "Phone call.").SetName("AConsentWithoutItsDay_IsRefused");
        yield return new TestCaseData("1899-12-31", "Phone call.").SetName("AConsentDayBefore1900_IsRefused");
        yield return new TestCaseData("2026-12-18", "Phone call.").SetName("AConsentDayTwoDaysAhead_IsRefused");
        yield return new TestCaseData("2026-12-16", null).SetName("AConsentWithoutHow_IsRefused");
        yield return new TestCaseData("2026-12-16", "   ").SetName("AConsentWithABlankHow_IsRefused");
        yield return new TestCaseData("2026-12-16", new string('h', 501)).SetName("AConsentWithHowOver500Characters_IsRefused");
    }

    [TestCaseSource(nameof(WrongConsents))]
    public void AWrongConsent_IsRefused(string? day, string? how)
    {
        Should.Throw<DomainException>(() => IdentityCheckConsent.Create(day is null ? null : DateOnly.Parse(day), how, Today))
            .Message.ShouldBe(IdentityCheckConsent.Message);
    }

    [Test]
    public void AnAttempt_AndAFailure_LeaveItPending()
    {
        var check = Ask();

        check.RecordAttempt(At.AddMinutes(1));
        check.Fail(IdentityCheckFailure.Unavailable);
        check.RecordAttempt(At.AddMinutes(2));

        check.Status.ShouldBe(IdentityCheckStatus.Pending);
        check.Attempts.ShouldBe(2);
        check.LastAttemptAt.ShouldBe(At.AddMinutes(2));
        check.LastFailure.ShouldBe(IdentityCheckFailure.Unavailable);
    }

    [Test]
    public void AnAnswer_KeepsTheReference_TheTime_AndTheResultsInTheirOrder()
    {
        var check = Ask();

        check.Answer("IC7", [Finding("Sample passport register"), Finding("Sample credit file", IdentityCheckOutcome.NotChecked)], At.AddMinutes(1));

        check.Status.ShouldBe(IdentityCheckStatus.Answered);
        (check.Reference, check.AnsweredAt).ShouldBe(("IC7", (DateTimeOffset?)At.AddMinutes(1)));
        check.Results.Select(result => (result.Position, result.Finding)).ShouldBe([
            (0, Finding("Sample passport register")),
            (1, Finding("Sample credit file", IdentityCheckOutcome.NotChecked))
        ]);
    }

    [Test]
    public void AnAnswerWithNoResult_IsAnAnswer()
    {
        var check = Ask();

        check.Answer("IC8", [], At);

        check.Status.ShouldBe(IdentityCheckStatus.Answered);
        check.Results.ShouldBeEmpty();
    }

    [Test]
    public void AnAnswerTwice_IsRefused()
    {
        var check = Ask();
        check.Answer("IC7", [], At);

        Should.Throw<DomainException>(() => check.Answer("IC7", [], At)).Message.ShouldBe(DueDiligenceIdentityCheck.NotPendingMessage);
    }

    private static IEnumerable<TestCaseData> WrongAnswers()
    {
        yield return new TestCaseData("", new List<IdentityCheckFinding>(), 9).SetName("AnAnswerWithoutAReference_IsRefused");
        yield return new TestCaseData(new string('r', 101), new List<IdentityCheckFinding>(), 9).SetName("AnAnswerWithAReferenceOver100_IsRefused");
        yield return new TestCaseData("IC7", Enumerable.Range(0, 11).Select(index => Finding($"Source {index}")).ToList(), 9)
            .SetName("AnAnswerWith11Results_IsRefused");
        yield return new TestCaseData("IC7", new List<IdentityCheckFinding> { Finding(), Finding() }, 9)
            .SetName("AnAnswerNamingASourceTwice_IsRefused");
        yield return new TestCaseData("IC7", new List<IdentityCheckFinding> { Finding() }, null)
            .SetName("AnAnswerWithADocumentResult_ForACheckWithNoDocument_IsRefused");
    }

    [TestCaseSource(nameof(WrongAnswers))]
    public void AWrongAnswer_IsRefused_AndChangesNothing(string reference, List<IdentityCheckFinding> results, int? documentId)
    {
        var check = Ask(documentId: documentId);

        Should.Throw<DomainException>(() => check.Answer(reference, results, At));

        check.Status.ShouldBe(IdentityCheckStatus.Pending);
        check.Results.ShouldBeEmpty();
    }

    [Test]
    public void TenResults_AreAnAnswer()
    {
        var check = Ask();

        check.Answer("IC7", Enumerable.Range(0, 10).Select(index => Finding($"Source {index}")).ToList(), At);

        check.Results.Count.ShouldBe(10);
    }

    [Test]
    public void ACancel_OfAPendingCheck_KeepsWhoAndWhen_AndKeepsItsAttempts()
    {
        var check = Ask();
        check.RecordAttempt(At);

        check.Cancel(Taylor, At.AddHours(1));

        check.Status.ShouldBe(IdentityCheckStatus.Cancelled);
        (check.CancelledByUserId, check.CancelledByName, check.CancelledAt).ShouldBe((8, "Taylor Admin", (DateTimeOffset?)At.AddHours(1)));
        check.Attempts.ShouldBe(1);
    }

    [Test]
    public void ACancel_OfAnAnsweredOrACancelledCheck_IsRefused()
    {
        var answered = Ask();
        answered.Answer("IC7", [], At);
        var cancelled = Ask();
        cancelled.Cancel(Taylor, At);

        Should.Throw<DomainException>(() => answered.Cancel(Taylor, At))
            .Message.ShouldBe("The identity check is Answered and cannot be cancelled.");
        Should.Throw<DomainException>(() => cancelled.Cancel(Taylor, At))
            .Message.ShouldBe("The identity check is Cancelled and cannot be cancelled.");
    }

    [Test]
    public void AnAnswer_AfterACancel_IsRefused_AndNoAttemptIsRecorded()
    {
        var check = Ask();
        check.Cancel(Taylor, At);

        Should.Throw<DomainException>(() => check.Answer("IC7", [], At));
        Should.Throw<DomainException>(() => check.RecordAttempt(At));
        check.Status.ShouldBe(IdentityCheckStatus.Cancelled);
    }

    [Test]
    public void IsOf_TheSameParticulars_IsTrue_AlsoWithAMiddleNameMissingOnBothSides()
    {
        Ask().IsOf(Casey()).ShouldBeTrue();
        Ask(Casey(middleNames: "Mere")).IsOf(Casey(middleNames: "Mere")).ShouldBeTrue();
    }

    private static IEnumerable<TestCaseData> OtherParticulars()
    {
        yield return new TestCaseData(Casey(firstName: "Kasey")).SetName("IsOf_AnotherFirstName_IsFalse");
        yield return new TestCaseData(Casey(middleNames: "Mere")).SetName("IsOf_AMiddleNameOnOneSide_IsFalse");
        yield return new TestCaseData(Casey(familyName: "Ngata-Rivers")).SetName("IsOf_AnotherFamilyName_IsFalse");
        yield return new TestCaseData(Casey(dateOfBirth: new DateOnly(1992, 3, 11))).SetName("IsOf_AnotherDateOfBirth_IsFalse");
        yield return new TestCaseData(Casey(firstName: "casey")).SetName("IsOf_AnotherCase_IsFalse");
    }

    [TestCaseSource(nameof(OtherParticulars))]
    public void IsOf_OtherParticulars_IsFalse(PersonParticulars now)
    {
        Ask().IsOf(now).ShouldBeFalse();
    }

    [Test]
    public void WaitsFor_ThePendingCheckOfTheSameDetails_AndNotAnotherDocumentOrAnAnsweredOne()
    {
        var pending = Ask(documentId: 9);
        var noDocument = Ask(documentId: null);
        var answered = Ask(documentId: 9);
        answered.Answer("IC7", [], At);

        pending.WaitsFor(Casey(), 9).ShouldBeTrue();
        pending.WaitsFor(Casey(), null).ShouldBeFalse();
        pending.WaitsFor(Casey(), 10).ShouldBeFalse();
        pending.WaitsFor(Casey(dateOfBirth: new DateOnly(1992, 3, 11)), 9).ShouldBeFalse();
        noDocument.WaitsFor(Casey(), null).ShouldBeTrue();
        answered.WaitsFor(Casey(), 9).ShouldBeFalse();
    }
}
