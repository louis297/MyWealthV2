using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Reports.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>The request side and the batch side of the Fund Tax Statement (docs/features/fund-tax-statements.md R15, R16, R18). Its batch
/// names a tax year and is for whoever was a unit holder in it; there is no schedule.</summary>
public sealed class FundTaxStatementReportRequests(IApplicationDbContext db, TimeProvider time) : IBatchReportRequests
{
    public const string ReportCode = "customer-fund-tax-statement";

    public string Code => ReportCode;

    /// <summary>R18: a statement is made once a year for each person the fund taxed, whatever their choice.</summary>
    public bool ReadsChoice => false;

    /// <summary>R16: the form and the clock, then the scope, then whether the tax year of every fund of the Customer is final.</summary>
    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = CustomerTaxYearParameters.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        await FinalFundTaxYears.EnsureAsync(db, caller.TenantId, customer.Id, binding.TaxYear, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }

    /// <summary>R18: the form and the clock, then whether the tax year of every fund of the Tenant is final. No check of a valuation run: a
    /// final year was valued through 31 March.</summary>
    public async Task<string> BindBatchAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken)
    {
        var binding = CustomerTaxYearParameters.BindBatch(parameters, LedgerDay.Of(time.GetUtcNow()));
        await FinalFundTaxYears.EnsureAsync(db, tenantId, customerId: null, binding.TaxYear, cancellationToken);
        return binding.SnapshotJson;
    }

    /// <summary>R18: every Customer, whatever their status, with a tax line in a quarter of the tax year.</summary>
    public async Task<IReadOnlyList<BatchCustomer>> BatchCustomersAsync(
        int tenantId, int reportId, string batchSnapshotJson, CancellationToken cancellationToken)
    {
        var taxYear = CustomerTaxYearParameters.TaxYearOfBatch(batchSnapshotJson);
        var lines = db.FundTaxLines.IgnoreQueryFilters().Where(line => line.TenantId == tenantId && line.FundTaxQuarter.TaxYear == taxYear);
        return await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == tenantId && lines.Any(line => line.CustomerUserId == user.Id))
            .OrderBy(user => user.Created).ThenBy(user => user.Id)
            .Select(user => new BatchCustomer(user.Id, user.PublicId))
            .ToListAsync(cancellationToken);
    }

    public string ExecutionSnapshot(string batchSnapshotJson, Guid customerId) =>
        CustomerTaxYearParameters.Snapshot(customerId, CustomerTaxYearParameters.TaxYearOfBatch(batchSnapshotJson));
}
