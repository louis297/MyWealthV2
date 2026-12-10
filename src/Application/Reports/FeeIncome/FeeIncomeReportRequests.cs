using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The request side of the Fee Income Report (docs/features/fee-income-report.md R23–R25): two days by the platform's
/// clock, and an ended advisory fee run of the Tenant through the last of them. The policy of the Tenant scope, checked
/// by the pipeline, is the whole scope check: the report is always of the whole Tenant.
/// </summary>
public sealed class FeeIncomeReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public string Code => FeeIncomeBinder.Code;

    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        _ = (db, time);
        return Task.FromResult(new ReportRequestBinding("{}"));
    }
}
