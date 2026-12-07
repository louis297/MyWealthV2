using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports.CustomerTransactions;

/// <summary>The request side of the Customer Transactions Report: a Customer inside the caller's scope.</summary>
public sealed class CustomerTransactionsReportRequests(IApplicationDbContext db) : IReportRequests
{
    public string Code => CustomerTransactionsBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = CustomerTransactionsBinder.Bind(parameters);
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
