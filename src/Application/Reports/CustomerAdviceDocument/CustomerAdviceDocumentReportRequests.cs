using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>Advice-document R1, R8, R10: the request side of the Advice Document. It is made by an event only, for every Customer
/// of a Tenant that has the grant, so it reads no choice of a Customer.</summary>
public sealed class CustomerAdviceDocumentReportRequests(IApplicationDbContext db) : IEventReportRequests
{
    public const string ReportCode = "customer-advice-document";

    public string Code => ReportCode;

    public bool ReadsChoice => false;

    /// <summary>Never reached: the catalog row allows only the trigger <c>event</c>, so a request is 404 first (R1).</summary>
    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The Advice Document is made by an event only.");

    /// <summary>R10: no document of a withdrawn record is made again.</summary>
    public async Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        if (AdviceDocumentSnapshot.TryParse(execution.ParametersJson) is not { } snapshot)
        {
            return;
        }

        var status = await db.AdviceRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == execution.TenantId && row.PublicId == snapshot.AdviceRecordId)
            .Select(row => (AdviceRecordStatus?)row.Status)
            .SingleOrDefaultAsync(cancellationToken);
        if (status is { } found && AdviceDocumentRule.Refusal(found, null) == AdviceDocumentRule.WithdrawnMessage)
        {
            throw new ValidationException([new ValidationFailure("Status", CustomerAdviceDocumentReportGenerator.WithdrawnMessage)]);
        }
    }
}
