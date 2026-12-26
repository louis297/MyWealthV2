using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation;

/// <summary>Fund-dealing R37, R38: the request side of the Unit Confirmation. It is made by an event only, for every Customer of a
/// Tenant that has the grant, so it reads no choice of a Customer.</summary>
public sealed class CustomerUnitConfirmationReportRequests : IEventReportRequests
{
    public const string ReportCode = "customer-unit-confirmation";

    public string Code => ReportCode;

    public bool ReadsChoice => false;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first (R37).</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Unit Confirmation is made by an event only.");

    /// <summary>A dealt instruction does not change, so its document can always be made again.</summary>
    public Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken) => Task.CompletedTask;
}
