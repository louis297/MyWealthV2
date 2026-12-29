using System.Data;
using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.LimitBreach;

/// <summary>The generator of the Limit Breach Report (docs/features/fund-limits.md R28): one read at SNAPSHOT, then the words and the PDF. It
/// forms no figure and writes nothing.</summary>
public sealed class LimitBreachReportGenerator(LimitBreachSourceReader sources, TimeProvider time) : IReportGenerator
{
    public string Code => LimitBreachReportRequests.ReportCode;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var (managedFundId, quarterEnd) = FundQuarterParameters.Bind(parameters.RootElement);
        var read = await sources.ReadAsync(execution.TenantId, managedFundId, quarterEnd, cancellationToken);
        return LimitBreachPdf.Render(LimitBreachReport.Build(read, time.GetUtcNow()));
    }
}

/// <summary>R28: what a Limit Breach Report reads, in one database transaction at SNAPSHOT. A quarter that is not checked is refused with the
/// words of the request.</summary>
public sealed class LimitBreachSourceReader(IApplicationDbContext db, TimeProvider time)
{
    public async Task<LimitBreachReportSources> ReadAsync(int tenantId, Guid managedFundId, DateOnly quarterEnd, CancellationToken cancellationToken)
    {
        LimitBreachReportSources? read = null;
        await db.ExecuteInTransactionAsync(
            IsolationLevel.Snapshot,
            async token => read = await ReadInSnapshotAsync(tenantId, managedFundId, quarterEnd, token),
            cancellationToken);
        return read!;
    }

    private async Task<LimitBreachReportSources> ReadInSnapshotAsync(
        int tenantId, Guid managedFundId, DateOnly quarterEnd, CancellationToken cancellationToken)
    {
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == managedFundId, cancellationToken)
                   ?? throw FundQuarterParameters.FundNotFound();
        if (LimitBreachReportRequests.Refusal(fund, quarterEnd, UnitPricingSettingsRules.Today(time)) is { } refusal)
        {
            throw refusal;
        }

        var details = await db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(row => row.Id == tenantId)
            .Select(row => new { row.Name, row.FirmDetails }).SingleAsync(cancellationToken);
        var symbol = await db.Instruments.IgnoreQueryFilters().Where(row => row.TenantId == tenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Symbol).SingleAsync(cancellationToken);
        var settings = await FundUpdateSettingsReader.FindAsync(db, tenantId, fund.Id, cancellationToken);
        var breaches = await FundLimitReader.Breaches(db, fund).Include(row => row.Assessments)
            .Where(row => row.Group == FundLimitGroup.InvestmentPolicy && row.FirstDay <= quarterEnd)
            .OrderBy(row => row.FirstDay).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var from = FundTaxRules.QuarterOf(quarterEnd).From;
        var ranges = FundLimitReader.Checks(db, fund).Where(row => row.Date >= from && row.Date <= quarterEnd)
            .Where(row => row.Lines.Any(line => line.Kind == FundLimitKind.MixRange));
        return new LimitBreachReportSources(
            [
                details.FirmDetails.Name ?? details.Name, .. details.FirmDetails.AddressLines,
                .. new[] { details.FirmDetails.Contact, details.FirmDetails.Note }.OfType<string>()
            ],
            fund.Name, symbol, settings?.SchemeName, fund.BaseCurrency.Trim(), quarterEnd, [.. breaches.Where(row => row.IsOfQuarter(quarterEnd))],
            await ranges.CountAsync(row => row.Lines.Any(line => line.Reason == FundLimitReason.ValuationIncomplete), cancellationToken),
            await ranges.AnyAsync(cancellationToken),
            await FundTaxSettingsReader.Of(db, fund).AnyAsync(cancellationToken));
    }
}
