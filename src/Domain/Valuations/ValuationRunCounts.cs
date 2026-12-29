namespace MyWealthV2.Domain.Valuations;

/// <summary>What one valuation run did: the accounts (valuation-run R13) and then the managed funds (fund-valuation
/// R22).</summary>
/// <param name="FundsProcessed">The funds that had at least one day to value or to deal, a failed or a waiting one included, and
/// those whose payment step or whose income failed (fund-charges R24, fund-income R25).</param>
/// <param name="FundsWaiting">The funds that stopped at a day for which an account has no stored valuation, or because the
/// price of the day before is held (fund-units R35).</param>
/// <param name="AccountsWaiting">The Accounts that stopped at a day because they hold a unit whose price of that day is not
/// settled (fund-units R36, R37).</param>
/// <param name="UnitPricesPublished">The unit prices that the run worked out and published (fund-units R37).</param>
/// <param name="UnitPricesHeld">The unit prices that the run worked out and held back (fund-units R37).</param>
/// <param name="InstructionsDealt">The applications and redemptions that the run dealt (fund-dealing R22).</param>
/// <param name="InstructionsRejected">Those that it rejected, since there was no unit to move (fund-dealing R17, R22).</param>
/// <param name="FundChargePayments">The payments of a management fee that the run stored (fund-charges R24).</param>
/// <param name="PricingErrorsApplied">The pricing errors that the run applied (fund-pricing-errors R31).</param>
/// <param name="FundIncomeDays">The fund incomes that the run stored (fund-income R26).</param>
/// <param name="FundIncomeDaysIncomplete">Of those, the ones that are not complete (fund-income R20).</param>
/// <param name="FundsIncomeWaiting">The funds whose income stopped at an Instrument that nobody has classified (fund-income
/// R21).</param>
/// <param name="FundAttributionDays">The days of income that the run attributed to unit holders (fund-tax R26).</param>
/// <param name="FundTaxQuartersWorkedOut">The fund tax quarters that it worked out (fund-tax R26).</param>
/// <param name="FundTaxQuartersHeld">Of those, the ones that it stored as held (fund-tax R18).</param>
/// <param name="FundTaxLinesApplied">The unit holder tax lines that it applied (fund-tax R26).</param>
/// <param name="FundLimitChecks">The fund limit checks that it stored (fund-limits R13).</param>
/// <param name="FundLimitBreachesOpened">The limit breaches that those checks opened (fund-limits R13).</param>
/// <param name="FundLimitBreachesEnded">The limit breaches that those checks ended (fund-limits R13).</param>
public sealed record ValuationRunCounts(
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
    int FundIncomeDays = 0,
    int FundIncomeDaysIncomplete = 0,
    int FundsIncomeWaiting = 0,
    int FundAttributionDays = 0,
    int FundTaxQuartersWorkedOut = 0,
    int FundTaxQuartersHeld = 0,
    int FundTaxLinesApplied = 0,
    int FundLimitChecks = 0,
    int FundLimitBreachesOpened = 0,
    int FundLimitBreachesEnded = 0);
