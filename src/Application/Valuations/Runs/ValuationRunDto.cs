namespace MyWealthV2.Application.Valuations.Runs;

/// <summary>Valuation-run R22, fund-valuation R22, fund-units R37, fund-dealing R22, fund-charges R24,
/// fund-pricing-errors R31 and fund-income R26: the run item; a list item carries the same.</summary>
public sealed record ValuationRunDto(
    Guid Id,
    DateOnly ThroughDate,
    string Trigger,
    ValuationRunPersonDto? RanBy,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int AccountsProcessed,
    int AccountsFailed,
    int DaysValued,
    int DaysIncomplete,
    int FundsProcessed,
    int FundsFailed,
    int FundsWaiting,
    int FundDaysValued,
    int FundDaysIncomplete,
    int AccountsWaiting,
    int UnitPricesPublished,
    int UnitPricesHeld,
    int InstructionsDealt,
    int InstructionsRejected,
    int FundChargePayments,
    int PricingErrorsApplied,
    int FundIncomeDays,
    int FundIncomeDaysIncomplete,
    int FundsIncomeWaiting,
    int FundAttributionDays,
    int FundTaxQuartersWorkedOut,
    int FundTaxQuartersHeld,
    int FundTaxLinesApplied,
    int FundLimitChecks,
    int FundLimitBreachesOpened,
    int FundLimitBreachesEnded);

public sealed record ValuationRunPersonDto(Guid Id, string Name);

public sealed record CreatedValuationRunDto(Guid Id);
