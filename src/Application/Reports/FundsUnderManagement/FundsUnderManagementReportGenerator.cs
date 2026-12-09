using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The Funds Under Management Report (docs/features/funds-under-management-report.md R27–R31): the snapshot bound again
/// with the clock of the job and the check that the firm is valued through its last day; one read of the movement of the
/// whole Tenant; the Tenant's name, the decimal places of the currencies and the symbol of each Instrument of a security
/// flow among the largest payments; then the content and the PDF. A refusal of either check, and figures that do not add
/// up (R29), end the execution as refused with the message, and no file is written. It writes nothing but the result
/// file the job stores.
/// </summary>
public sealed class FundsUnderManagementReportGenerator(
    IApplicationDbContext db,
    IFundsUnderManagementMovement movement,
    ICurrencyCatalog currencies,
    TimeProvider time) : IReportGenerator
{
    public string Code => FundsUnderManagementBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var generatedAt = time.GetUtcNow();

        // R27: the snapshot by the clock of the job, and the last day stored.
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var snapshot = FundsUnderManagementBinder.Bind(parameters.RootElement, LedgerDay.Of(generatedAt));
        await TenantValuation.EnsureValuedThroughAsync(db, execution.TenantId, snapshot.To, cancellationToken);
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
                         .SingleOrDefaultAsync(row => row.Id == execution.TenantId, cancellationToken)
                     ?? throw new InvalidOperationException("Tenant was not found.");

        // R28: the platform time just before the one read is the instant the figures were read.
        var readAt = time.GetUtcNow();
        var read = await movement.ForPeriodAsync(
            tenant, FundsUnderManagementScope.Firm(db, tenant.Id), snapshot.From, snapshot.To, byAdviser: true, cancellationToken);

        var instrumentIds = read.LargestFlows.In.Concat(read.LargestFlows.Out)
            .Select(flow => flow.InstrumentId)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var symbols = instrumentIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                .Where(instrument => instrument.TenantId == tenant.Id && instrumentIds.Contains(instrument.PublicId))
                .ToDictionaryAsync(instrument => instrument.PublicId, instrument => instrument.Symbol, cancellationToken);
        var places = read.Currencies.Select(row => row.Currency)
            .Append(read.ReportingCurrency)
            .Distinct()
            .ToDictionary(code => code, code => currencies.TryGet(code)?.DecimalPlaces ?? 2);

        var content = FundsUnderManagementReport.Build(
            read, new FundsUnderManagementNames(tenant.Name, symbols, places), snapshot, generatedAt, readAt);

        // R29: a report whose figures do not add up is not written.
        if (content.CheckFailure is { } failure)
            throw new ValidationException([new ValidationFailure("report", failure)]);

        return FundsUnderManagementPdf.Render(content);
    }
}
