using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The request side of one catalog report (reports §7.1): it binds the <c>parameters</c> of a request on <c>webapi</c>
/// and checks the caller's scope, so that the shared pipeline never branches on a report code. Its
/// <see cref="IReportGenerator"/> makes the result on <c>worker</c>.
/// </summary>
public interface IReportRequests
{
    string Code { get; }

    /// <summary>
    /// Binds a manual request: a 400 on a parameter, a 404 out of the caller's scope. Returns the parameter snapshot
    /// stored on the execution and its <c>asOf</c>, if the report has one.
    /// </summary>
    Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken);
}

public sealed record ReportRequestBinding(string SnapshotJson, DateTimeOffset? AsOf = null);

/// <summary>The signed-in caller of a report request, after the pipeline has checked the role and the Tenant.</summary>
public sealed record ReportCaller(ICurrentUser User, int TenantId, UserRole Role);

public interface IReportRequestsRegistry
{
    IReportRequests? Find(string code);
}

public sealed class ReportRequestsRegistry(IEnumerable<IReportRequests> requests) : IReportRequestsRegistry
{
    public IReportRequests? Find(string code) =>
        requests.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));
}
