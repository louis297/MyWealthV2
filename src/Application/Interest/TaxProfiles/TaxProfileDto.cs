using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Interest;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Interest.TaxProfiles;

/// <summary>Interest-run R8: the tax profile item. Due-diligence-entities R38: with the rates the Customer may
/// choose, lowest first.</summary>
public sealed record TaxProfileDto(
    string TaxResidency,
    bool IrdNumberHeld,
    decimal? RwtRatePercent,
    IReadOnlyList<decimal> RwtRates,
    WithholdingDto Withholding,
    TaxProfileUpdatedByDto? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    string? RowVersion)
{
    /// <summary>The item of a stored profile, or of <see cref="CustomerTaxProfile.NotProvided"/> when
    /// <paramref name="profile"/> is null. <paramref name="updatedBy"/> is null for a Customer (R8).</summary>
    public static TaxProfileDto From(
        CustomerTaxProfile? profile, TaxProfileUpdatedByDto? updatedBy, HolderKind? holderKind = null)
    {
        var shown = profile ?? CustomerTaxProfile.NotProvided;
        var withholding = shown.WithholdingFor(holderKind);
        return new TaxProfileDto(
            shown.TaxResidency.ToString(),
            shown.IrdNumberHeld,
            shown.RwtRatePercent,
            WithholdingRates.RatesFor(holderKind),
            new WithholdingDto(withholding.Kind.ToString(), withholding.RatePercent, withholding.Basis.ToString()),
            profile is null ? null : updatedBy,
            profile?.UpdatedAt,
            profile is null ? null : Convert.ToBase64String(profile.RowVersion ?? []));
    }
}

public sealed record WithholdingDto(string Kind, decimal RatePercent, string Basis);

public sealed record TaxProfileUpdatedByDto(Guid Id, string Name);
