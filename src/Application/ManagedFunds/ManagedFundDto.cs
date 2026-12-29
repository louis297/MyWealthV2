using System.Text.Json.Serialization;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R8 (docs/features/managed-funds.md §8.1): a fund as a list item has it.</summary>
public class ManagedFundDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    public required string Name { get; init; }

    public required string BaseCurrency { get; init; }

    public required DateOnly StartDate { get; init; }

    public required string? SupervisorName { get; init; }

    public required string? CustodianName { get; init; }

    public required string Status { get; init; }

    public required bool IsActive { get; init; }

    /// <summary>The last day a fund valuation is stored for; <c>null</c> before the first (fund-valuation R27).</summary>
    public required DateOnly? ValuedThrough { get; init; }

    /// <summary>The unit of the fund; <c>null</c> for a fund with no unit (fund-units R41).</summary>
    public required ManagedFundUnitDto? Unit { get; init; }

    /// <summary>The management fee rate of today (UTC); <c>null</c> for a fund with none (fund-charges R40).</summary>
    public required ManagedFundFeeDto? ManagementFee { get; init; }

    /// <summary>The fund charge payments that are not <c>Paid</c> (fund-charges R40).</summary>
    public required int OpenFundChargePayments { get; init; }

    /// <summary>The day from which the fund is a multi-rate PIE; <c>null</c> for a fund with no tax settings (fund-income R28).</summary>
    public required DateOnly? MultiRatePieFrom { get; init; }

    /// <summary>The last day on which it is one, once the firm states it; <c>null</c> without one (fund-limits R34).</summary>
    public required DateOnly? MultiRatePieTo { get; init; }

    /// <summary>The last day whose income is worked out; <c>null</c> before the first (fund-income R9, R28).</summary>
    public required DateOnly? IncomeThrough { get; init; }

    /// <summary>The last day whose income is attributed to the unit holders; <c>null</c> before the first (fund-tax R9, R42).</summary>
    public required DateOnly? AttributedThrough { get; init; }

    /// <summary>The fund tax quarters that are not applied, or whose payment is due (fund-tax R30, R42).</summary>
    public required int OpenFundTaxQuarters { get; init; }

    /// <summary>The rows of the target investment mix of today (UTC); <c>null</c> for a fund with none (fund-update R7, R46).</summary>
    public required IReadOnlyList<TargetInvestmentMixRowDto>? TargetInvestmentMix { get; init; }

    /// <summary>The latest quarter end whose fund update is released; <c>null</c> for a fund with none (fund-update R42).</summary>
    public required DateOnly? LatestFundUpdate { get; init; }

    /// <summary>The last day whose limits are checked; <c>null</c> before the first and for a fund with no unit (fund-limits R8, R34).</summary>
    public required DateOnly? LimitsCheckedThrough { get; init; }

    /// <summary>The limit breaches that are open (fund-limits R34).</summary>
    public required int OpenLimitBreaches { get; init; }

    /// <summary>The limit breaches that nobody assessed, without those that were withdrawn (fund-limits R34).</summary>
    public required int UnassessedLimitBreaches { get; init; }

    /// <summary>The fund accounts, sorted by currency.</summary>
    [JsonPropertyOrder(1)]
    public required IReadOnlyList<ManagedFundAccountDto> Accounts { get; init; }

    [JsonPropertyOrder(4)]
    public required string RowVersion { get; init; }
}

/// <summary>The fund read by itself: a list item has no bank account and no safekeeping account (R8).</summary>
public sealed class ManagedFundDetailDto : ManagedFundDto
{
    /// <summary>Fund-limits R34: the state of the latest quarter end of a fund that is a multi-rate PIE; <c>null</c> for one with none.</summary>
    public required PieRequirementsStateDto? PieRequirements { get; init; }

    /// <summary>R17: active and inactive.</summary>
    [JsonPropertyOrder(2)]
    public required IReadOnlyList<ManagedFundBankAccountDto> BankAccounts { get; init; }

    /// <summary>R18: active and inactive.</summary>
    [JsonPropertyOrder(3)]
    public required IReadOnlyList<ManagedFundSafekeepingAccountDto> SafekeepingAccounts { get; init; }
}

public sealed record ManagedFundAccountDto(Guid Id, string Currency, string Name, string Status);

public sealed record ManagedFundBankAccountDto(
    Guid Id, string Currency, string BankName, string AccountName, string AccountNumber, bool IsActive);

public sealed record ManagedFundSafekeepingAccountDto(
    Guid Id, string Currency, string CustodianName, string AccountName, string AccountNumber, bool IsActive);

/// <summary>Fund-units R41: the unit of a fund. <c>HeldDate</c> is the day whose price is held, <c>LastPrice</c> the latest
/// published price, and <c>UnitsOnIssue</c> the units over every line of the register. Fund-dealing R45: <c>DealtThrough</c> is
/// the last day whose instructions are dealt, and <c>WaitingInstructions</c> how many wait for a price.
/// Fund-pricing-errors R44: <c>OpenPricingErrors</c> counts the pricing errors that still wait for something.</summary>
public sealed record ManagedFundUnitDto(
    Guid InstrumentId,
    string Symbol,
    decimal LaunchPrice,
    DateOnly? PricedThrough,
    DateOnly? HeldDate,
    UnitPriceOfDayDto? LastPrice,
    decimal UnitsOnIssue,
    DateOnly? DealtThrough,
    int WaitingInstructions,
    int OpenPricingErrors);

/// <summary>Fund-charges R40: the rate of a day and the first day of its row.</summary>
public sealed record ManagedFundFeeDto(decimal RatePercent, DateOnly EffectiveFrom);

public sealed record CreatedManagedFundDto(Guid Id);
