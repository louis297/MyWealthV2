using System.Text.Json;
using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.Reports;

/// <summary>Report-batches R23, R24: a batch with its status and its counts, read from its executions (R11).</summary>
public sealed class ReportBatchDto
{
    public required Guid Id { get; init; }

    public required Guid ReportId { get; init; }

    /// <summary>The name of the report as stored at the read.</summary>
    public required string ReportName { get; init; }

    public required JsonElement Parameters { get; init; }

    public required string TriggerKind { get; init; }

    /// <summary>The person of a batch by hand; null for a batch of a schedule.</summary>
    public required PersonRefDto? TriggeredBy { get; init; }

    public required Guid? ScheduleId { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? StartedAt { get; init; }

    public required string Status { get; init; }

    public required int Customers { get; init; }

    public required int Queued { get; init; }

    public required int Running { get; init; }

    public required int Succeeded { get; init; }

    public required int Failed { get; init; }
}

/// <summary>Report-batches R25: one Customer of a batch and the execution its item names now.</summary>
public sealed class ReportBatchItemDto
{
    public required Guid CustomerId { get; init; }

    public required string CustomerName { get; init; }

    public required Guid ExecutionId { get; init; }

    public required string Status { get; init; }

    public required string? FailureKind { get; init; }

    /// <summary>R16: the stored message when the kind is Refused; null otherwise.</summary>
    public required string? FailureReason { get; init; }
}
