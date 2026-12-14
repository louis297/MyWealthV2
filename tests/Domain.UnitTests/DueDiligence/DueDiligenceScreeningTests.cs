using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R9, R10, R15, R16, R18 to R21: a screening, what it keeps and what it covers.</summary>
public class DueDiligenceScreeningTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DueDiligenceActor Taylor = new(7, "Taylor Admin");

    private static PersonParticulars Sam(
        string? firstName = "Sam",
        string? middleNames = null,
        string? familyName = "Rivers",
        DateOnly? dateOfBirth = null) =>
        PersonParticulars.Create(firstName, middleNames, familyName, dateOfBirth ?? new DateOnly(1990, 8, 12), null, Today);

    private static DueDiligenceScreening Request(PersonParticulars? particulars = null) =>
        DueDiligenceScreening.Request(1, 2, 3, 4, particulars ?? Sam(), ScreeningTrigger.Submission, "simulator", null, At);

    private static DueDiligenceScreening OwnSearch(PersonParticulars? particulars = null) =>
        DueDiligenceScreening.OwnSearch(
            1, 2, 3, 4, particulars ?? Sam(), "  A web search of the full name.  ", Today, Taylor, At);

    [Test]
    public void ARequest_KeepsTheNameAndTheDateOfBirth_AndWaits()
    {
        var screening = Request(Sam(middleNames: "Mere"));

        screening.Kind.ShouldBe(ScreeningKind.Provider);
        screening.Status.ShouldBe(ScreeningStatus.Pending);
        screening.Particulars.ShouldBe(new ScreenedParticulars("Sam", "Mere", "Rivers", new DateOnly(1990, 8, 12)));
        screening.SubmissionId.ShouldBe(4);
        screening.Trigger.ShouldBe(ScreeningTrigger.Submission);
        screening.Connection.ShouldBe("simulator");
        screening.RequestedAt.ShouldBe(At);
        screening.RequestedByUserId.ShouldBeNull();
        screening.Attempts.ShouldBe(0);
        screening.AnsweredAt.ShouldBeNull();
        screening.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void ARequestByAPerson_KeepsWhoAsked()
    {
        var screening = DueDiligenceScreening.Request(
            1, 2, 3, 4, Sam(), ScreeningTrigger.Request, "simulator", Taylor, At);

        (screening.RequestedByUserId, screening.RequestedByName).ShouldBe((7, "Taylor Admin"));
    }

    [Test]
    public void ARequestWithoutWhoAsked_AndASubmissionWithWho_AreRefused()
    {
        Should.Throw<DomainException>(() => DueDiligenceScreening.Request(
            1, 2, 3, 4, Sam(), ScreeningTrigger.Request, "simulator", null, At));
        Should.Throw<DomainException>(() => DueDiligenceScreening.Request(
            1, 2, 3, 4, Sam(), ScreeningTrigger.Repeat, "simulator", Taylor, At));
    }

    [Test]
    public void AnOwnSearch_IsAnsweredAtOnce_AndKeepsWhatWasSearchedTrimmed_AndWho()
    {
        var screening = OwnSearch();

        screening.Kind.ShouldBe(ScreeningKind.OwnSearch);
        screening.Status.ShouldBe(ScreeningStatus.Answered);
        screening.AnsweredAt.ShouldBe(At);
        screening.Searched.ShouldBe("A web search of the full name.");
        screening.SearchedOn.ShouldBe(Today);
        (screening.RequestedByUserId, screening.RequestedByName).ShouldBe((7, "Taylor Admin"));
        screening.Connection.ShouldBeNull();
        screening.Trigger.ShouldBeNull();
        screening.Reference.ShouldBeNull();
        screening.Particulars.ShouldBe(new ScreenedParticulars("Sam", null, "Rivers", new DateOnly(1990, 8, 12)));
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void AnOwnSearchWithoutWhatWasSearched_IsRefused(string? searched)
    {
        Should.Throw<DomainException>(() => DueDiligenceScreening.OwnSearch(1, 2, 3, 4, Sam(), searched, Today, Taylor, At))
            .Message.ShouldBe(DueDiligenceScreening.SearchedMessage);
        Should.Throw<DomainException>(() => DueDiligenceScreening.OwnSearch(
                1, 2, 3, 4, Sam(), new string('s', 1001), Today, Taylor, At))
            .Message.ShouldBe(DueDiligenceScreening.SearchedMessage);
    }

    [TestCase("1899-12-31")]
    [TestCase("2026-12-18")]
    public void AnOwnSearchOnADayOutsideItsBounds_IsRefused(string day)
    {
        Should.Throw<DomainException>(() => DueDiligenceScreening.OwnSearch(
                1, 2, 3, 4, Sam(), "Searched.", DateOnly.Parse(day), Taylor, At))
            .Message.ShouldBe(DueDiligenceScreening.SearchedOnMessage);
    }

    [Test]
    public void AnOwnSearchOnTheNextDay_IsTaken()
    {
        DueDiligenceScreening.OwnSearch(1, 2, 3, 4, Sam(), "Searched.", Today.AddDays(1), Taylor, At)
            .SearchedOn.ShouldBe(Today.AddDays(1));
    }

    [Test]
    public void APartyWithoutAFamilyNameOrADateOfBirth_IsNotScreened()
    {
        var noFamilyName = PersonParticulars.Create("Sam", null, null, new DateOnly(1990, 8, 12), null, Today);
        var noDateOfBirth = PersonParticulars.Create("Sam", null, "Rivers", null, null, Today);

        foreach (var particulars in new[] { noFamilyName, noDateOfBirth })
        {
            Should.Throw<DomainException>(() => Request(particulars)).Message.ShouldBe(DueDiligenceScreening.NoParticularsMessage);
            Should.Throw<DomainException>(() => OwnSearch(particulars)).Message.ShouldBe(DueDiligenceScreening.NoParticularsMessage);
        }
    }

    [Test]
    public void AnAttemptAndAFailure_AreKept_AndTheScreeningStillWaits()
    {
        var screening = Request();

        screening.RecordAttempt(At.AddMinutes(1));
        screening.Fail(ScreeningFailure.Unavailable);
        screening.RecordAttempt(At.AddMinutes(2));

        screening.Attempts.ShouldBe(2);
        screening.LastAttemptAt.ShouldBe(At.AddMinutes(2));
        screening.LastFailure.ShouldBe(ScreeningFailure.Unavailable);
        screening.Status.ShouldBe(ScreeningStatus.Pending);
    }

    [Test]
    public void AnAnswer_KeepsItsTimeReferenceAndMore()
    {
        var screening = Request();
        screening.RecordAttempt(At);

        screening.Answer("w-SC12", moreHits: true, At.AddSeconds(1));

        screening.Status.ShouldBe(ScreeningStatus.Answered);
        screening.AnsweredAt.ShouldBe(At.AddSeconds(1));
        screening.Reference.ShouldBe("w-SC12");
        screening.MoreHits.ShouldBeTrue();
    }

    [Test]
    public void AnAnswerTwice_IsRefused_AndAnAnsweredScreeningIsNotSentAgain()
    {
        var screening = Request();
        screening.Answer("w-SC12", false, At);

        Should.Throw<DomainException>(() => screening.Answer("w-SC13", false, At)).Message
            .ShouldBe(DueDiligenceScreening.AnsweredMessage);
        Should.Throw<DomainException>(() => screening.RecordAttempt(At));
        Should.Throw<DomainException>(() => OwnSearch().RecordAttempt(At));
        screening.Reference.ShouldBe("w-SC12");
    }

    [TestCase("")]
    [TestCase(null)]
    public void AnAnswerWithoutAReference_IsRefused(string? reference)
    {
        Should.Throw<DomainException>(() => Request().Answer(reference!, false, At));
        Should.Throw<DomainException>(() => Request().Answer(new string('r', 101), false, At));
    }

    [Test]
    public void AnAnsweredScreening_CoversTheSameParticulars()
    {
        OwnSearch(Sam(middleNames: "Mere")).Covers(Sam(middleNames: "Mere")).ShouldBeTrue();
    }

    [Test]
    public void AMiddleNameMissingOnBothSides_IsEqual()
    {
        OwnSearch(Sam(middleNames: null)).Covers(Sam(middleNames: null)).ShouldBeTrue();
    }

    [TestCase("Samuel", null, "Rivers", "1990-08-12")]
    [TestCase("Sam", "Mere", "Rivers", "1990-08-12")]
    [TestCase("Sam", null, "Rivers-Lee", "1990-08-12")]
    [TestCase("sam", null, "Rivers", "1990-08-12")]
    [TestCase(null, null, "Rivers", "1990-08-12")]
    [TestCase("Sam", null, "Rivers", "1990-08-13")]
    public void AnotherNameFieldOrDate_IsNotCovered(string? first, string? middle, string family, string dateOfBirth)
    {
        OwnSearch().Covers(Sam(first, middle, family, DateOnly.Parse(dateOfBirth))).ShouldBeFalse();
    }

    [Test]
    public void AChangeOfTheAddress_KeepsTheCover()
    {
        var withAddress = PersonParticulars.Create(
            "Sam", null, "Rivers", new DateOnly(1990, 8, 12), Address.Create(["1 Example Street"], "NZ"), Today);

        OwnSearch().Covers(withAddress).ShouldBeTrue();
    }

    [Test]
    public void APendingScreening_CoversNothing_AndWaitsForItsParticulars()
    {
        var screening = Request();

        screening.Covers(Sam()).ShouldBeFalse();
        screening.WaitsFor(Sam()).ShouldBeTrue();
        screening.WaitsFor(Sam(familyName: "Lee")).ShouldBeFalse();
    }

    [Test]
    public void AnOwnSearchEntry_BecomesAnOpenHit_WithItsContent_AndNoOutsideId()
    {
        var screening = OwnSearch();
        var entry = new ScreeningEntry(
            ScreeningHitKind.Sanctions, "Sam Rivers", null, "NZ", "Sample consolidated list", "Sample entry.", null);

        var hit = ScreeningHit.Open(screening, null, entry, At);

        hit.Status.ShouldBe(ScreeningHitStatus.Open);
        hit.Kind.ShouldBe(ScreeningHitKind.Sanctions);
        hit.Source.ShouldBe(ScreeningKind.OwnSearch);
        hit.Connection.ShouldBeNull();
        hit.OutsideId.ShouldBeNull();
        hit.Content.ShouldBe(entry);
        (hit.FirstSeenAt, hit.LastSeenAt).ShouldBe((At, At));
        hit.Results.ShouldHaveSingleItem().TenantId.ShouldBe(1);
        hit.IsDecided.ShouldBeFalse();
    }

    [Test]
    public void AnOwnSearchEntryWithAScore_OrAnEntryOfAWrongShape_IsRefused()
    {
        var screening = OwnSearch();

        Should.Throw<DomainException>(() => ScreeningHit.Open(screening, null,
            new ScreeningEntry(ScreeningHitKind.Sanctions, "Sam Rivers", null, null, "List", null, 40), At));
        Should.Throw<DomainException>(() => ScreeningHit.Open(screening, null,
            new ScreeningEntry(ScreeningHitKind.Sanctions, "", null, null, "List", null, null), At));
        Should.Throw<DomainException>(() => ScreeningHit.Open(screening, null,
            new ScreeningEntry(ScreeningHitKind.Sanctions, "Sam Rivers", null, "XX", "List", null, null), At));
        Should.Throw<DomainException>(() => ScreeningHit.Open(screening, "SE3",
            new ScreeningEntry(ScreeningHitKind.Sanctions, "Sam Rivers", null, null, "List", null, null), At));
    }

    [Test]
    public void AHitOfAPendingScreening_IsRefused()
    {
        Should.Throw<DomainException>(() => ScreeningHit.Open(Request(), "SE3",
            new ScreeningEntry(ScreeningHitKind.Sanctions, "Sam Rivers", null, null, "List", null, 40), At));
    }
}
