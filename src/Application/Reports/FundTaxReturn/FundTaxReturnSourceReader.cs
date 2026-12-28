using System.Data;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>Fund-tax-statements R41: what a Fund Tax Return Report reads, in one database transaction at SNAPSHOT: the tax year of the fund,
/// the return figures of each applied quarter, the records of the files made and the firm details. Every read names the Tenant of the
/// execution.</summary>
public sealed class FundTaxReturnSourceReader(IApplicationDbContext db)
{
    public async Task<FundTaxReturnSources> ReadAsync(int tenantId, Guid managedFundId, int taxYear, CancellationToken cancellationToken)
    {
        FundTaxReturnSources? read = null;
        await db.ExecuteInTransactionAsync(
            IsolationLevel.Snapshot,
            async token => read = await ReadInSnapshotAsync(tenantId, managedFundId, taxYear, token),
            cancellationToken);
        return read!;
    }

    private async Task<FundTaxReturnSources> ReadInSnapshotAsync(int tenantId, Guid managedFundId, int taxYear, CancellationToken cancellationToken)
    {
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == managedFundId, cancellationToken)
                   ?? throw FundTaxReturnBinder.FundNotFound();
        var year = (await UnitHolderTaxSummaries.YearsOfFundAsync(db, fund, [taxYear], cancellationToken)).SingleOrDefault();
        if (year?.Through is null)
        {
            throw FundTaxReturnBinder.NothingApplied(taxYear);
        }

        List<FundTaxReturnQuarter> quarters = [];
        foreach (var quarter in year.Quarters.Where(quarter => quarter.Status == FundTaxQuarterStatus.Applied))
        {
            quarters.Add(new FundTaxReturnQuarter(quarter, await QuarterReturnReader.ReadAsync(db, fund, quarter, cancellationToken)));
        }

        var details = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(row => row.Id == tenantId)
            .Select(row => new { row.Name, row.FirmDetails }).SingleAsync(cancellationToken);
        var symbol = await db.Instruments.IgnoreQueryFilters().Where(row => row.ManagedFundId == fund.Id).Select(row => row.Symbol)
            .SingleAsync(cancellationToken);
        var settings = await FundTaxSettingsReader.Of(db, fund).SingleAsync(cancellationToken);
        var withNumber = await FundTaxYearReader.WithIrdNumberAsync(db, fund, [year], cancellationToken);
        var files = await db.InlandRevenueFiles.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ManagedFundId == fund.Id && row.TaxYear == taxYear)
            .OrderBy(row => row.MadeAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        return new FundTaxReturnSources(
            [
                details.FirmDetails.Name ?? details.Name, .. details.FirmDetails.AddressLines,
                .. new[] { details.FirmDetails.Contact, details.FirmDetails.Note }.OfType<string>()
            ],
            fund.Name, symbol, fund.BaseCurrency.Trim(), settings.IrdNumber, settings.MultiRatePieFrom, year, quarters,
            year.Summaries.Count(summary => !withNumber.Contains(summary.CustomerUserId)), files);
    }
}
