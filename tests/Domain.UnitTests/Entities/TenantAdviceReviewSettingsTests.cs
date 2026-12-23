using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Advice-review R34, R35: the advice review settings of a Tenant.</summary>
public class TenantAdviceReviewSettingsTests
{
    private static readonly AdviceReviewReasonKind[] ThreeChanges =
    [
        AdviceReviewReasonKind.FactFindChanged,
        AdviceReviewReasonKind.RiskProfileChanged,
        AdviceReviewReasonKind.SuitedProfilesChanged
    ];

    private static readonly AdviceReviewReasonKind[] AllFive =
        [.. ThreeChanges, AdviceReviewReasonKind.PortfolioWeightsChanged, AdviceReviewReasonKind.AssignedWithoutAdvice];

    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    [Test]
    public void ANewTenant_StartsAt12And36Months_WithTheThreeChangesOfWhatAdviceRestsOn()
    {
        foreach (var settings in new[] { NewTenant().AdviceReview, AdviceReviewSettings.Starting })
        {
            settings.ReviewMonths.ShouldBe(12);
            settings.RiskProfileMonths.ShouldBe(36);
            settings.Kinds.ShouldBe(ThreeChanges);
        }
    }

    [Test]
    public void EachSetOfNames_IsKept_InTheOrderOfTheKinds()
    {
        for (var set = 0; set < 1 << AllFive.Length; set++)
        {
            var named = AllFive.Where((_, index) => (set & (1 << index)) != 0).ToList();
            var tenant = NewTenant();

            tenant.SetAdviceReview(AdviceReviewSettings.Create(24, 60, Enumerable.Reverse(named).ToList()));

            tenant.AdviceReview.Kinds.ShouldBe(named);
            Enum.GetValues<AdviceReviewReasonKind>().Where(tenant.AdviceReview.Names).ShouldBe(named);
            tenant.AdviceReview.ReviewMonths.ShouldBe(24);
            tenant.AdviceReview.RiskProfileMonths.ShouldBe(60);
        }
    }

    [TestCase(1)]
    [TestCase(120)]
    [TestCase(null)]
    public void Months_FromOneTo120_OrNone_AreKept_EachOnItsOwn(int? months)
    {
        var tenant = NewTenant();

        tenant.SetAdviceReview(AdviceReviewSettings.Create(months, 5, []));
        (tenant.AdviceReview.ReviewMonths, tenant.AdviceReview.RiskProfileMonths).ShouldBe((months, 5));

        tenant.SetAdviceReview(AdviceReviewSettings.Create(5, months, []));
        (tenant.AdviceReview.ReviewMonths, tenant.AdviceReview.RiskProfileMonths).ShouldBe((5, months));
    }

    [TestCase(0)]
    [TestCase(121)]
    [TestCase(-1)]
    public void Months_OutsideTheirRange_AreRefused(int months)
    {
        Should.Throw<DomainException>(() => AdviceReviewSettings.Create(months, null, []))
            .Message.ShouldBe(AdviceReviewSettings.ShapeMessage);
        Should.Throw<DomainException>(() => AdviceReviewSettings.Create(null, months, []))
            .Message.ShouldBe(AdviceReviewSettings.ShapeMessage);
    }

    [Test]
    public void AKindNamedTwice_IsRefused()
    {
        Should.Throw<DomainException>(() => AdviceReviewSettings.Create(
                12, 36, [AdviceReviewReasonKind.FactFindChanged, AdviceReviewReasonKind.FactFindChanged]))
            .Message.ShouldBe(AdviceReviewSettings.ShapeMessage);
    }

    [TestCase(AdviceReviewReasonKind.ScheduledReview)]
    [TestCase(AdviceReviewReasonKind.RiskProfileAge)]
    [TestCase(AdviceReviewReasonKind.AssessmentWithdrawn)]
    [TestCase(AdviceReviewReasonKind.AdviceNotInForce)]
    [TestCase(AdviceReviewReasonKind.RaisedByPerson)]
    public void AKindThatAFirmDoesNotName_IsRefused(AdviceReviewReasonKind kind)
    {
        Should.Throw<DomainException>(() => AdviceReviewSettings.Create(12, 36, [kind]))
            .Message.ShouldBe(AdviceReviewSettings.ShapeMessage);
    }
}
