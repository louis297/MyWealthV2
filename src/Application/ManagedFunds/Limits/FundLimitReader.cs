using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>What the reads of the limits of a fund share (docs/features/fund-limits.md R31 to R34). Every query names the Tenant of the fund: a
/// SystemAdmin and the <c>worker</c> read it too.</summary>
internal static class FundLimitReader
{
    public static IQueryable<FundLimitCheck> Checks(IApplicationDbContext db, ManagedFund fund) =>
        db.FundLimitChecks.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);
}
