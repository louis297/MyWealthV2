using System.Data;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>Fund-tax-statements R17: what a statement reads, in one database transaction at SNAPSHOT: the tax summaries of the Customer in
/// every fund, the funds, the holder, the tax profile and the firm details. No balance, no holding and no price but that of a line. Every
/// read names the Tenant of the execution.</summary>
public sealed class FundTaxStatementSourceReader(IApplicationDbContext db)
{
    public async Task<FundTaxStatementSources> ReadAsync(
        int tenantId, Guid customerId, int taxYear, DateOnly today, CancellationToken cancellationToken)
    {
        FundTaxStatementSources? read = null;
        await db.ExecuteInTransactionAsync(
            IsolationLevel.Snapshot,
            async token => read = await ReadInSnapshotAsync(tenantId, customerId, taxYear, today, token),
            cancellationToken);
        return read!;
    }

    private async Task<FundTaxStatementSources> ReadInSnapshotAsync(
        int tenantId, Guid customerId, int taxYear, DateOnly today, CancellationToken cancellationToken)
    {
        var customer = await db.Users.IgnoreQueryFilters().AsNoTracking()
                           .SingleOrDefaultAsync(
                               row => row.PublicId == customerId && row.TenantId == tenantId && row.Role == UserRole.Customer, cancellationToken)
                       ?? throw new InvalidOperationException("Customer is not in scope.");

        // R17: the check of the request again. A quarter that a run applies later is a new request.
        await FinalFundTaxYears.EnsureAsync(db, tenantId, customer.Id, taxYear, cancellationToken);
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
        var accountIds = await db.Accounts.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.CustomerId == customer.Id).Select(row => row.Id)
            .ToListAsync(cancellationToken);
        var rows = await UnitHolderTaxSummaries.OfAccountsAsync(db, tenantId, accountIds, taxYear, cancellationToken);
        var fundIds = rows.Select(row => row.Fund.Id).Distinct().ToList();
        var settings = await db.FundTaxSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && fundIds.Contains(row.ManagedFundId))
            .ToDictionaryAsync(row => row.ManagedFundId, cancellationToken);
        var holder = (await UnitHolderParticularsReader.ReadAsync(db, tenantId, [customer], cancellationToken))[customer.Id];
        var profile = await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
                          .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.UserId == customer.Id, cancellationToken)
                      ?? CustomerTaxProfile.NotProvided;
        var notices = await db.InvestorRateNotices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.UserId == customer.Id)
            .ToListAsync(cancellationToken);
        var register = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && accountIds.Contains(row.AccountId))
            .ToListAsync(cancellationToken);
        return new FundTaxStatementSources(
            tenant.Name, tenant.FirmDetails, holder.Name, holder.IrdNumber, profile.IrdNumberHeld, taxYear,
            PrescribedInvestorRates.OfQuarter(profile, notices, today),
            register.GroupBy(line => line.ManagedFundId).Any(fund => UnitRegister.UnitsOn(fund).Values.Any(units => units > 0m)),
            rows.Select(row => new FundTaxStatementFund(
                    row.Fund.Name, row.Symbol, settings[row.Fund.Id].IrdNumber, settings[row.Fund.Id].MultiRatePieFrom, row.Account.Name, row.Reference,
                    row.Summary))
                .ToList());
    }
}
