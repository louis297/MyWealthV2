using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-enhanced R13 to R15: the indicators of a Customer's record, worked out at the read from the current
/// submission, the tax residency and the approved submission, and never stored but on a decision (R29). The staff read
/// and the two decision handlers call it.
/// </summary>
public static class DueDiligenceIndicators
{
    /// <summary>R13: the indicators in their order. <paramref name="record"/> is null for a Customer with no record;
    /// <paramref name="taxResidency"/> is null for a Customer with no tax profile.</summary>
    public static IReadOnlyList<DueDiligenceIndicator> Of(
        DueDiligenceRecord? record,
        TaxResidency? taxResidency,
        IReadOnlyCollection<ScreeningHitKind>? matches = null)
    {
        var indicators = new List<DueDiligenceIndicator>(3);
        if (record?.CurrentSubmission.ParticularsOf(record.CustomerParty).Address is { Country: not "NZ" })
        {
            indicators.Add(DueDiligenceIndicator.AddressOverseas);
        }

        if (taxResidency == TaxResidency.Overseas)
        {
            indicators.Add(DueDiligenceIndicator.TaxResidencyOverseas);
        }

        if (record?.ApprovedSubmission?.RiskRatingBand == RiskBand.High)
        {
            indicators.Add(DueDiligenceIndicator.HighRiskRating);
        }

        // Due-diligence-screening R38: after the three, in this order.
        if (matches?.Contains(ScreeningHitKind.PoliticallyExposedPerson) == true)
        {
            indicators.Add(DueDiligenceIndicator.PoliticallyExposedPersonMatch);
        }

        if (matches?.Contains(ScreeningHitKind.Sanctions) == true)
        {
            indicators.Add(DueDiligenceIndicator.SanctionsMatch);
        }

        return indicators;
    }

    /// <summary>R15: the names a caller reads; <c>HighRiskRating</c> only for one who reads a rating, and (due-diligence-
    /// screening R38) the two matches only for one who holds <c>due-diligence.screen</c>.</summary>
    public static IReadOnlyList<string> Names(
        IReadOnlyList<DueDiligenceIndicator> indicators,
        bool readsRating,
        bool readsScreening = false) =>
        indicators
            .Where(indicator => readsRating || indicator != DueDiligenceIndicator.HighRiskRating)
            .Where(indicator => readsScreening
                                || indicator is not (DueDiligenceIndicator.PoliticallyExposedPersonMatch or DueDiligenceIndicator.SanctionsMatch))
            .Select(indicator => indicator.ToString())
            .ToList();

    /// <summary>R13: the indicators of <paramref name="record"/>, with the Customer's tax residency read from the
    /// store.</summary>
    public static async Task<IReadOnlyList<DueDiligenceIndicator>> LoadAsync(
        IApplicationDbContext db,
        int customerId,
        DueDiligenceRecord? record,
        CancellationToken cancellationToken)
    {
        var residency = await db.CustomerTaxProfiles.AsNoTracking()
            .Where(profile => profile.UserId == customerId)
            .Select(profile => (TaxResidency?)profile.TaxResidency)
            .SingleOrDefaultAsync(cancellationToken);
        var screening = await ScreeningReader.LoadAsync(db, record, cancellationToken);
        return Of(record, residency, screening.Matches);
    }
}
