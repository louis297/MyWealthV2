using MyWealthV2.Domain.AdviceRecords;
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
}
