using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Instruments;

/// <summary>Fund-units R5: the managed funds whose units are among some Instruments that the caller may read.</summary>
internal static class UnitInstrumentFunds
{
    /// <summary>By the id of the fund; no read when none of them is a unit.</summary>
    public static async Task<IReadOnlyDictionary<int, ManagedFund>> ReadAsync(
        IApplicationDbContext db, IEnumerable<Instrument> instruments, CancellationToken cancellationToken)
    {
        var fundIds = instruments.Where(instrument => instrument.IsFundUnit).Select(instrument => instrument.ManagedFundId!.Value).ToList();
        return fundIds.Count == 0
            ? new Dictionary<int, ManagedFund>()
            : await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                .Where(fund => fundIds.Contains(fund.Id))
                .ToDictionaryAsync(fund => fund.Id, cancellationToken);
    }

    /// <summary>The fund the Instrument is the unit of, or none.</summary>
    public static ManagedFund? Of(this IReadOnlyDictionary<int, ManagedFund> funds, Instrument instrument) =>
        instrument.ManagedFundId is { } fundId ? funds[fundId] : null;
}
