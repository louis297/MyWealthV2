namespace MyWealthV2.Application.Reports;

/// <summary>Report-batches R32: one report that takes a batch, and whether it is on for the Customer.</summary>
public sealed class CustomerAutomaticReportDto
{
    public required Guid ReportId { get; init; }

    public required string ReportName { get; init; }

    public required bool Enabled { get; init; }

    /// <summary>True when a choice is stored; false when the default holds.</summary>
    public required bool Chosen { get; init; }
}
