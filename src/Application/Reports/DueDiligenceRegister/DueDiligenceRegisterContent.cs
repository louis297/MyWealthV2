using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// The content of a Due Diligence Register (due-diligence-file-and-register §4.7): its header, its four numbered sections
/// and what the footer of every page says. Plain records in the blocks of the Performance Report:
/// <see cref="DueDiligenceRegisterReport.Build"/> chooses every word and figure, and
/// <see cref="DueDiligenceRegisterPdf.Render"/> only lays them out.
/// </summary>
public sealed record DueDiligenceRegisterContent(
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<PerformanceSection> Sections,
    string TenantName,
    string FooterTitle);
