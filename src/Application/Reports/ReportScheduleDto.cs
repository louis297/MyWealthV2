using System.Text.Json;

namespace MyWealthV2.Application.Reports;

public sealed class ReportScheduleDto
{
    public required Guid Id { get; init; }

    public required Guid ReportId { get; init; }

    /// <summary>names-not-ids S3: the name of the report as stored at the read, active or granted or not.</summary>
    public required string ReportName { get; init; }

    public required JsonElement Parameters { get; init; }

    public required string Cron { get; init; }

    public required bool IsActive { get; init; }

    public required string RowVersion { get; init; }

    /// <summary>Report-batches R20: a schedule for every Customer.</summary>
    public required bool EveryCustomer { get; init; }
}
