using MyWealthV2.Domain.Reports;
using System.Globalization;
using System.Text;
using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Commands.RequestReportBatch;

/// <summary>Report-batches R1, R4–R6: a TenantAdmin asks for one report for every Customer it applies to.</summary>
[Authorize(Policy = Policies.ReportsTenantCreate)]
public class RequestReportBatchCommand : IRequest<Guid>
{
    public Guid ReportId { get; set; }

    public JsonElement Parameters { get; set; }
}

public class RequestReportBatchCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportScheduler scheduler,
    IReportRequestsRegistry registry,
    TimeProvider time)
    : IRequestHandler<RequestReportBatchCommand, Guid>
{
    public async Task<Guid> Handle(RequestReportBatchCommand request, CancellationToken cancellationToken)
    {
        if (request.Parameters.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException([new ValidationFailure("parameters", "parameters must be an object.")]);
        }

        if (Encoding.UTF8.GetByteCount(request.Parameters.GetRawText()) > ReportScheduleRules.MaxParametersBytes)
        {
            throw new ValidationException([new ValidationFailure("parameters", "parameters must be 8 KB or smaller.")]);
        }

        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var personId = currentUser.Person?.Id ?? throw new ForbiddenAccessException();

        // R4: active, granted, allowing manual, and with a batch side; otherwise 404.
        var report = await db.Reports.AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == request.ReportId, cancellationToken)
                     ?? throw new NotFoundException("Report", request.ReportId);
        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        var allowsManual = TenantReportGrantDto.ParseTriggers(report.AllowedTriggers).Contains("manual", StringComparer.Ordinal);
        var requests = registry.FindBatch(report.Code);
        if (!report.IsActive || !granted || !allowsManual || requests is null)
        {
            throw new NotFoundException("Report", request.ReportId);
        }

        // R5: the parameters and the clock.
        var binding = requests.BindBatch(request.Parameters, LedgerDay.Of(time.GetUtcNow()));

        // R6: an ended valuation run of the Tenant through the last day of the batch.
        var valued = await db.ValuationRuns.AsNoTracking()
            .AnyAsync(run => run.TenantId == tenantId && run.CompletedAt != null && run.ThroughDate >= binding.To, cancellationToken);
        if (!valued)
        {
            var to = binding.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            throw new ValidationException([new ValidationFailure("to", $"The accounts of the firm are not valued through {to} yet.")]);
        }

        var batch = ReportBatch.Queue(tenantId, report.Id, ReportTriggerKinds.Manual, binding.SnapshotJson, personId);
        db.ReportBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);
        scheduler.EnqueueBatch(batch.PublicId);
        return batch.PublicId;
    }
}
