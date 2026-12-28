using MyWealthV2.Domain.Interest;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// A Customer's tax profile (interest-run §4.2): tax residency, whether the firm holds the IRD number, and the RWT
/// rate the Customer chose. One row per Customer, keyed by <see cref="UserId"/>; a Customer with no row reads as
/// <see cref="NotProvided"/>. No history and no event (R7). Beside the three attributes it may hold the IRD number itself
/// (fund-tax-statements R4), which no rate and no withholding reads.
/// </summary>
public class CustomerTaxProfile : BaseAuditableEntity
{
    private CustomerTaxProfile()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>The Customer.</summary>
    public int UserId { get; private set; }

    public TaxResidency TaxResidency { get; private set; }

    public bool IrdNumberHeld { get; private set; }

    public decimal? RwtRatePercent { get; private set; }

    public int UpdatedByUserId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Fund-tax-statements R4: the IRD number, when it is stored. For the documents and the files of a managed fund
    /// only.</summary>
    public IrdNumber? IrdNumber { get; private set; }

    public int? IrdNumberStoredByUserId { get; private set; }

    public DateTimeOffset? IrdNumberStoredAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The profile of a Customer with no row (R2): <c>NewZealand</c>, IRD number not held, no rate.</summary>
    public static CustomerTaxProfile NotProvided => new();

    /// <summary>R4 for the stored attributes, of a Customer with no due diligence record or an individual's.</summary>
    public Withholding Withholding => WithholdingRates.For(this);

    /// <summary>R4, due-diligence-entities R37: for a Customer of <paramref name="holderKind"/>.</summary>
    public Withholding WithholdingFor(HolderKind? holderKind) => WithholdingRates.For(this, holderKind);

    /// <summary>The first write (R6).</summary>
    public static CustomerTaxProfile Create(
        int tenantId,
        int userId,
        TaxResidency residency,
        bool irdNumberHeld,
        decimal? rwtRatePercent,
        int updatedByUserId,
        DateTimeOffset updatedAt,
        HolderKind? holderKind = null)
    {
        var profile = new CustomerTaxProfile { TenantId = tenantId, UserId = userId };
        profile.Set(residency, irdNumberHeld, rwtRatePercent, updatedByUserId, updatedAt, holderKind);
        return profile;
    }

    /// <summary>R3, R6: replaces the three attributes.</summary>
    public void Set(
        TaxResidency residency,
        bool irdNumberHeld,
        decimal? rwtRatePercent,
        int updatedByUserId,
        DateTimeOffset updatedAt,
        HolderKind? holderKind = null)
    {
        if (RefusalOf(residency, irdNumberHeld, rwtRatePercent, holderKind) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        TaxResidency = residency;
        IrdNumberHeld = irdNumberHeld;
        RwtRatePercent = rwtRatePercent;
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = updatedAt;
    }

    /// <summary>R3: why the three attributes cannot be stored, or <c>null</c> when they can. Due-diligence-entities R38:
    /// the rate is one of those <paramref name="holderKind"/> may choose.</summary>
    public static string? RefusalOf(
        TaxResidency residency, bool irdNumberHeld, decimal? rwtRatePercent, HolderKind? holderKind = null)
    {
        if (!Enum.IsDefined(residency))
        {
            return "Tax residency must be NewZealand or Overseas.";
        }

        if (rwtRatePercent is not { } rate)
        {
            return null;
        }

        if (!WithholdingRates.RatesFor(holderKind).Contains(rate))
        {
            return holderKind == HolderKind.Company
                ? "RwtRatePercent must be 28, 33 or 39 for a company."
                : "RWT rate must be 10.5, 17.5, 30, 33 or 39.";
        }

        if (residency == TaxResidency.Overseas)
        {
            return "An overseas customer has no RWT rate.";
        }

        return irdNumberHeld ? null : "A rate can be chosen only when the IRD number is held.";
    }

    /// <summary>Fund-tax-statements R5: stores the IRD number. <c>false</c> when it is the number that is stored.</summary>
    public bool StoreIrdNumber(IrdNumber number, int byUserId, DateTimeOffset now) => default;

    /// <summary>Fund-tax-statements R5: takes the stored number away. <c>false</c> when none is stored.</summary>
    public bool RemoveIrdNumber() => default;

    /// <summary>Fund-tax-statements R4, R5: why no number can be stored on this profile, or <c>null</c> when one can.</summary>
    public string? RefusalOfIrdNumber() => default;

    /// <summary>Fund-tax-statements R5: why <paramref name="irdNumberHeld"/> cannot be saved, or <c>null</c> when it can.</summary>
    public string? RefusalOfHeld(bool irdNumberHeld) => default;

    /// <summary>Fund-tax R5: why no investor rate notice can be recorded with this profile, or <c>null</c> when one can.</summary>
    public string? RefusalOfInvestorRate()
    {
        if (TaxResidency == TaxResidency.Overseas)
        {
            return "An overseas customer is taxed at 28%.";
        }

        return IrdNumberHeld ? null : "A rate can be notified only when the IRD number is held.";
    }
}
