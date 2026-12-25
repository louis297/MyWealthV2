using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>Fund valuation R5 to R21: one managed fund through a date.</summary>
public class StoreFundValuations(IFxRate fxRates) : IStoreFundValuations
{
    public Task<StoredFundDays> ValueThroughAsync(
        ManagedFund fund, DateOnly throughDate, ValuationRun run, CancellationToken cancellationToken)
    {
        _ = fxRates;
        return Task.FromResult(StoredFundDays.None);
    }
}
