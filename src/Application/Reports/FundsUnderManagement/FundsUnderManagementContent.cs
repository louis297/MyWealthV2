using System.Globalization;
using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>The status of a Funds Under Management Report (docs/features/funds-under-management-report.md R31).</summary>
public enum FundsUnderManagementReportStatus
{
    Complete,
    Incomplete
}

/// <summary>
/// The content of a Funds Under Management Report (funds-under-management-report §4.11): its header, its seven numbered
/// sections and what the footer of every page says, with the failure of a check of R29 when one failed. Plain records,
/// in the blocks of the Performance Report: <see cref="FundsUnderManagementReport.Build"/> chooses every word, figure and
/// what the chart draws, and <see cref="FundsUnderManagementPdf.Render"/> only lays them out.
/// </summary>
public sealed record FundsUnderManagementContent(
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<PerformanceSection> Sections,
    FundsUnderManagementReportStatus Status,
    string TenantName,
    DateOnly From,
    DateOnly To,
    string? CheckFailure)
{
    /// <summary>§4.11: the title in the footer of every page.</summary>
    public string FooterTitle =>
        string.Create(CultureInfo.InvariantCulture, $"Funds Under Management Report, {From:yyyy-MM-dd} to {To:yyyy-MM-dd}");

    /// <summary>R31: "Incomplete" in the footer of every page; nothing for a complete report.</summary>
    public string? FooterStatus => Status == FundsUnderManagementReportStatus.Incomplete ? "Incomplete" : null;
}

/// <summary>What the report needs besides the movement (R28): the Tenant's name, the symbol of each Instrument of a
/// security flow among the largest payments, and the decimal places of each currency.</summary>
public sealed record FundsUnderManagementNames(
    string TenantName,
    IReadOnlyDictionary<Guid, string> InstrumentSymbols,
    IReadOnlyDictionary<string, int> DecimalPlaces);
