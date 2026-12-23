using System.Text.Json;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>Advice-document R1, R8: the request side of the Advice Document. It is made by an event only, for every Customer
/// of a Tenant that has the grant, so it reads no choice of a Customer.</summary>
public sealed class CustomerAdviceDocumentReportRequests : IEventReportRequests
{
    public const string ReportCode = "customer-advice-document";

    public string Code => ReportCode;

    public bool ReadsChoice => false;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first (R1).</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Advice Document is made by an event only.");

    public Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken) => Task.CompletedTask;
}
