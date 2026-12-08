using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Queries.GetReportBatches;

/// <summary>Report-batches R23: the batches of the caller's Tenant, newest first.</summary>
[Authorize(Policy = Policies.ReportsTenantRead)]
public record GetReportBatchesQuery(int Page = 1, int PageSize = 20, Guid? ReportId = null) : IRequest<PagedList<ReportBatchDto>>;

public class GetReportBatchesQueryValidator : AbstractValidator<GetReportBatchesQuery>
{
    public GetReportBatchesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetReportBatchesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetReportBatchesQuery, PagedList<ReportBatchDto>>
{
    public async Task<PagedList<ReportBatchDto>> Handle(GetReportBatchesQuery request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        var batches = ReportBatchReader.Of(db, tenantId);
        if (request.ReportId is { } reportId)
        {
            batches = batches.Where(row => row.ReportPublicId == reportId);
        }

        var total = await batches.CountAsync(cancellationToken);
        var rows = await batches
            .OrderByDescending(row => row.Created)
            .ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedList<ReportBatchDto>
        {
            Items = await ReportBatchReader.ToDtosAsync(db, rows, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

/// <summary>Report-batches R24: one batch of the caller's Tenant.</summary>
[Authorize(Policy = Policies.ReportsTenantRead)]
public record GetReportBatchQuery(Guid Id) : IRequest<ReportBatchDto>;

public class GetReportBatchQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetReportBatchQuery, ReportBatchDto>
{
    public async Task<ReportBatchDto> Handle(GetReportBatchQuery request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new NotFoundException("ReportBatch", request.Id);
        var row = await ReportBatchReader.Of(db, tenantId).SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                  ?? throw new NotFoundException("ReportBatch", request.Id);
        return (await ReportBatchReader.ToDtosAsync(db, [row], cancellationToken)).Single();
    }
}

/// <summary>Report-batches R25: the items of a batch, by the Customer's name.</summary>
[Authorize(Policy = Policies.ReportsTenantRead)]
public record GetReportBatchItemsQuery(Guid Id, int Page = 1, int PageSize = 20, string? Status = null)
    : IRequest<PagedList<ReportBatchItemDto>>;

public class GetReportBatchItemsQueryValidator : AbstractValidator<GetReportBatchItemsQuery>
{
    public GetReportBatchItemsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetReportBatchItemsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetReportBatchItemsQuery, PagedList<ReportBatchItemDto>>
{
    private static readonly string[] Statuses = ["Queued", "Running", "Succeeded", "Failed"];

    public async Task<PagedList<ReportBatchItemDto>> Handle(GetReportBatchItemsQuery request, CancellationToken cancellationToken)
    {
        if (request.Status is { } wanted && !Statuses.Contains(wanted, StringComparer.Ordinal))
        {
            throw new ValidationException([
                new ValidationFailure(nameof(GetReportBatchItemsQuery.Status), "status must be Queued, Running, Succeeded or Failed.")
            ]);
        }

        var tenantId = currentUser.TenantId ?? throw new NotFoundException("ReportBatch", request.Id);
        var batchId = await db.ReportBatches.AsNoTracking()
                          .Where(row => row.PublicId == request.Id && row.TenantId == tenantId)
                          .Select(row => (int?)row.Id)
                          .SingleOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException("ReportBatch", request.Id);

        var items =
            from item in db.ReportBatchItems.AsNoTracking()
            join execution in db.ReportExecutions.AsNoTracking() on item.ExecutionId equals execution.Id
            join customer in db.Users.AsNoTracking() on item.CustomerId equals customer.Id
            where item.BatchId == batchId && item.TenantId == tenantId
                  && (request.Status == null || execution.Status == request.Status)
            select new { item.Id, CustomerId = customer.PublicId, CustomerName = customer.Name, ExecutionId = execution.PublicId,
                execution.Status, execution.FailureKind, execution.ErrorMessage };

        var total = await items.CountAsync(cancellationToken);
        var rows = await items
            .OrderBy(row => row.CustomerName)
            .ThenBy(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedList<ReportBatchItemDto>
        {
            Items = rows.Select(row => new ReportBatchItemDto
            {
                CustomerId = row.CustomerId,
                CustomerName = row.CustomerName,
                ExecutionId = row.ExecutionId,
                Status = row.Status,
                FailureKind = row.FailureKind,
                // R16: only a refusal is worded by the platform for a caller.
                FailureReason = row.FailureKind == ReportFailureKinds.Refused ? row.ErrorMessage : null
            }).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

/// <summary>A batch of the Tenant with its report, and the reads it shares: its person, its schedule, and its status and
/// counts from the executions its items name (R11).</summary>
internal static class ReportBatchReader
{
    public static IQueryable<BatchRow> Of(IApplicationDbContext db, int tenantId) =>
        from batch in db.ReportBatches.AsNoTracking()
        join report in db.Reports.AsNoTracking() on batch.ReportId equals report.Id
        where batch.TenantId == tenantId
        select new BatchRow
        {
            Id = batch.Id,
            PublicId = batch.PublicId,
            ReportPublicId = report.PublicId,
            ReportName = report.Name,
            ParametersJson = batch.ParametersJson,
            TriggerKind = batch.TriggerKind,
            TriggeredByUserId = batch.TriggeredByUserId,
            ScheduleId = batch.ScheduleId,
            Created = batch.Created,
            StartedAt = batch.StartedAt,
            StartFailedAt = batch.StartFailedAt
        };

    public static async Task<IReadOnlyList<ReportBatchDto>> ToDtosAsync(
        IApplicationDbContext db, IReadOnlyList<BatchRow> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var statuses = await (
            from item in db.ReportBatchItems.AsNoTracking()
            join execution in db.ReportExecutions.AsNoTracking() on item.ExecutionId equals execution.Id
            where ids.Contains(item.BatchId)
            group item by new { item.BatchId, execution.Status } into grouped
            select new { grouped.Key.BatchId, grouped.Key.Status, Count = grouped.Count() }).ToListAsync(cancellationToken);

        var personIds = rows.Where(row => row.TriggeredByUserId is not null).Select(row => row.TriggeredByUserId!.Value).Distinct().ToList();
        var persons = await db.Users.AsNoTracking()
            .Where(user => personIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);

        var scheduleIds = rows.Where(row => row.ScheduleId is not null).Select(row => row.ScheduleId!.Value).Distinct().ToList();
        var schedules = await db.ReportSchedules.AsNoTracking()
            .Where(schedule => scheduleIds.Contains(schedule.Id))
            .ToDictionaryAsync(schedule => schedule.Id, schedule => schedule.PublicId, cancellationToken);

        return rows.Select(row =>
        {
            int Count(string status) => statuses.Where(item => item.BatchId == row.Id && item.Status == status).Sum(item => item.Count);
            var counts = new ReportBatchCounts(Count("Queued"), Count("Running"), Count("Succeeded"), Count("Failed"));
            var status = ReportBatchStatuses.Of(row.StartedAt is not null, row.StartFailedAt is not null, counts);
            return new ReportBatchDto
            {
                Id = row.PublicId,
                ReportId = row.ReportPublicId,
                ReportName = row.ReportName,
                Parameters = Parameters(row.ParametersJson),
                TriggerKind = row.TriggerKind,
                TriggeredBy = row.TriggeredByUserId is { } person ? persons.GetValueOrDefault(person) : null,
                ScheduleId = row.ScheduleId is { } schedule ? schedules.GetValueOrDefault(schedule) : null,
                Created = row.Created,
                StartedAt = row.StartedAt,
                Status = status.ToString(),
                Customers = counts.Customers,
                Queued = counts.Queued,
                Running = counts.Running,
                Succeeded = counts.Succeeded,
                Failed = counts.Failed
            };
        }).ToList();
    }

    /// <summary>The stored snapshot; one that cannot be read, which is a batch whose start failed on it, as an empty
    /// object.</summary>
    private static JsonElement Parameters(string parametersJson)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(parametersJson);
        }
        catch (JsonException)
        {
            return JsonSerializer.Deserialize<JsonElement>("{}");
        }
    }

    /// <summary>A batch and its report. Member-initialised, so that a query can filter and order on it.</summary>
    internal sealed class BatchRow
    {
        public int Id { get; init; }

        public Guid PublicId { get; init; }

        public Guid ReportPublicId { get; init; }

        public string ReportName { get; init; } = string.Empty;

        public string ParametersJson { get; init; } = string.Empty;

        public string TriggerKind { get; init; } = string.Empty;

        public int? TriggeredByUserId { get; init; }

        public int? ScheduleId { get; init; }

        public DateTimeOffset Created { get; init; }

        public DateTimeOffset? StartedAt { get; init; }

        public DateTimeOffset? StartFailedAt { get; init; }
    }
}
