using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>A rate that a unit holder told the firm, and the day they told it.</summary>
public readonly record struct PlannedRateNotice(decimal RatePercent, DateOnly NotifiedOn);

/// <summary>A Customer whom the seed adds as a unit holder of the seeded fund. <paramref name="IrdNumber"/> is the number that is
/// stored, and <paramref name="RatePercent"/> the rate of their first notice; none for a Customer without one.</summary>
public sealed record PlannedFundInvestor(PlannedCustomer Customer, string? IrdNumber, decimal? RatePercent);

/// <summary>
/// Rich-seed-fund-tax R4 to R12 (docs/features/rich-seed-fund-tax.md): what the seed decides about the tax and the limits of the seeded
/// fund before it writes anything.
/// </summary>
public static class RichSeedFundTaxPlan
{
    /// <summary>R8: the IRD number of the fund.</summary>
    public const string FundIrdNumber = "";

    /// <summary>R9: the numbers of the unit holders, taken in turn.</summary>
    public static IReadOnlyList<string> CustomerIrdNumbers { get; } = [];

    /// <summary>R4, R9: the twenty Customers, at every scale.</summary>
    public static IReadOnlyList<PlannedFundInvestor> Investors { get; } = [];

    /// <summary>R9: the notices of <paramref name="investor"/> for a fund that starts on <paramref name="start"/>.</summary>
    public static IReadOnlyList<PlannedRateNotice> NoticesOf(PlannedFundInvestor investor, DateOnly start, DateOnly runDay) => [];

    /// <summary>R11: the first target investment mix of the fund.</summary>
    public static IReadOnlyList<TargetMixRowInput> TargetMix { get; } = [];

    /// <summary>R12: the last day of each valuation run before the period close, in order.</summary>
    public static IReadOnlyList<DateOnly> RunsThrough(DateOnly runDay) => [];

    /// <summary>R7: the tax settings of <paramref name="fund"/> from its start day, as they were stated on its set-up day.</summary>
    public static FundTaxSettings? SettingsOf(ManagedFund fund, int statedByUserId) => null;
}
