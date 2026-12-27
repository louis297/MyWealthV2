using System.Globalization;

namespace MyWealthV2.Application.Reports;

/// <summary>A number of units and a unit price in the text of a report: with the decimals the fund has for each, and more only where a
/// stored figure has more, because the decimals of a fund may change (fund-pricing-errors R38, R40).</summary>
internal static class UnitText
{
    private const int StoredDecimals = 8;

    public static string Units(decimal value, int decimals) => Text(value, decimals);

    public static string Price(decimal value, int decimals) => Text(value, decimals);

    private static string Text(decimal value, int decimals) =>
        value.ToString($"#,0.{new string('0', decimals)}{new string('#', StoredDecimals - decimals)}", CultureInfo.InvariantCulture);
}
