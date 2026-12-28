using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>The one place a fund valuation is stored (docs/features/fund-valuation.md §7).</summary>
public interface IStoreFundValuations
{
    /// <summary>R5, R6, R15 to R21: values and stores <paramref name="fund"/> for each day after its valued-through date, or
    /// from its start day, up to <paramref name="throughDate"/>, one database transaction per day, which also settles the
    /// price of the day for a fund with a unit (fund-units R34). The instructions of a day are dealt right after it, and first of
    /// all when the last run or a decision left them (fund-dealing R13). The fund waits at a day for which an account has no stored
    /// valuation, or while the price of the day before is held (fund-units R35). A failure stops the fund at that day and is
    /// returned, not thrown.</summary>
    Task<StoredFundDays> ValueThroughAsync(ManagedFund fund, DateOnly throughDate, ValuationRun run, CancellationToken cancellationToken);
}

/// <summary>What <see cref="IStoreFundValuations.ValueThroughAsync"/> did for one fund: whether it had a day to value or to deal, the
/// days it stored and how many of them were incomplete, the unit prices it published and held back, the day it waits at and
/// whether that is for a held price (fund-units R35), the day and error it stopped at, the instructions it dealt and
/// rejected (fund-dealing R22), the pricing errors it applied (fund-pricing-errors R31), and the tax lines it applied (fund-tax
/// R26).</summary>
public sealed record StoredFundDays(
    bool HadDays,
    int Valued,
    int Incomplete,
    int PricesPublished = 0,
    int PricesHeld = 0,
    DateOnly? WaitsAt = null,
    bool PriceIsHeld = false,
    DateOnly? FailedDay = null,
    Exception? Failure = null,
    int InstructionsDealt = 0,
    int InstructionsRejected = 0,
    int PricingErrorsApplied = 0,
    int TaxLinesApplied = 0)
{
    public static readonly StoredFundDays None = new(false, 0, 0);
}
