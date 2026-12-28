using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R45: a quarter end of a fund. <c>NotReady</c> is <c>null</c>, <c>NoPrice</c>, <c>NotDealt</c> or
/// <c>NotAttributed</c>.</summary>
public sealed record FundUpdateQuarterDto(DateOnly QuarterEnd, bool Ready, string? NotReady, FundUpdateCurrentReleaseDto? Release);

/// <summary>Fund-update R40, R45: the release that others read.</summary>
public sealed record FundUpdateCurrentReleaseDto(Guid Id, Guid ExecutionId, UnitPricePersonDto ReleasedBy, DateTimeOffset ReleasedAt);

/// <summary>Fund-update R45, §8.1: the figures of a quarter end. Every part from <c>Fund</c> to <c>Missing</c> is <c>null</c> while the quarter
/// end is not ready.</summary>
public sealed record FundUpdateDto(
    Guid ManagedFundId,
    string Name,
    string Symbol,
    string Currency,
    DateOnly QuarterEnd,
    bool Ready,
    string? NotReady,
    FundUpdateValueDto? Fund,
    FundUpdateReturnsDto? Returns,
    IReadOnlyList<FundYearReturn>? YearlyReturns,
    FundReturnSinceStart? SinceStart,
    FundPeriodReturn? LastTenYears,
    FundChargesDto? FundCharges,
    FundReturnExample? Example,
    FundActualMixDto? ActualMix,
    FundUpdateTargetMixDto? TargetMix,
    FundTopAssetsDto? TopAssets,
    FundRiskIndicatorDto? RiskIndicator,
    object? MarketIndex,
    IReadOnlyList<FundReturnPricingErrorDto>? PricingErrors,
    IReadOnlyList<string>? Notes,
    IReadOnlyList<string>? Missing,
    FundUpdateSettingsDto Settings,
    IReadOnlyList<FundUpdateReleaseDto> Releases);

/// <summary>Fund-update R18.</summary>
public sealed record FundUpdateValueDto(
    decimal NetAssetValue, decimal TotalValue, bool ValuationComplete, DateOnly StartDate, DateOnly FirstPriceDay);

/// <summary>Fund-update R19.</summary>
public sealed record FundUpdateReturnsDto(string AfterTaxStatus, DateOnly? TaxFrom, FundPeriodReturn? PastYear, FundPeriodReturn? FiveYears);

/// <summary>Fund-update R21.</summary>
public sealed record FundChargesDto(
    DateOnly From,
    DateOnly To,
    int Days,
    bool Estimate,
    bool Complete,
    decimal AverageNetAssetValue,
    decimal ManagementFee,
    decimal Expenses,
    decimal? TotalPercent,
    decimal? ManagementAndAdministrationPercent,
    decimal? ManagersBasicFeePercent,
    decimal? OtherManagementAndAdministrationPercent,
    decimal? PerformanceBasedFeesPercent);

/// <summary>Fund-update R23.</summary>
public sealed record FundActualMixDto(decimal Total, bool Complete, IReadOnlyList<FundCategoryValueDto> Categories);

public sealed record FundCategoryValueDto(string Category, decimal Value, decimal? Percent);

/// <summary>Fund-update R24.</summary>
public sealed record FundUpdateTargetMixDto(Guid Id, DateOnly? EffectiveFrom, IReadOnlyList<TargetInvestmentMixRowDto> Rows);

/// <summary>Fund-update R25.</summary>
public sealed record FundTopAssetsDto(decimal? TotalPercent, IReadOnlyList<FundTopAssetDto> Items);

public sealed record FundTopAssetDto(
    string Name, string? Symbol, Guid? InstrumentId, string? Country, string Type, decimal Value, decimal? PercentOfNetAssetValue);

/// <summary>Fund-update R26, R27.</summary>
public sealed record FundRiskIndicatorDto(
    int? Category, decimal? AnnualisedStandardDeviationPercent, int Weeks, DateOnly From, DateOnly To, string Basis, StatedRiskCategoryDto? Stated);

/// <summary>Fund-update R45: a release of a quarter end, current or not.</summary>
public sealed record FundUpdateReleaseDto(
    Guid Id,
    Guid ExecutionId,
    bool Current,
    UnitPricePersonDto ReleasedBy,
    DateTimeOffset ReleasedAt,
    DateTimeOffset? ReplacedAt,
    FundUpdateWithdrawalDto? Withdrawn);

/// <summary>Fund-update R41.</summary>
public sealed record FundUpdateWithdrawalDto(string Reason, UnitPricePersonDto By, DateTimeOffset At);
