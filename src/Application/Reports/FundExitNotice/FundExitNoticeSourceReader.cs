using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundExitNotice;

/// <summary>Fund-tax-statements R24: what a Fund Exit Notice reads: the tax line with its quarter, the fund with its unit and its IRD
/// number, the holder and the firm details. No other line, no balance and no holding. Every read names the Tenant of the
/// execution.</summary>
public sealed class FundExitNoticeSourceReader(IApplicationDbContext db)
{
    /// <summary>The sources of the notice of <paramref name="snapshot"/>, or null when the Tenant has no such line of who left, or its
    /// Account is not the Customer's.</summary>
    public async Task<FundExitNoticeSources?> ReadAsync(int tenantId, FundExitNoticeSnapshot snapshot, CancellationToken cancellationToken)
    {
        var line = await db.FundTaxLines.IgnoreQueryFilters().AsNoTracking().Include(row => row.FundTaxQuarter)
            .SingleOrDefaultAsync(
                row => row.TenantId == tenantId && row.PublicId == snapshot.FundTaxLineId && row.Outcome == FundTaxLineOutcome.Exited
                       && row.FundTaxQuarter.Status == FundTaxQuarterStatus.Applied,
                cancellationToken);
        var found = line is null
            ? null
            : await (
                    from account in db.Accounts.IgnoreQueryFilters().AsNoTracking()
                    join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                    join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on account.TenantId equals tenant.Id
                    from fund in db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                    join unit in db.Instruments.IgnoreQueryFilters().AsNoTracking() on (int?)fund.Id equals unit.ManagedFundId
                    join settings in db.FundTaxSettings.IgnoreQueryFilters().AsNoTracking() on fund.Id equals settings.ManagedFundId
                    where account.Id == line.AccountId && account.TenantId == tenantId && customer.PublicId == snapshot.CustomerId
                          && fund.Id == line.FundTaxQuarter.ManagedFundId && fund.TenantId == tenantId
                    select new { account, customer, tenant, fund, unit.Symbol, settings })
                .SingleOrDefaultAsync(cancellationToken);
        if (line is null || found is null)
        {
            return null;
        }

        var holder = (await UnitHolderParticularsReader.ReadAsync(db, tenantId, [found.customer], cancellationToken))[found.customer.Id];
        var held = await db.CustomerTaxProfiles.IgnoreQueryFilters()
            .AnyAsync(row => row.TenantId == tenantId && row.UserId == found.customer.Id && row.IrdNumberHeld, cancellationToken);
        return new FundExitNoticeSources(
            found.tenant.Name, found.tenant.FirmDetails, holder.Name, holder.IrdNumber, held, found.account.Name, found.fund.Name, found.Symbol,
            found.settings.IrdNumber, CertificateReference.Of(found.account.DepositReference!, line.FundTaxQuarter.TaxYear),
            found.fund.BaseCurrency.Trim(), line);
    }
}
