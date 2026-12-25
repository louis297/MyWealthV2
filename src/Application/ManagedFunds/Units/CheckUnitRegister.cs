using System.Data;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>The register of one fund compared with the holdings of its unit (docs/features/fund-units.md R18).</summary>
public sealed record UnitRegisterCheckRow(int ManagedFundId, int InstrumentId, IReadOnlyList<UnitRegisterDifference> Differences);

public interface ICheckUnitRegister
{
    /// <summary>R18, R19: one row per fund with a unit of the Tenant, in the order of the funds; of one fund or for one
    /// Account when asked. Reads both sides at <c>SNAPSHOT</c>, in a database transaction of its own, and writes
    /// nothing.</summary>
    Task<IReadOnlyList<UnitRegisterCheckRow>> CheckAsync(
        int tenantId, int? managedFundId, int? accountId, CancellationToken cancellationToken);
}

/// <summary>Fund-units R18: the units of every Account over every line of the register, against the sum of its security legs
/// of the unit Instrument. Reads ignore the tenant filter and name the Tenant themselves, because the worker and a
/// SystemAdmin have none.</summary>
public sealed class CheckUnitRegister(IApplicationDbContext db) : ICheckUnitRegister
{
    public async Task<IReadOnlyList<UnitRegisterCheckRow>> CheckAsync(
        int tenantId, int? managedFundId, int? accountId, CancellationToken cancellationToken)
    {
        IReadOnlyList<UnitRegisterCheckRow> rows = [];
        await db.ExecuteInTransactionAsync(IsolationLevel.Snapshot, async token =>
        {
            var units = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ManagedFundId != null
                                                       && (managedFundId == null || row.ManagedFundId == managedFundId))
                .OrderBy(row => row.ManagedFundId)
                .Select(row => new { row.Id, ManagedFundId = row.ManagedFundId!.Value })
                .ToListAsync(token);
            var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && (managedFundId == null || row.ManagedFundId == managedFundId)
                                                       && (accountId == null || row.AccountId == accountId))
                .ToListAsync(token);
            var instruments = units.Select(unit => unit.Id).ToList();
            var holdings = await db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking()
                .Where(leg => leg.TenantId == tenantId && instruments.Contains(leg.InstrumentId)
                                                       && (accountId == null || leg.AccountId == accountId))
                .GroupBy(leg => new { leg.InstrumentId, leg.AccountId })
                .Select(group => new { group.Key.InstrumentId, group.Key.AccountId, Quantity = group.Sum(leg => leg.Quantity) })
                .ToListAsync(token);
            rows = units
                .Select(unit => new UnitRegisterCheckRow(unit.ManagedFundId, unit.Id, UnitRegister.Differences(
                    UnitRegister.UnitsOn(lines.Where(line => line.ManagedFundId == unit.ManagedFundId)),
                    holdings.Where(row => row.InstrumentId == unit.Id).ToDictionary(row => row.AccountId, row => row.Quantity))))
                .ToList();
        }, cancellationToken);
        return rows;
    }
}
