using System.Globalization;
using MyWealthV2.Application.Reports.CustomerPerformance;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>The status of a Fee Income Report (docs/features/fee-income-report.md R31).</summary>
public enum FeeIncomeReportStatus
{
    Complete,
    Incomplete
}

/// <summary>
/// The content of a Fee Income Report (fee-income-report §4.11): its header, its seven numbered sections and what the
/// footer of every page says, with the failure of a check of R29 when one failed. Plain records, in the blocks of the
/// Performance Report: <see cref="FeeIncomeReport.Build"/> chooses every word and figure, and
/// <see cref="FeeIncomePdf.Render"/> only lays them out.
/// </summary>
public sealed record FeeIncomeContent(
    string Title,
    IReadOnlyList<string> Header,
    IReadOnlyList<PerformanceSection> Sections,
    FeeIncomeReportStatus Status,
    string TenantName,
    DateOnly From,
    DateOnly To,
    string? CheckFailure)
{
    /// <summary>§4.11: the title in the footer of every page.</summary>
    public string FooterTitle => string.Create(CultureInfo.InvariantCulture, $"Fee Income Report, {From:yyyy-MM-dd} to {To:yyyy-MM-dd}");

    /// <summary>R31: "Incomplete" in the footer of every page; nothing for a complete report.</summary>
    public string? FooterStatus => Status == FeeIncomeReportStatus.Incomplete ? "Incomplete" : null;
}

/// <summary>What the report needs besides fee income (R28): the Tenant's name and the decimal places of each currency.</summary>
public sealed record FeeIncomeNames(string TenantName, IReadOnlyDictionary<string, int> DecimalPlaces);
