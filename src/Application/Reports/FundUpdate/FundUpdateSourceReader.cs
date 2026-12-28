using System.Data;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>What a Fund Update prints: the firm block, the fund, its figures of the quarter end and its settings, which are
/// <c>null</c> for a fund that has none (docs/features/fund-update.md R33, R34).</summary>
public sealed record FundUpdateSources(
    IReadOnlyList<string> FirmBlock, string FundName, string Symbol, string Currency, FundUpdateFigures Figures, FundUpdateSettings? Settings);

/// <summary>Fund-update R33: what a Fund Update reads, in one database transaction at SNAPSHOT. A quarter end that stopped being ready
/// since the request is refused with the words of the request.</summary>
public sealed class FundUpdateSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies, TimeProvider time)
{
    public async Task<FundUpdateSources> ReadAsync(int tenantId, Guid managedFundId, DateOnly quarterEnd, CancellationToken cancellationToken)
    {
        FundUpdateSources? read = null;
        await db.ExecuteInTransactionAsync(
            IsolationLevel.Snapshot,
            async token => read = await ReadInSnapshotAsync(tenantId, managedFundId, quarterEnd, token),
            cancellationToken);
        return read!;
    }

    private async Task<FundUpdateSources> ReadInSnapshotAsync(
        int tenantId, Guid managedFundId, DateOnly quarterEnd, CancellationToken cancellationToken)
    {
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == managedFundId, cancellationToken)
                   ?? throw FundUpdateBinder.FundNotFound();
        var state = await FundUpdateState.ReadAsync(db, fund, cancellationToken);
        if (FundUpdateBinder.Refusal(state, quarterEnd, UnitPricingSettingsRules.Today(time)) is { } refusal)
        {
            throw refusal;
        }

        var details = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(row => row.Id == tenantId)
            .Select(row => new { row.Name, row.FirmDetails }).SingleAsync(cancellationToken);
        var symbol = await db.Instruments.IgnoreQueryFilters().Where(row => row.TenantId == tenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Symbol).SingleAsync(cancellationToken);
        var settings = await FundUpdateSettingsReader.FindAsync(db, tenantId, fund.Id, cancellationToken);
        return new FundUpdateSources(
            [
                details.FirmDetails.Name ?? details.Name, .. details.FirmDetails.AddressLines,
                .. new[] { details.FirmDetails.Contact, details.FirmDetails.Note }.OfType<string>()
            ],
            fund.Name, symbol, fund.BaseCurrency.Trim(),
            await FundUpdateFiguresReader.ReadAsync(db, currencies, fund, quarterEnd, settings, cancellationToken), settings);
    }
}
