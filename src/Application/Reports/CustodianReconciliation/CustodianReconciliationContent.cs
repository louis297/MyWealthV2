using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The content of a Custodian Reconciliation Report (docs/features/custodian-reconciliation-report.md §4.4): its header,
/// the line of a run that is not of the day (R12) when there is one, its numbered sections and what the footer of every
/// page says. Plain records in the blocks of the Performance Report: <see cref="CustodianReconciliationReport.Build"/>
/// chooses every word and figure, and <see cref="CustodianReconciliationPdf.Render"/> only lays them out.
/// </summary>
public sealed record CustodianReconciliationContent(
    string Title,
    IReadOnlyList<string> Header,
    string? NotOfTheDay,
    IReadOnlyList<PerformanceSection> Sections,
    string TenantName,
    string FooterTitle);
