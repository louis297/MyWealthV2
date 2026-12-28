using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.UnitTests.Tax;

/// <summary>The profiles and the notices of docs/features/fund-tax.md §1.1.</summary>
internal static class InvestorRateFixtures
{
    public const int TenantId = 7;
    public const int Customer = 91;
    public const int Adviser = 31;

    public static readonly DateOnly Today = new(2028, 1, 2);
    public static readonly DateTimeOffset Now = new(2028, 1, 2, 9, 0, 0, TimeSpan.Zero);

    public static CustomerTaxProfile Profile(TaxResidency residency = TaxResidency.NewZealand, bool irdNumberHeld = true) =>
        CustomerTaxProfile.Create(TenantId, Customer, residency, irdNumberHeld, null, Adviser, Now);

    public static InvestorRateNotice Notice(
        decimal ratePercent, DateOnly notifiedOn, HolderKind? holderKind = HolderKind.Individual,
        CustomerTaxProfile? profile = null, DateTimeOffset? recordedAt = null) =>
        InvestorRateNotice.Record(
            TenantId, Customer, profile ?? Profile(), holderKind, ratePercent, notifiedOn, Adviser, Today, recordedAt ?? Now);
}
