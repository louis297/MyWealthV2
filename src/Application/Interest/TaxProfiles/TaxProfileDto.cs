using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Interest;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.Interest.TaxProfiles;

/// <summary>Interest-run R8: the tax profile item. Due-diligence-entities R38: with the rates the Customer may
/// choose, lowest first. Fund-tax R37: with the latest investor rate notice, the rates a notice may have, and what a quarter of a
/// managed fund that ended today would use. Fund-tax-statements R6, R48: with the stored IRD number, masked; no read gives it in
/// full.</summary>
public sealed record TaxProfileDto(
    string TaxResidency,
    bool IrdNumberHeld,
    StoredIrdNumberDto? IrdNumber,
    decimal? RwtRatePercent,
    IReadOnlyList<decimal> RwtRates,
    WithholdingDto Withholding,
    InvestorRateDto? InvestorRate,
    IReadOnlyList<decimal> InvestorRates,
    FundTaxRateDto FundTaxRate,
    TaxProfileUpdatedByDto? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    string? RowVersion)
{
    /// <summary>The item of a stored profile, or of <see cref="CustomerTaxProfile.NotProvided"/> when
    /// <paramref name="profile"/> is null. <paramref name="updatedBy"/> is null for a Customer (R8), and so is
    /// <paramref name="storedBy"/>, who stored the IRD number.</summary>
    public static TaxProfileDto From(
        CustomerTaxProfile? profile, TaxProfileUpdatedByDto? updatedBy, TaxProfileUpdatedByDto? storedBy, HolderKind? holderKind,
        IReadOnlyCollection<InvestorRateNotice> notices, DateOnly today)
    {
        var shown = profile ?? CustomerTaxProfile.NotProvided;
        var withholding = shown.WithholdingFor(holderKind);
        var latest = PrescribedInvestorRates.LatestOn(notices, today);
        var fundTaxRate = PrescribedInvestorRates.OfQuarter(shown, notices, today);
        return new TaxProfileDto(
            shown.TaxResidency.ToString(),
            shown.IrdNumberHeld,
            shown.IrdNumber is { } number ? new StoredIrdNumberDto(number.Masked(), storedBy, shown.IrdNumberStoredAt!.Value) : null,
            shown.RwtRatePercent,
            WithholdingRates.RatesFor(holderKind),
            new WithholdingDto(withholding.Kind.ToString(), withholding.RatePercent, withholding.Basis.ToString()),
            latest is null ? null : new InvestorRateDto(latest.RatePercent, latest.NotifiedOn),
            PrescribedInvestorRates.For(holderKind),
            new FundTaxRateDto(fundTaxRate.RatePercent, fundTaxRate.Basis.ToString()),
            profile is null ? null : updatedBy,
            profile?.UpdatedAt,
            profile is null ? null : Convert.ToBase64String(profile.RowVersion ?? []));
    }
}

/// <summary>Fund-tax-statements R6, R48: the stored IRD number as <c>****1981</c>, who stored it and when.</summary>
public sealed record StoredIrdNumberDto(string Masked, TaxProfileUpdatedByDto? StoredBy, DateTimeOffset StoredAt);

public sealed record WithholdingDto(string Kind, decimal RatePercent, string Basis);

/// <summary>Fund-tax R37: what the Customer notified last.</summary>
public sealed record InvestorRateDto(decimal RatePercent, DateOnly NotifiedOn);

/// <summary>Fund-tax R6, R37: the rate of a quarter, and why.</summary>
public sealed record FundTaxRateDto(decimal RatePercent, string Basis);

public sealed record TaxProfileUpdatedByDto(Guid Id, string Name);
