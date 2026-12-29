using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>
/// Fund-tax R13 to R17: works out the next tax quarter of one managed fund from the attributions of its days, the tax profile and the
/// investor rate notices of each Customer as they are now. Called by the attribution step only. Reads ignore the tenant filter and name
/// the Tenant themselves.
/// </summary>
internal sealed class WorkOutFundTaxQuarter(IApplicationDbContext db, TimeProvider time)
{
    /// <summary>R13, R14: stores the next quarter in one database transaction under the lock on the fund row, and returns its status; none
    /// when the one before it is not applied, a day of it is not attributed, the fund has no unit, or its last PIE day is before
    /// it.</summary>
    public async Task<FundTaxQuarterStatus?> WorkOutAsync(
        ManagedFund fund, FundTaxSettings settings, int runId, CancellationToken cancellationToken)
    {
        FundTaxQuarterStatus? stored = null;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();
            stored = null;
            await db.LockManagedFundAsync(fund.Id, token);
            var locked = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == fund.Id && row.TenantId == fund.TenantId, token);
            var before = await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
                .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
                .OrderByDescending(row => row.To)
                .FirstOrDefaultAsync(token);
            if (!locked.HasUnit || before is { Status: not FundTaxQuarterStatus.Applied })
            {
                return;
            }

            // Fund-limits R25: no quarter follows the one of the last PIE day.
            var first = before?.To.AddDays(1) ?? settings.MultiRatePieFrom;
            if (!settings.IsTaxedOn(first))
            {
                return;
            }

            var period = FundTaxRules.QuarterOf(first, settings.MultiRatePieFrom, settings.MultiRatePieTo);
            if (locked.AttributedThrough is not { } through || through < period.To)
            {
                return;
            }

            var days = db.FundAttributions.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date >= period.From && row.Date <= period.To);
            var quarter = FundTaxQuarter.WorkOut(
                locked, period, complete: !await days.AnyAsync(row => !row.Complete, token),
                await LinesAsync(days, period, before, token), runId, time.GetUtcNow());
            quarter.CreatedBy = SystemActor.Name;
            db.FundTaxQuarters.Add(quarter);
            await db.SaveChangesAsync(token);
            stored = quarter.Status;
        }, cancellationToken);
        return stored;
    }

    /// <summary>R14: one for each Account with an attribution line in the quarter.</summary>
    private async Task<List<FundTaxLineInput>> LinesAsync(
        IQueryable<FundAttribution> days, FundTaxPeriod period, FundTaxQuarter? before, CancellationToken cancellationToken)
    {
        var sums = await (
                from line in db.FundAttributionLines.IgnoreQueryFilters()
                join day in days on line.FundAttributionId equals day.Id
                group line by line.AccountId into account
                select new
                {
                    AccountId = account.Key,
                    Amount = account.Sum(line => line.Amount),
                    Imputation = account.Sum(line => line.ImputationCredit),
                    ForeignTax = account.Sum(line => line.ForeignTaxCredit)
                })
            .ToListAsync(cancellationToken);
        var accountIds = sums.Select(row => row.AccountId).ToList();
        var customers = await db.Accounts.IgnoreQueryFilters()
            .Where(row => accountIds.Contains(row.Id))
            .Select(row => new { row.Id, CustomerId = row.CustomerId!.Value })
            .ToDictionaryAsync(row => row.Id, row => row.CustomerId, cancellationToken);
        var rates = await InvestorRates.OfQuarterAsync(db, customers.Values.Distinct().ToList(), period.To, cancellationToken);

        // R16: foreign tax does not pass the end of a tax year.
        var carried = before is not null && before.TaxYear == period.TaxYear
            ? before.Lines.ToDictionary(line => line.AccountId, line => line.CarriedToNextQuarter)
            : [];
        return
        [
            .. sums.Select(row => new FundTaxLineInput(
                row.AccountId, customers[row.AccountId], rates[customers[row.AccountId]], row.Amount, row.Imputation, row.ForeignTax,
                carried.GetValueOrDefault(row.AccountId)))
        ];
    }
}

/// <summary>Fund-tax R6: the rate of each of several Customers for a quarter, from their profiles and notices as they are now.</summary>
internal static class InvestorRates
{
    public static async Task<IReadOnlyDictionary<int, InvestorRate>> OfQuarterAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> customerIds, DateOnly to, CancellationToken cancellationToken)
    {
        var profiles = await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
            .Where(row => customerIds.Contains(row.UserId))
            .ToDictionaryAsync(row => row.UserId, cancellationToken);
        var notices = (await db.InvestorRateNotices.IgnoreQueryFilters().AsNoTracking()
                .Where(row => customerIds.Contains(row.UserId))
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.UserId);
        return customerIds.ToDictionary(
            id => id,
            id => PrescribedInvestorRates.OfQuarter(profiles.GetValueOrDefault(id) ?? CustomerTaxProfile.NotProvided, notices[id], to));
    }
}
