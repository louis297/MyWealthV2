using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.FundExitNotice;

/// <summary>Fund-tax-statements R23: the request side of the Fund Exit Notice. It is made by an event, or for a quarter by the route of
/// R26, for every unit holder who left, so it reads no choice of a Customer.</summary>
public sealed class FundExitNoticeReportRequests : IEventReportRequests
{
    public const string ReportCode = "customer-fund-exit-notice";

    public string Code => ReportCode;

    public bool ReadsChoice => false;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first.</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Fund Exit Notice is made by an event only.");

    /// <summary>What a notice prints of an applied line does not change, so it can always be made again.</summary>
    public Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken) => Task.CompletedTask;
}
