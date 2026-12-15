using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-review R30: the review settings of a Tenant.</summary>
public class TenantReviewSettingsTests
{
    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    [Test]
    public void ANewTenant_NamesBothChanges_AndGivesTheEnhancedLevel12Months()
    {
        var review = NewTenant().Review;

        review.Changes.ShouldBe([ReviewReasonKind.TaxResidencyChanged, ReviewReasonKind.BankAccountName]);
        review.EnhancedReviewMonths.ShouldBe(12);
        ReviewSettings.Starting.Changes.ShouldBe([ReviewReasonKind.TaxResidencyChanged, ReviewReasonKind.BankAccountName]);
        ReviewSettings.Starting.EnhancedReviewMonths.ShouldBe(12);
    }

    private static IEnumerable<TestCaseData> ListsOfChanges()
    {
        yield return new TestCaseData(new ReviewReasonKind[] { }).SetName("NoChange");
        yield return new TestCaseData(new[] { ReviewReasonKind.TaxResidencyChanged }).SetName("TheTaxResidency");
        yield return new TestCaseData(new[] { ReviewReasonKind.BankAccountName }).SetName("TheBankAccountName");
        yield return new TestCaseData(new[] { ReviewReasonKind.BankAccountName, ReviewReasonKind.TaxResidencyChanged })
            .SetName("BothInAnotherOrder");
    }

    [TestCaseSource(nameof(ListsOfChanges))]
    public void EachListOfChanges_IsKept_InTheOrderOfTheKinds(ReviewReasonKind[] changes)
    {
        var tenant = NewTenant();

        tenant.SetReview(ReviewSettings.Create(changes, null));

        tenant.Review.Changes.ShouldBe(changes.Order().ToList());
        tenant.Review.Names(ReviewReasonKind.TaxResidencyChanged).ShouldBe(changes.Contains(ReviewReasonKind.TaxResidencyChanged));
        tenant.Review.Names(ReviewReasonKind.BankAccountName).ShouldBe(changes.Contains(ReviewReasonKind.BankAccountName));
        tenant.Review.EnhancedReviewMonths.ShouldBeNull();
    }

    [TestCase(1)]
    [TestCase(120)]
    [TestCase(null)]
    public void EnhancedReviewMonths_FromOneTo120_OrNone_AreKept(int? months)
    {
        var tenant = NewTenant();

        tenant.SetReview(ReviewSettings.Create([ReviewReasonKind.TaxResidencyChanged], months));

        tenant.Review.EnhancedReviewMonths.ShouldBe(months);
    }

    [TestCase(0)]
    [TestCase(121)]
    [TestCase(-1)]
    public void EnhancedReviewMonths_OutsideTheirRange_AreRefused(int months)
    {
        Should.Throw<DomainException>(() => ReviewSettings.Create([], months)).Message.ShouldBe(ReviewSettings.ShapeMessage);
    }

    [Test]
    public void AChangeNamedTwice_IsRefused()
    {
        Should.Throw<DomainException>(() => ReviewSettings.Create(
                [ReviewReasonKind.TaxResidencyChanged, ReviewReasonKind.TaxResidencyChanged], 12))
            .Message.ShouldBe(ReviewSettings.ShapeMessage);
    }

    [TestCase(ReviewReasonKind.ScheduledReview)]
    [TestCase(ReviewReasonKind.ScreeningMatch)]
    [TestCase(ReviewReasonKind.EvidenceWithdrawn)]
    [TestCase(ReviewReasonKind.RiskRatingNotOnList)]
    [TestCase(ReviewReasonKind.RaisedByPerson)]
    public void AKindThatIsNotAChange_IsRefused(ReviewReasonKind kind)
    {
        Should.Throw<DomainException>(() => ReviewSettings.Create([kind], 12)).Message.ShouldBe(ReviewSettings.ShapeMessage);
    }

    [Test]
    public void TheSettings_ReplaceBoth()
    {
        var tenant = NewTenant();

        tenant.SetReview(ReviewSettings.Create([], 24));

        tenant.Review.Changes.ShouldBeEmpty();
        tenant.Review.EnhancedReviewMonths.ShouldBe(24);
    }
}
