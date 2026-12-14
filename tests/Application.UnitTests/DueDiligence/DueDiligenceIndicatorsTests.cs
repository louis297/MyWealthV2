using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-enhanced R13, R15: the indicators of a record, worked out from the current submission, the tax
/// residency and the approved submission.</summary>
public class DueDiligenceIndicatorsTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateTimeOffset At = new(2026, 12, 16, 3, 0, 0, TimeSpan.Zero);

    private static DueDiligenceRecord Record(string? country, RiskBand? approvedBand = null)
    {
        var record = DueDiligenceRecord.Open(7, 42, HolderKind.Individual, 5, At);
        record.Prepare(
            HolderKind.Individual,
            PersonParticulars.Create("Morgan", null, "Tan", new DateOnly(1971, 8, 2),
                country is null ? null : Address.Create(["1 Example Street"], country), Today),
            DueDiligenceRelationship.Create("Savings.", null, null, null),
            5,
            At);
        if (approvedBand is { } band)
        {
            record.Submit(new DueDiligenceActor(5, "Alex Adviser"), At, false, []);
            record.Approve(new DueDiligenceActor(8, "Taylor Admin"), At, DueDiligenceLevel.Standard, new RiskRating(band.ToString(), band),
                "Reason.", null, new DueDiligenceActor(5, "Alex Adviser"));
        }

        return record;
    }

    [Test]
    public void AnAddressInNewZealand_AResidentAndNoApproval_ShowNothing()
    {
        DueDiligenceIndicators.Of(Record("NZ"), TaxResidency.NewZealand).ShouldBeEmpty();
    }

    [Test]
    public void AnAddressAbroad_IsAddressOverseas()
    {
        DueDiligenceIndicators.Of(Record("AU"), null).ShouldBe([DueDiligenceIndicator.AddressOverseas]);
    }

    [Test]
    public void NoAddress_IsNoIndicator()
    {
        DueDiligenceIndicators.Of(Record(null), null).ShouldBeEmpty();
    }

    [Test]
    public void AnOverseasTaxResidency_IsTaxResidencyOverseas_AndNoProfileIsNone()
    {
        DueDiligenceIndicators.Of(Record("NZ"), TaxResidency.Overseas).ShouldBe([DueDiligenceIndicator.TaxResidencyOverseas]);
        DueDiligenceIndicators.Of(Record("NZ"), null).ShouldBeEmpty();
    }

    [Test]
    public void AnApprovalInTheBandHigh_IsHighRiskRating_AndAnotherBandIsNot()
    {
        DueDiligenceIndicators.Of(Record("NZ", RiskBand.High), null).ShouldBe([DueDiligenceIndicator.HighRiskRating]);
        DueDiligenceIndicators.Of(Record("NZ", RiskBand.Medium), null).ShouldBeEmpty();
    }

    [Test]
    public void AllThree_AreInTheirOrder()
    {
        DueDiligenceIndicators.Of(Record("AU", RiskBand.High), TaxResidency.Overseas).ShouldBe(
        [
            DueDiligenceIndicator.AddressOverseas, DueDiligenceIndicator.TaxResidencyOverseas, DueDiligenceIndicator.HighRiskRating
        ]);
    }

    [Test]
    public void ACustomerWithNoRecord_ShowsAtMostTheTaxResidency()
    {
        DueDiligenceIndicators.Of(null, null).ShouldBeEmpty();
        DueDiligenceIndicators.Of(null, TaxResidency.Overseas).ShouldBe([DueDiligenceIndicator.TaxResidencyOverseas]);
    }

    [Test]
    public void AReaderWhoDoesNotReadARating_DoesNotReadHighRiskRating()
    {
        var all = DueDiligenceIndicators.Of(Record("AU", RiskBand.High), TaxResidency.Overseas);

        DueDiligenceIndicators.Names(all, readsRating: false).ShouldBe(["AddressOverseas", "TaxResidencyOverseas"]);
        DueDiligenceIndicators.Names(all, readsRating: true).ShouldBe(["AddressOverseas", "TaxResidencyOverseas", "HighRiskRating"]);
    }

    [Test]
    public void TheTwoMatches_ComeAfterTheThree_InTheirOrder()
    {
        DueDiligenceIndicators.Of(
                Record("AU", RiskBand.High), TaxResidency.Overseas,
                [ScreeningHitKind.Sanctions, ScreeningHitKind.PoliticallyExposedPerson])
            .ShouldBe(
            [
                DueDiligenceIndicator.AddressOverseas, DueDiligenceIndicator.TaxResidencyOverseas, DueDiligenceIndicator.HighRiskRating,
                DueDiligenceIndicator.PoliticallyExposedPersonMatch, DueDiligenceIndicator.SanctionsMatch
            ]);
        DueDiligenceIndicators.Of(Record("NZ"), null, [ScreeningHitKind.Sanctions])
            .ShouldBe([DueDiligenceIndicator.SanctionsMatch]);
        DueDiligenceIndicators.Of(Record("NZ"), null, []).ShouldBeEmpty();
    }

    [Test]
    public void AReaderWhoDoesNotScreen_DoesNotReadTheMatches()
    {
        var all = DueDiligenceIndicators.Of(
            Record("AU", RiskBand.High), null, [ScreeningHitKind.PoliticallyExposedPerson, ScreeningHitKind.Sanctions]);

        DueDiligenceIndicators.Names(all, readsRating: true, readsScreening: false)
            .ShouldBe(["AddressOverseas", "HighRiskRating"]);
        DueDiligenceIndicators.Names(all, readsRating: false, readsScreening: false).ShouldBe(["AddressOverseas"]);
        DueDiligenceIndicators.Names(all, readsRating: true, readsScreening: true)
            .ShouldBe(["AddressOverseas", "HighRiskRating", "PoliticallyExposedPersonMatch", "SanctionsMatch"]);
    }
}
