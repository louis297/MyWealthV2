using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// Trade-confirmation R1, R5: the request side of the Trade Confirmation. It is made by an event only, so it has an
/// event side and no request by hand, no schedule and no batch.
/// </summary>
public sealed class CustomerTradeConfirmationReportRequests : IEventReportRequests
{
    public const string ReportCode = "customer-trade-confirmation";

    public string Code => ReportCode;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first (R1).</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Trade Confirmation is made by an event only.");

    public Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
