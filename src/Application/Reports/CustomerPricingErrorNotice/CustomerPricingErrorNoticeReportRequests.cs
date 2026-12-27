using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice;

/// <summary>Fund-pricing-errors R37: the request side of the Pricing Error Notice. It is made by an event only, for every Account that
/// got too little, so it reads no choice of a Customer.</summary>
public sealed class CustomerPricingErrorNoticeReportRequests : IEventReportRequests
{
    public const string ReportCode = "customer-pricing-error-notice";

    public string Code => ReportCode;

    public bool ReadsChoice => false;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first.</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Pricing Error Notice is made by an event only.");

    /// <summary>What a notice prints of an applied error does not change, so it can always be made again.</summary>
    public Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken) => Task.CompletedTask;
}
