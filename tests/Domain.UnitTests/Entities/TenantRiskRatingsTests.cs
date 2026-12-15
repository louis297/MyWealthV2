using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-decision R23, R24; due-diligence-enhanced R33: the risk ratings of a Tenant.</summary>
public class TenantRiskRatingsTests
{
    private static Currency Nzd() => Currency.Create("NZD", "New Zealand dollar", 2);

    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Nzd());

    [Test]
    public void ANewTenant_HasTheStartingList()
    {
        NewTenant().RiskRatings.ShouldBe(
        [
            new RiskRating("Low", RiskBand.Low),
            new RiskRating("Medium", RiskBand.Medium),
            new RiskRating("High", RiskBand.High)
        ]);
    }

    [Test]
    public void ANewTenant_StoresTheStartingList_AtPositions0To2()
    {
        NewTenant().RiskRatingRows.Select(row => (row.Position, row.Name, row.Band)).ShouldBe(
        [
            (0, "Low", RiskBand.Low),
            (1, "Medium", RiskBand.Medium),
            (2, "High", RiskBand.High)
        ]);
    }

    [Test]
    public void TheStartingList_RequiresTheEnhancedLevel_ForHighOnly()
    {
        RiskRating.StartingList.Select(rating => (rating.Name, rating.RequiresEnhanced)).ShouldBe(
            [("Low", false), ("Medium", false), ("High", true)]);
        NewTenant().RiskRatingRows.Select(row => row.RequiresEnhanced).ShouldBe([false, false, true]);
    }

    [TestCase(RiskBand.Low, false)]
    [TestCase(RiskBand.Medium, false)]
    [TestCase(RiskBand.High, true)]
    public void AFlagLeftOut_IsTheValueOfTheBand(RiskBand band, bool expected)
    {
        new RiskRating("Any", band).RequiresEnhanced.ShouldBe(expected);
    }

    [Test]
    public void SetRiskRatings_KeepsAFlagStatedAgainstTheBand()
    {
        var tenant = NewTenant();

        tenant.SetRiskRatings(
        [
            new RiskRating("Watch", RiskBand.Medium) { RequiresEnhanced = true },
            new RiskRating(" High ", RiskBand.High) { RequiresEnhanced = false }
        ]);

        tenant.RiskRatings.Select(rating => (rating.Name, rating.Band, rating.RequiresEnhanced)).ShouldBe(
            [("Watch", RiskBand.Medium, true), ("High", RiskBand.High, false)]);
        tenant.RiskRatingRows.Select(row => row.RequiresEnhanced).ShouldBe([true, false]);
        tenant.RiskRatingNamed("watch")!.RequiresEnhanced.ShouldBeTrue();
    }

    [Test]
    public void SetRiskRatings_ReplacesTheList_InItsOrder_WithEachNameTrimmed()
    {
        var tenant = NewTenant();

        tenant.SetRiskRatings([new RiskRating("  Standard ", RiskBand.Low), new RiskRating("Elevated", RiskBand.High)]);

        tenant.RiskRatings.ShouldBe([new RiskRating("Standard", RiskBand.Low), new RiskRating("Elevated", RiskBand.High)]);
        tenant.RiskRatingRows.Select(row => row.Position).ShouldBe([0, 1]);
    }

    [Test]
    public void SetRiskRatings_TakesOneRating()
    {
        var tenant = NewTenant();

        tenant.SetRiskRatings([new RiskRating("Only", RiskBand.Medium)]);

        tenant.RiskRatings.ShouldHaveSingleItem().ShouldBe(new RiskRating("Only", RiskBand.Medium));
    }

    [Test]
    public void SetRiskRatings_TakesTenRatings()
    {
        var tenant = NewTenant();
        var ten = Enumerable.Range(1, 10).Select(i => new RiskRating($"R{i}", RiskBand.Low)).ToList();

        tenant.SetRiskRatings(ten);

        tenant.RiskRatings.Count.ShouldBe(10);
    }

    [Test]
    public void SetRiskRatings_RefusesNoRating()
    {
        Should.Throw<DomainException>(() => NewTenant().SetRiskRatings([])).Message.ShouldBe(RiskRating.ListMessage);
    }

    [Test]
    public void SetRiskRatings_RefusesElevenRatings()
    {
        var eleven = Enumerable.Range(1, 11).Select(i => new RiskRating($"R{i}", RiskBand.Low)).ToList();

        Should.Throw<DomainException>(() => NewTenant().SetRiskRatings(eleven)).Message.ShouldBe(RiskRating.ListMessage);
    }

    [Test]
    public void SetRiskRatings_RefusesANameUsedTwice_InAnotherCase()
    {
        Should.Throw<DomainException>(() => NewTenant().SetRiskRatings(
            [new RiskRating("Low", RiskBand.Low), new RiskRating(" LOW", RiskBand.Medium)]));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void SetRiskRatings_RefusesAnEmptyName(string name)
    {
        Should.Throw<DomainException>(() => NewTenant().SetRiskRatings([new RiskRating(name, RiskBand.Low)]));
    }

    [Test]
    public void SetRiskRatings_TakesANameOf50_AndRefusesOneOf51()
    {
        var tenant = NewTenant();
        tenant.SetRiskRatings([new RiskRating(new string('a', 50), RiskBand.Low)]);

        Should.Throw<DomainException>(() => tenant.SetRiskRatings([new RiskRating(new string('a', 51), RiskBand.Low)]));
    }

    [Test]
    public void SetRiskRatings_RefusesAnUnknownBand()
    {
        Should.Throw<DomainException>(() => NewTenant().SetRiskRatings([new RiskRating("Low", (RiskBand)3)]));
    }

    [Test]
    public void SetRiskRatings_ThatIsRefused_LeavesTheList()
    {
        var tenant = NewTenant();

        Should.Throw<DomainException>(() => tenant.SetRiskRatings([]));

        tenant.RiskRatings.ShouldBe(RiskRating.StartingList);
    }

    [Test]
    public void TheStartingList_GivesLowNoMonths_Medium24_AndHigh12()
    {
        RiskRating.StartingList.Select(rating => (rating.Name, rating.ReviewMonths)).ShouldBe(
            [("Low", (int?)null), ("Medium", 24), ("High", 12)]);
        NewTenant().RiskRatingRows.Select(row => row.ReviewMonths).ShouldBe([null, 24, 12]);
    }

    [TestCase(RiskBand.Low, null)]
    [TestCase(RiskBand.Medium, 24)]
    [TestCase(RiskBand.High, 12)]
    public void ReviewMonthsLeftOut_AreTheValueOfTheBand(RiskBand band, int? expected)
    {
        new RiskRating("Any", band).ReviewMonths.ShouldBe(expected);
    }

    [Test]
    public void SetRiskRatings_KeepsReviewMonthsStatedAgainstTheBand_AndNone()
    {
        var tenant = NewTenant();

        tenant.SetRiskRatings(
        [
            new RiskRating("Low", RiskBand.Low) { ReviewMonths = 60 },
            new RiskRating("Medium", RiskBand.Medium) { ReviewMonths = null },
            new RiskRating("High", RiskBand.High) { ReviewMonths = 120 },
            new RiskRating("Watch", RiskBand.High) { ReviewMonths = 1 }
        ]);

        tenant.RiskRatings.Select(rating => rating.ReviewMonths).ShouldBe([60, null, 120, 1]);
        tenant.RiskRatingRows.Select(row => row.ReviewMonths).ShouldBe([60, null, 120, 1]);
    }

    [TestCase(0)]
    [TestCase(121)]
    [TestCase(-1)]
    public void SetRiskRatings_RefusesReviewMonthsOutsideTheirRange(int months)
    {
        Should.Throw<DomainException>(() => NewTenant().SetRiskRatings(
            [new RiskRating("Low", RiskBand.Low) { ReviewMonths = months }])).Message.ShouldBe(RiskRating.ListMessage);
    }

    [TestCase("medium")]
    [TestCase("  MEDIUM ")]
    public void RiskRatingNamed_MatchesTrimmed_WithoutRegardToCase_AndReturnsItAsTheListHasIt(string name)
    {
        NewTenant().RiskRatingNamed(name).ShouldBe(new RiskRating("Medium", RiskBand.Medium));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Extreme")]
    public void RiskRatingNamed_IsNull_ForANameNotOnTheList(string? name)
    {
        NewTenant().RiskRatingNamed(name).ShouldBeNull();
    }
}
