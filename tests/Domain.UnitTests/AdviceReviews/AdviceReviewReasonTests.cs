using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdviceReviews;

/// <summary>Advice-review R5, R7, R11 to R20, R26 to R29: a reason, its kind, its fact key and its detail, what it is about,
/// and how it is closed.</summary>
public class AdviceReviewReasonTests
{
    private const int Tenant = 1;
    private const int Customer = 10;
    private const string Detail = """{"a":1}""";

    private static readonly DateTimeOffset At = new(2027, 3, 10, 16, 30, 5, TimeSpan.Zero);
    private static readonly AdvicePerson Adviser = new(5, "Alex Adviser");

    /// <summary>R5, R7: what every reason of the check has, and what its kind is about.</summary>
    private static void ShouldBeOfTheCheck(
        AdviceReviewReason reason, AdviceReviewReasonKind kind, string key, int? record, int? assignment)
    {
        (reason.TenantId, reason.CustomerId, reason.Kind, reason.FactKey, reason.DetailJson)
            .ShouldBe((Tenant, Customer, kind, key, Detail));
        (reason.AdviceRecordId, reason.AssignmentId).ShouldBe((record, assignment));
        (reason.RaisedAt, reason.Status, reason.ClosedHow).ShouldBe((At, AdviceReviewReasonStatus.Open, null));
        (reason.RaisedByUserId, reason.RaisedByName, reason.Note).ShouldBe((null, null, null));
        reason.PublicId.ShouldNotBe(Guid.Empty);
        reason.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void AScheduledReview_IsAboutTheRecord_AndKeyedByItAndTheDay()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseScheduledReview(Tenant, Customer, 20, new DateOnly(2028, 3, 11), Detail, At),
            AdviceReviewReasonKind.ScheduledReview, "20:2028-03-11", 20, null);
    }

    [Test]
    public void AReasonOfAFactThatCameBack_NamesTheLastReasonThatNoLongerCounts_InItsKey()
    {
        var reason = AdviceReviewReason.RaiseScheduledReview(Tenant, Customer, 20, new DateOnly(2028, 3, 11), Detail, At);

        Should.NotThrow(() => reason.Follow(7));
        reason.FactKey.ShouldBe("20:2028-03-11:after:7");
        reason.Follow(9);
        reason.FactKey.ShouldBe("20:2028-03-11:after:9");
    }

    [Test]
    public void AChangedFactFind_IsAboutTheRecord_AndKeyedByItAndTheWorkingVersion()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseFactFindChanged(Tenant, Customer, 20, 2, Detail, At),
            AdviceReviewReasonKind.FactFindChanged, "20:2", 20, null);
    }

    [TestCase(31, "20:31")]
    [TestCase(null, "20:none")]
    public void AChangedRiskProfile_IsAboutTheRecord_AndKeyedByItAndTheCurrentAssessmentOrNone(int? current, string key)
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseRiskProfileChanged(Tenant, Customer, 20, current, Detail, At),
            AdviceReviewReasonKind.RiskProfileChanged, key, 20, null);
    }

    [Test]
    public void TheAgeOfARiskProfile_IsAboutTheCustomer_AndKeyedByTheAssessment()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseRiskProfileAge(Tenant, Customer, 31, Detail, At),
            AdviceReviewReasonKind.RiskProfileAge, "31", null, null);
    }

    [Test]
    public void AWithdrawnAssessment_IsAboutTheRecord_AndKeyedByItAndTheAssessment()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseAssessmentWithdrawn(Tenant, Customer, 20, 31, Detail, At),
            AdviceReviewReasonKind.AssessmentWithdrawn, "20:31", 20, null);
    }

    [Test]
    public void ChangedSuitedProfiles_AreAboutTheRecordAndTheAssignment_AndKeyedWithTheNamesOfToday()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseSuitedProfilesChanged(Tenant, Customer, 20, 40, 50, "names", Detail, At),
            AdviceReviewReasonKind.SuitedProfilesChanged, "40:50:names", 20, 40);
    }

    [Test]
    public void ChangedWeights_AreAboutTheRecordAndTheAssignment_AndKeyedWithTheLinesOfToday()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaisePortfolioWeightsChanged(Tenant, Customer, 20, 40, 50, "lines", Detail, At),
            AdviceReviewReasonKind.PortfolioWeightsChanged, "40:50:lines", 20, 40);
    }

    [Test]
    public void AnAssignmentWithoutAdvice_IsAboutTheAssignment_AndKeyedByIt()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseAssignedWithoutAdvice(Tenant, Customer, 40, Detail, At),
            AdviceReviewReasonKind.AssignedWithoutAdvice, "40", null, 40);
    }

    [Test]
    public void AdviceThatIsNotInForce_IsKeyedByTheAssignmentAndTheRecord_AndNamesBoth()
    {
        ShouldBeOfTheCheck(
            AdviceReviewReason.RaiseAdviceNotInForce(Tenant, Customer, 20, 40, Detail, At),
            AdviceReviewReasonKind.AdviceNotInForce, "40:20", 20, 40);
    }

    [Test]
    public void AReasonOfAPerson_IsAboutTheCustomer_WithThePersonAndTheTrimmedNote_AndNoKey()
    {
        var reason = AdviceReviewReason.RaiseByPerson(Tenant, Customer, Adviser, "  They sold their house. ", At);

        (reason.TenantId, reason.CustomerId, reason.Kind, reason.Status)
            .ShouldBe((Tenant, Customer, AdviceReviewReasonKind.RaisedByPerson, AdviceReviewReasonStatus.Open));
        (reason.RaisedByUserId, reason.RaisedByName, reason.Note, reason.RaisedAt)
            .ShouldBe((5, "Alex Adviser", "They sold their house.", At));
        (reason.FactKey, reason.DetailJson, reason.AdviceRecordId, reason.AssignmentId).ShouldBe((null, null, null, null));
        reason.PublicId.ShouldNotBe(Guid.Empty);
        reason.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void AReasonOfAPerson_NeedsANoteOf1To1000Characters()
    {
        foreach (var note in new[] { null, "", " \n ", new string('n', 1001) })
        {
            Should.Throw<DomainException>(() => AdviceReviewReason.RaiseByPerson(Tenant, Customer, Adviser, note, At))
                .Message.ShouldBe("Note is required and must be at most 1000 characters.");
        }

        AdviceReviewReason.RaiseByPerson(Tenant, Customer, Adviser, new string('n', 1000), At).Note!.Length.ShouldBe(1000);
    }

    private static readonly AdviceReviewCloser Closer = new("6f1c1f0e-0000-0000-0000-000000000008", "Riley Admin");

    private static AdviceReviewReason Scheduled() =>
        AdviceReviewReason.RaiseScheduledReview(Tenant, Customer, 20, new DateOnly(2028, 3, 11), Detail, At);

    private static void ShouldBeClosed(AdviceReviewReason reason, AdviceReviewClosedHow how, int? record)
    {
        (reason.Status, reason.ClosedHow, reason.ClosedAt).ShouldBe((AdviceReviewReasonStatus.Closed, how, At.AddDays(2)));
        (reason.ClosedBy, reason.ClosedByName, reason.ClosedByAdviceRecordId).ShouldBe((Closer.Id, "Riley Admin", record));
        reason.ClosedByDecision.ShouldBeNull();
        reason.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void NewAdvice_ClosesAReasonOnce_WithTheRecordThatWasGiven()
    {
        var reason = Scheduled();

        reason.CloseByNewAdvice(21, Closer, At.AddDays(2));

        ShouldBeClosed(reason, AdviceReviewClosedHow.NewAdvice, 21);
        Should.Throw<DomainException>(() => reason.CloseByNewAdvice(22, Closer, At.AddDays(3)))
            .Message.ShouldBe("The advice review reason is closed.");
        ShouldBeClosed(reason, AdviceReviewClosedHow.NewAdvice, 21);
    }

    [Test]
    public void ANewLine_AndTheEndOfWhatItIsAbout_CloseAReasonOnce_WithNoRecord()
    {
        var linked = Scheduled();
        var ended = Scheduled();

        linked.CloseByAdviceLinked(Closer, At.AddDays(2));
        ended.CloseAsEnded(Closer, At.AddDays(2));

        ShouldBeClosed(linked, AdviceReviewClosedHow.AdviceLinked, null);
        ShouldBeClosed(ended, AdviceReviewClosedHow.Ended, null);
        Should.Throw<DomainException>(() => linked.CloseAsEnded(Closer, At.AddDays(3)));
        Should.Throw<DomainException>(() => ended.CloseByAdviceLinked(Closer, At.AddDays(3)));
    }
}
