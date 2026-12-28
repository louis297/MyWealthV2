using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Reports.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>The request side of the Fund Tax Statement (docs/features/fund-tax-statements.md R15, R16).</summary>
public sealed class FundTaxStatementReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public const string ReportCode = "customer-fund-tax-statement";

    public string Code => ReportCode;

    /// <summary>R16: the form and the clock, then the scope, then whether the tax year of every fund of the Customer is final.</summary>
    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = CustomerTaxYearParameters.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        await FinalFundTaxYears.EnsureAsync(db, caller.TenantId, customer.Id, binding.TaxYear, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
