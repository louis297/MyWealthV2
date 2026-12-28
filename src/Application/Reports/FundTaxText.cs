using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.Reports;

/// <summary>The words and the numbers that the documents of the tax of a fund have in common (docs/features/fund-tax-statements.md R19,
/// R20, R24, R41).</summary>
internal static class FundTaxText
{
    /// <summary>R19: the line of the IRD number, in full: only the Customer's own document has it.</summary>
    public static string IrdNumberLine(IrdNumber? stored, bool held, string firm) => (stored, held) switch
    {
        ({ } number, _) => $"IRD number: {number.Digits}",
        (null, true) => $"IRD number: held by {firm}, not shown here",
        _ => $"IRD number: not held by {firm}"
    };

    public static string Basis(InvestorRateBasis basis) => basis switch
    {
        InvestorRateBasis.Notified => "you told us",
        InvestorRateBasis.NotNotified => "no rate on file",
        InvestorRateBasis.NoIrdNumber => "no IRD number held",
        _ => "overseas"
    };

    public static string Outcome(FundTaxLineOutcome outcome) => outcome switch
    {
        FundTaxLineOutcome.UnitsCancelled => "Units cancelled",
        FundTaxLineOutcome.UnitsIssued => "Units issued",
        FundTaxLineOutcome.NothingToAdjust => "Nothing to adjust",
        FundTaxLineOutcome.ZeroRated => "Not taxed: your rate is 0%",
        _ => "Not taxed: you had left the fund"
    };

    /// <summary>An amount in NZD, to the cent.</summary>
    public static string Amount(decimal value) => ReportChart.AmountText(value, 2);

    public static string Rate(decimal ratePercent) => $"{ratePercent.ToString("0.##", CultureInfo.InvariantCulture)} %";

    public static string Units(decimal value) => $"{value.ToString("#,0.########", CultureInfo.InvariantCulture)} units";

    public static string Price(decimal value) => value.ToString("#,0.0000####", CultureInfo.InvariantCulture);

    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
