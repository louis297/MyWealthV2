using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The Fee Income Report (docs/features/fee-income-report.md R27–R31): the snapshot bound again with the clock of the
/// job and the check that the firm is accrued through its last day; one read of the fee income of the whole Tenant; the
/// Tenant's name and the decimal places of the currencies; then the content and the PDF. A refusal of either check, and
/// figures that do not add up (R29), end the execution as refused with the message, and no file is written. It writes
/// nothing but the result file the job stores.
/// </summary>
public sealed class FeeIncomeReportGenerator(
    IApplicationDbContext db,
    IFeeIncome feeIncome,
    ICurrencyCatalog currencies,
    TimeProvider time) : IReportGenerator
{
    public string Code => FeeIncomeBinder.Code;

    public async Task<byte[]> GenerateAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        var generatedAt = time.GetUtcNow();

        // R27: the snapshot by the clock of the job, and the last day accrued.
        using var parameters = JsonDocument.Parse(execution.ParametersJson);
        var snapshot = FeeIncomeBinder.Bind(parameters.RootElement, LedgerDay.Of(generatedAt));
        await TenantAdvisoryFee.EnsureAccruedThroughAsync(db, execution.TenantId, snapshot.To, cancellationToken);
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
                         .SingleOrDefaultAsync(row => row.Id == execution.TenantId, cancellationToken)
                     ?? throw new InvalidOperationException("Tenant was not found.");

        // R28: the platform time just before the one read is the instant the figures were read.
        var readAt = time.GetUtcNow();
        var read = await feeIncome.ForPeriodAsync(
            tenant, FundsUnderManagementScope.Firm(db, tenant.Id), snapshot.From, snapshot.To, byAdviser: true, cancellationToken);
        var places = read.Currencies.Select(row => row.Currency)
            .Append(read.ReportingCurrency)
            .Concat(read.ManagedFunds.Funds.Select(fund => fund.Currency))
            .Distinct()
            .ToDictionary(code => code, code => currencies.TryGet(code)?.DecimalPlaces ?? 2);

        var content = FeeIncomeReport.Build(read, new FeeIncomeNames(tenant.Name, places), snapshot, generatedAt, readAt);

        // R29: a report whose figures do not add up is not written.
        if (content.CheckFailure is { } failure)
            throw new ValidationException([new ValidationFailure("report", failure)]);

        return FeeIncomePdf.Render(content);
    }
}
